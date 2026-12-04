using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using WizardsChess.AI;
using WizardsChess.Audio;
using WizardsChess.Core;
using WizardsChess.UI;
using WizardsChess.Visuals;

namespace WizardsChess.Controllers;

public partial class GameController : Node3D
{
    private ChessBoard _board = new();
    private readonly ChessAI _ai = new();
    private CancellationTokenSource? _aiCts;

    private ChessMaterialLibrary _materials = null!;
    private PieceFactory _pieceFactory = null!;
    private CathedralBuilder _cathedral = null!;
    private ChessBoard3D _board3D = null!;
    private ShatterSystem _shatterSystem = null!;
    private CathedralAudio _audio = null!;
    private OrbitCameraController _cameraCtrl = null!;
    private HudController _hud = null!;
    private Node3D _boardAnchor = null!;
    private Node3D _piecesRoot = null!;

    private readonly Dictionary<string, Piece3D> _pieceNodes = new();
    private readonly List<MoveLogEntry> _moveLog = new();
    private readonly List<ulong> _positionHistory = new();
    private MoveLogEntry? _lastWhiteMove;
    private MoveLogEntry? _lastBlackMove;

    private bool _whiteIsAi;
    private bool _blackIsAi;
    private AiDifficulty _aiDifficulty = AiDifficulty.Medium;
    private AiTelemetry _lastTelemetry = new("3+Q", 0, 0);
    private bool _aiThinking;
    private int _gameSessionId;
    private int _capturedWhiteCount;
    private int _capturedBlackCount;
    private DisplayScreenMode _displayMode = DisplayScreenMode.Windowed;
    private UserSettings _settings = new();
    private FileDialog? _savePgnDialog;

    private string? _selectedSquare;
    private List<ChessMove> _validMoves = new();

    // Pointer / Drag state
    private bool _isOrbitDragging;
    private bool _isDraggingPiece;
    private Piece3D? _draggedPiece;
    private string? _draggedFromSquare;
    private string? _dragHoverSquare;
    private float _dragDistance;
    private Vector2 _prevPointer;

    // Procedural animation state
    private ActiveAnimation? _activeAnim;
    private float _elapsed;
    private readonly Random _rng = new();

    private enum AnimKind { Glide, AttackShatter, SnapBack }

    private sealed class ActiveAnimation
    {
        public AnimKind Kind;
        public Piece3D Attacker = null!;
        public Piece3D? Defender;
        public Piece3D? CastlingRook;
        public Vector3 StartPos;
        public Vector3 EndPos;
        public Vector3 StrikePoint;
        public Vector3 RookStart;
        public Vector3 RookEnd;
        public ChessMove Move;
        public float Elapsed;
        public float Duration;
        public bool Shattered;
    }

    public override void _Ready()
    {
        // Optional headless baker flag: --bake-cathedral
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg == "--bake-cathedral")
            {
                SetProcess(false);
                CathedralBuilder.BakeCathedralScene();
                GetTree().Quit();
                return;
            }
        }

        // Load persisted user settings
        _settings = SettingsManager.Load();
        _aiDifficulty = _settings.Difficulty;
        string initDepth = _aiDifficulty == AiDifficulty.Easy ? "1" : (_aiDifficulty == AiDifficulty.Medium ? "3+Q" : "4+Q");
        _lastTelemetry = new AiTelemetry(initDepth, 0, 0);

        // Random 50/50 side assignment
        bool startAsWhite = _rng.NextDouble() < 0.5;
        _whiteIsAi = !startAsWhite;
        _blackIsAi = startAsWhite;

        _materials = new ChessMaterialLibrary();
        _pieceFactory = new PieceFactory(_materials);

        // Use the editable Cathedral scene node if already instanced in main.tscn, else load cathedral.tscn
        _cathedral = GetNodeOrNull<CathedralBuilder>("Cathedral")!;
        if (_cathedral == null)
        {
            PackedScene? cathedralPacked = ResourceLoader.Load<PackedScene>(CathedralBuilder.CathedralScenePath);
            if (cathedralPacked?.Instantiate() is CathedralBuilder instanced)
            {
                _cathedral = instanced;
                _cathedral.Name = "Cathedral";
                AddChild(_cathedral);
            }
            else
            {
                _cathedral = new CathedralBuilder { Name = "Cathedral" };
                AddChild(_cathedral);
            }
        }

        _boardAnchor = new Node3D
        {
            Name = "BoardAnchor",
            Position = _cathedral.GetBoardTopWorldOrigin()
        };
        AddChild(_boardAnchor);

        _board3D = new ChessBoard3D { Name = "ChessBoard3D" };
        _boardAnchor.AddChild(_board3D);
        _board3D.Build(_materials);

        _piecesRoot = new Node3D { Name = "Pieces" };
        _boardAnchor.AddChild(_piecesRoot);

        _shatterSystem = new ShatterSystem { Name = "ShatterSystem" };
        _boardAnchor.AddChild(_shatterSystem);

        _audio = new CathedralAudio { Name = "CathedralAudio" };
        AddChild(_audio);
        _audio.Enabled = _settings.AudioEnabled;
        _audio.SetMasterVolume(_settings.MasterVolume);
        _audio.SetAmbientVolume(_settings.AmbientVolume);
        _audio.SetSfxVolume(_settings.SfxVolume);

        _cameraCtrl = new OrbitCameraController { Name = "OrbitCamera" };
        AddChild(_cameraCtrl);
        _cameraCtrl.LookTarget = _boardAnchor.GlobalPosition + new Vector3(0f, 0.4f, 0f);
        _cameraCtrl.InitializeOrientation(PlayerControlsBlackOnly());

        _hud = new HudController { Name = "HudController" };
        AddChild(_hud);
        BindHudEvents();

        _positionHistory.Add(_board.ComputePositionHash());
        SyncPiecesWithBoard();
        ApplyDisplayMode(_settings.ScreenMode, showFeedback: false, save: false);
        _hud.SetDisplayToggles(_settings.ShowFps, _settings.ShowHints);
        _hud.SetCameraLabel(_cameraCtrl.CurrentPresetName);
        _hud.SetAudioSliders(_audio.MasterVolume, _audio.AmbientVolume, _audio.SfxVolume);
        _hud.RenderMoveLog(_moveLog, ChessEvaluators.DetectGamePhase(_board, _moveLog.Count));
        UpdateHudStatus();
        AnnounceAssignedSide();

        if (IsAiTurn())
        {
            ScheduleAiMove(0.75);
        }
    }

    private void BindHudEvents()
    {
        _hud.SideControllerToggled += ToggleSideController;
        _hud.DifficultyChanged += OnDifficultyChanged;
        _hud.UndoRequested += UndoMove;
        _hud.CameraCycleRequested += () =>
        {
            string name = _cameraCtrl.CyclePreset(PlayerControlsBlackOnly());
            _hud.SetCameraLabel(name);
            if (_cameraCtrl.IsFreeCam)
            {
                _hud.ShowToast("Câmera Livre: WASD / Setas = Mover • Espaço = Subir • Shift = Descer • Mouse = Olhar");
            }
            _audio.PlaySelect();
        };
        _hud.ResetRequested += () =>
        {
            ResetGame();
            _audio.PlayMove();
        };
        _hud.QuitRequested += () =>
        {
            CancelAi();
            GetTree().Quit();
        };
        _hud.DisplayModeChanged += (mode) =>
        {
            ApplyDisplayMode(mode, showFeedback: true, save: true);
            _audio.PlaySelect();
        };
        _hud.ShowFpsToggled += (enabled) =>
        {
            _settings.ShowFps = enabled;
            SettingsManager.Save(_settings);
        };
        _hud.ShowHintsToggled += (enabled) =>
        {
            _settings.ShowHints = enabled;
            SettingsManager.Save(_settings);
        };
        _hud.MasterVolumeChanged += (v) =>
        {
            _audio.SetMasterVolume(v);
            _settings.MasterVolume = v;
            SettingsManager.Save(_settings);
        };
        _hud.AmbientVolumeChanged += (v) =>
        {
            _audio.SetAmbientVolume(v);
            _settings.AmbientVolume = v;
            SettingsManager.Save(_settings);
        };
        _hud.SfxVolumeChanged += (v) =>
        {
            _audio.SetSfxVolume(v);
            _settings.SfxVolume = v;
            SettingsManager.Save(_settings);
        };
        _hud.CopyPgnRequested += () =>
        {
            if (_moveLog.Count == 0) return;
            DisplayServer.ClipboardSet(BuildFullPgn());
            _audio.PlaySelect();
        };
        _hud.SavePgnRequested += OpenSavePgnDialog;
        _hud.MoveLogHovered += (fromSq, toSq) => _board3D.ShowLogHoverHighlights(fromSq, toSq);
        _hud.MoveLogHoverExited += () => _board3D.ClearLogHoverHighlights();
        _hud.MoveLogClicked += (fromSq, toSq) =>
        {
            _board3D.ShowLogHoverHighlights(fromSq, toSq);
            _audio.PlaySelect();
        };
    }

    private bool IsAiTurn() => _board.Turn == PieceColor.White ? _whiteIsAi : _blackIsAi;
    private bool IsHumanTurn() => !IsAiTurn();
    private bool IsSinglePlayerVsAi() => _whiteIsAi != _blackIsAi;
    private bool PlayerControlsBlackOnly() => !_blackIsAi && _whiteIsAi;
    private bool IsAnimating => _activeAnim != null;

    private void AnnounceAssignedSide()
    {
        if (!_whiteIsAi && !_blackIsAi)
            _hud.ShowToast("Modo 2 Jogadores: Você controla Mármore e Obsidiana");
        else if (_whiteIsAi && _blackIsAi)
            _hud.ShowToast("Duelo de IAs: Mármore (IA) vs Obsidiana (IA)");
        else if (!_whiteIsAi)
            _hud.ShowToast("Você comanda Mármore (Brancas) vs Obsidiana (IA)");
        else
            _hud.ShowToast("Você comanda Obsidiana (Pretas) vs Mármore (IA)");
    }

    private void ToggleSideController(PieceColor color)
    {
        if (color == PieceColor.White) _whiteIsAi = !_whiteIsAi;
        else _blackIsAi = !_blackIsAi;

        CancelAi();
        ClearSelection();

        if (IsSinglePlayerVsAi())
        {
            string name = _cameraCtrl.OrientToPlayer(_cameraCtrl.PresetIndex, PlayerControlsBlackOnly());
            _hud.SetCameraLabel(name);
        }

        AnnounceAssignedSide();
        UpdateHudStatus();
        _audio.PlaySelect();

        if (!_board.IsGameOver() && !IsAnimating && IsAiTurn())
        {
            ScheduleAiMove(0.35);
        }
    }

    private void OnDifficultyChanged(AiDifficulty level)
    {
        if (_aiDifficulty == level) return;
        _aiDifficulty = level;
        _settings.Difficulty = level;
        SettingsManager.Save(_settings);
        string depthLabel = level == AiDifficulty.Easy ? "1" : (level == AiDifficulty.Medium ? "3+Q" : "4+Q");
        _lastTelemetry = new AiTelemetry(depthLabel, 0, 0);
        UpdateHudStatus();
        _audio.PlaySelect();
    }

    private void UndoMove()
    {
        if (IsAnimating || _moveLog.Count == 0) return;

        bool wasAiThinking = _aiThinking;
        CancelAi();

        int pliesToUndo = (!wasAiThinking && IsSinglePlayerVsAi() && IsHumanTurn() && _moveLog.Count >= 2) ? 2 : 1;
        int undoneCount = 0;

        for (int i = 0; i < pliesToUndo; i++)
        {
            if (_moveLog.Count == 0) break;
            if (!_board.UndoMove()) break;
            _moveLog.RemoveAt(_moveLog.Count - 1);
            if (_positionHistory.Count > 1) _positionHistory.RemoveAt(_positionHistory.Count - 1);
            undoneCount++;
        }
        if (undoneCount == 0) return;

        _capturedWhiteCount = 0;
        _capturedBlackCount = 0;
        _lastWhiteMove = null;
        _lastBlackMove = null;
        for (int i = 0; i < _moveLog.Count; i++)
        {
            MoveLogEntry e = _moveLog[i];
            if (e.IsCapture)
            {
                if (e.Color == PieceColor.White) _capturedWhiteCount++;
                else _capturedBlackCount++;
            }
            if (e.Color == PieceColor.White) _lastWhiteMove = e;
            else _lastBlackMove = e;
        }

        ClearSelection();
        _hud.HideGameOver();
        _board3D.ClearLogHoverHighlights();
        _shatterSystem.ClearAll();
        SyncPiecesWithBoard();
        _hud.RenderMoveLog(_moveLog, ChessEvaluators.DetectGamePhase(_board, _moveLog.Count));

        if (_whiteIsAi && _blackIsAi)
        {
            if (_board.Turn == PieceColor.White) _whiteIsAi = false;
            else _blackIsAi = false;
            string sideName = _board.Turn == PieceColor.White ? "Mármore (Brancas)" : "Obsidiana (Pretas)";
            _hud.ShowToast($"Lance desfeito • Você assumiu {sideName}");
        }
        else
        {
            _hud.ShowToast(undoneCount == 2 ? "Última rodada desfeita (2 lances)" : "Último lance desfeito");
        }

        UpdateHudStatus();
        _audio.PlaySelect();

        if (!_board.IsGameOver() && IsAiTurn())
        {
            ScheduleAiMove(0.48);
        }
    }

    private void ResetGame()
    {
        CancelAi();
        _activeAnim = null;
        ClearSelection();
        _hud.HideGameOver();
        _board3D.ClearLogHoverHighlights();
        _shatterSystem.ClearAll();

        _capturedWhiteCount = 0;
        _capturedBlackCount = 0;
        string depthLabel = _aiDifficulty == AiDifficulty.Easy ? "1" : (_aiDifficulty == AiDifficulty.Medium ? "3+Q" : "4+Q");
        _lastTelemetry = new AiTelemetry(depthLabel, 0, 0);

        _moveLog.Clear();
        _positionHistory.Clear();
        _lastWhiteMove = null;
        _lastBlackMove = null;

        _board.Reset();
        _positionHistory.Add(_board.ComputePositionHash());

        SyncPiecesWithBoard();
        _hud.RenderMoveLog(_moveLog, ChessEvaluators.DetectGamePhase(_board, 0));
        string camName = _cameraCtrl.OrientToPlayer(0, PlayerControlsBlackOnly());
        _hud.SetCameraLabel(camName);
        AnnounceAssignedSide();
        UpdateHudStatus();

        if (IsAiTurn())
        {
            ScheduleAiMove(0.70);
        }
    }

    private void SyncPiecesWithBoard()
    {
        foreach (Piece3D node in _pieceNodes.Values) node.QueueFree();
        _pieceNodes.Clear();

        for (int sq = 0; sq < 64; sq++)
        {
            Piece p = _board.GetPiece(sq);
            if (p.IsEmpty) continue;
            string sqName = SquareUtil.IndexToAlgebraic(sq);
            Piece3D node = _pieceFactory.CreatePiece(p.Type, p.Color, sqName);
            Vector3 worldPos = ChessBoard3D.SquareToWorld(sqName);
            node.Position = worldPos;
            node.BasePosition = worldPos;
            _piecesRoot.AddChild(node);
            _pieceNodes[sqName] = node;
        }
    }

    private void ClearSelection()
    {
        _selectedSquare = null;
        _validMoves.Clear();
        _board3D.ClearMoveHighlights();
        _board3D.ClearDragHoverRing();
    }

    private void CancelAi()
    {
        _gameSessionId++;
        _aiThinking = false;
        _aiCts?.Cancel();
        _aiCts?.Dispose();
        _aiCts = null;
    }

    private void ScheduleAiMove(double delaySec)
    {
        int session = _gameSessionId;
        var timer = GetTree().CreateTimer(delaySec);
        timer.Timeout += () =>
        {
            if (_gameSessionId == session) StartAiMove();
        };
    }

    private async void StartAiMove()
    {
        if (_board.IsGameOver() || IsAnimating || _aiThinking || !IsAiTurn()) return;

        _aiThinking = true;
        UpdateHudStatus();

        int session = _gameSessionId;
        _aiCts?.Cancel();
        _aiCts?.Dispose();
        _aiCts = new CancellationTokenSource();
        CancellationToken ct = _aiCts.Token;

        string fen = _board.ToFen();
        AiDifficulty diff = _aiDifficulty;
        int moveCount = _moveLog.Count;
        var historySnapshot = new List<ulong>(_positionHistory);
        MoveLogEntry? lastW = _lastWhiteMove;
        MoveLogEntry? lastB = _lastBlackMove;

        try
        {
            AiSearchResult result = await _ai.FindBestMoveAsync(fen, diff, moveCount, historySnapshot, lastW, lastB, ct);
            if (session != _gameSessionId || _board.IsGameOver() || !IsInsideTree())
            {
                _aiThinking = false;
                return;
            }

            _lastTelemetry = result.Telemetry;
            _aiThinking = false;

            if (result.BestMove.HasValue)
            {
                ChessMove move = result.BestMove.Value;
                if (move.IsPromotion && move.Promotion == PieceType.None) move.Promotion = PieceType.Queen;
                ExecuteMove(move, customStartPos: null);
            }
            else
            {
                UpdateHudStatus();
            }
        }
        catch (OperationCanceledException)
        {
            _aiThinking = false;
        }
    }

    private void ExecuteMove(ChessMove move, Vector3? customStartPos)
    {
        if (IsAnimating) return;

        ClearSelection();
        string fromSq = move.FromSquare;
        string toSq = move.ToSquare;

        if (!_pieceNodes.TryGetValue(fromSq, out Piece3D? attacker)) return;

        string defenderSq = move.IsEnPassant ? $"{toSq[0]}{fromSq[1]}" : toSq;
        Piece3D? defender = move.IsCapture && _pieceNodes.TryGetValue(defenderSq, out Piece3D? def) ? def : null;

        ChessMove executed = _board.MakeMove(move, computeSan: true);
        _positionHistory.Add(_board.ComputePositionHash());
        RecordMoveInLog(executed);

        Vector3 startPos = customStartPos ?? ChessBoard3D.SquareToWorld(fromSq);
        Vector3 endPos = ChessBoard3D.SquareToWorld(toSq);

        if (executed.IsCapture && defender != null)
        {
            if (defender.PieceColor == PieceColor.Black) _capturedWhiteCount++;
            else _capturedBlackCount++;

            Vector3 diff = endPos - startPos;
            float dist = diff.Length();
            Vector3 dir = dist > 0.001f ? diff / dist : Vector3.Forward;
            Vector3 strikePoint = startPos + dir * MathF.Max(0f, dist - 0.55f);

            _audio.PlayMove();
            _activeAnim = new ActiveAnimation
            {
                Kind = AnimKind.AttackShatter,
                Attacker = attacker,
                Defender = defender,
                StartPos = startPos,
                EndPos = endPos,
                StrikePoint = strikePoint,
                Move = executed,
                Duration = 0.88f
            };
        }
        else
        {
            Piece3D? rook = null;
            Vector3 rookStart = Vector3.Zero, rookEnd = Vector3.Zero;
            if (executed.IsCastle)
            {
                char rank = executed.Color == PieceColor.White ? '1' : '8';
                string rookFrom = executed.IsCastleKing ? $"h{rank}" : $"a{rank}";
                string rookTo = executed.IsCastleKing ? $"f{rank}" : $"d{rank}";
                if (_pieceNodes.TryGetValue(rookFrom, out rook))
                {
                    rookStart = ChessBoard3D.SquareToWorld(rookFrom);
                    rookEnd = ChessBoard3D.SquareToWorld(rookTo);
                    _pieceNodes.Remove(rookFrom);
                    _pieceNodes[rookTo] = rook;
                    rook.Square = rookTo;
                }
            }

            _audio.PlayMove();
            _activeAnim = new ActiveAnimation
            {
                Kind = AnimKind.Glide,
                Attacker = attacker,
                CastlingRook = rook,
                StartPos = startPos,
                EndPos = endPos,
                RookStart = rookStart,
                RookEnd = rookEnd,
                Move = executed,
                Duration = 0.58f
            };
        }

        UpdateHudStatus();
    }

    private void RecordMoveInLog(ChessMove executed)
    {
        int ply = _moveLog.Count + 1;
        int turnNum = ((ply - 1) / 2) + 1;
        (string sanPt, string icon) = SquareUtil.FormatPortugueseSan(executed.San, executed.Piece);

        var entry = new MoveLogEntry
        {
            Ply = ply,
            TurnNumber = turnNum,
            Color = executed.Color,
            Piece = executed.Piece,
            From = executed.FromSquare,
            To = executed.ToSquare,
            San = executed.San,
            SanPt = sanPt,
            Icon = icon,
            Captured = executed.Captured,
            IsCapture = executed.IsCapture,
            IsCastle = executed.IsCastle,
            IsCheck = _board.IsInCheck(),
            IsCheckmate = _board.IsCheckmate()
        };

        _moveLog.Add(entry);
        if (entry.Color == PieceColor.White) _lastWhiteMove = entry;
        else _lastBlackMove = entry;

        _hud.RenderMoveLog(_moveLog, ChessEvaluators.DetectGamePhase(_board, _moveLog.Count));
    }

    private void FinalizeMove(Piece3D mesh, ChessMove move)
    {
        string fromSq = move.FromSquare;
        string toSq = move.ToSquare;
        _pieceNodes.Remove(fromSq);

        if (move.IsPromotion)
        {
            mesh.QueueFree();
            mesh = _pieceFactory.CreatePiece(move.Promotion == PieceType.None ? PieceType.Queen : move.Promotion, move.Color, toSq);
            _piecesRoot.AddChild(mesh);
        }

        Vector3 endPos = ChessBoard3D.SquareToWorld(toSq);
        mesh.Position = endPos;
        mesh.Rotation = Vector3.Zero;
        mesh.BasePosition = endPos;
        mesh.Square = toSq;
        _pieceNodes[toSq] = mesh;

        _activeAnim = null;
        UpdateHudStatus();

        if (_board.IsGameOver())
        {
            _audio.PlayVictory();
            GameOverInfo info = BuildGameOverInfo();
            int session = _gameSessionId;
            var timer = GetTree().CreateTimer(0.55);
            timer.Timeout += () =>
            {
                if (_gameSessionId == session && IsInsideTree())
                {
                    _hud.ShowGameOver(info);
                }
            };
            return;
        }

        if (IsAiTurn())
        {
            ScheduleAiMove(0.42);
        }
    }

    private GameOverInfo BuildGameOverInfo()
    {
        if (_board.IsCheckmate())
        {
            PieceColor winner = _board.Turn.Opposite();
            string winnerName = winner == PieceColor.White ? "Mármore (Brancas)" : "Obsidiana (Pretas)";

            if (IsSinglePlayerVsAi())
            {
                bool winnerIsAi = winner == PieceColor.White ? _whiteIsAi : _blackIsAi;
                if (winnerIsAi)
                {
                    return new GameOverInfo(
                        GameOverOutcome.Defeat,
                        "DERROTA",
                        $"Xeque-mate • {winnerName} (IA) venceu a partida.",
                        _moveLog.Count,
                        _capturedWhiteCount,
                        _capturedBlackCount);
                }

                return new GameOverInfo(
                    GameOverOutcome.Victory,
                    "VITÓRIA!",
                    $"Xeque-mate • Você venceu com {winnerName}!",
                    _moveLog.Count,
                    _capturedWhiteCount,
                    _capturedBlackCount);
            }

            return new GameOverInfo(
                GameOverOutcome.Victory,
                "XEQUE-MATE!",
                $"{winnerName} venceu a partida!",
                _moveLog.Count,
                _capturedWhiteCount,
                _capturedBlackCount);
        }

        string drawReason = _board.IsStalemate()
            ? "Afogamento (Stalemate)"
            : _board.IsThreefoldRepetition()
                ? "Repetição Tríplice"
                : _board.IsFiftyMoveDraw()
                    ? "Regra dos 50 Lances"
                    : "Material Insuficiente";

        return new GameOverInfo(
            GameOverOutcome.Draw,
            "EMPATE",
            $"Partida empatada por {drawReason}.",
            _moveLog.Count,
            _capturedWhiteCount,
            _capturedBlackCount);
    }

    private string BuildFullPgn()
    {
        string diffName = _aiDifficulty switch
        {
            AiDifficulty.Easy => "Fácil",
            AiDifficulty.Medium => "Médio",
            _ => "Mestre"
        };
        string whiteName = _whiteIsAi ? $"IA ({diffName})" : "Você (Mármore)";
        string blackName = _blackIsAi ? $"IA ({diffName})" : "Você (Obsidiana)";

        string result = "*";
        if (_board.IsCheckmate())
            result = _board.Turn == PieceColor.White ? "0-1" : "1-0";
        else if (_board.IsDraw())
            result = "1/2-1/2";

        string moves = ChessBoard.BuildPgn(_moveLog);
        var sb = new StringBuilder();
        sb.AppendLine("[Event \"Wizard's Chess 3D\"]");
        sb.AppendLine("[Site \"Gothic Cathedral\"]");
        sb.AppendLine($"[Date \"{DateTime.Now:yyyy.MM.dd}\"]");
        sb.AppendLine($"[White \"{whiteName}\"]");
        sb.AppendLine($"[Black \"{blackName}\"]");
        sb.AppendLine($"[Result \"{result}\"]");
        sb.AppendLine();
        sb.AppendLine(string.IsNullOrEmpty(moves) ? result : $"{moves} {result}");
        return sb.ToString();
    }

    private void OpenSavePgnDialog()
    {
        if (_moveLog.Count == 0)
        {
            _hud.ShowToast("Nenhum lance registrado para exportar.");
            return;
        }

        if (_savePgnDialog == null)
        {
            _savePgnDialog = new FileDialog
            {
                Title = "Salvar Partida em PGN",
                FileMode = FileDialog.FileModeEnum.SaveFile,
                Access = FileDialog.AccessEnum.Filesystem,
                UseNativeDialog = true,
                Filters = new[] { "*.pgn ; Arquivos PGN de Xadrez" }
            };
            _savePgnDialog.FileSelected += OnSavePgnFileSelected;
            _savePgnDialog.Canceled += RestoreMouseModeAfterDialog;
            AddChild(_savePgnDialog);
        }

        if (_displayMode == DisplayScreenMode.ExclusiveFullscreen)
        {
            Input.MouseMode = Input.MouseModeEnum.Visible;
        }

        _savePgnDialog.CurrentFile = $"wizards_chess_{DateTime.Now:yyyyMMdd_HHmmss}.pgn";
        _savePgnDialog.PopupCentered(new Vector2I(640, 440));
    }

    private void OnSavePgnFileSelected(string path)
    {
        RestoreMouseModeAfterDialog();
        try
        {
            if (!path.EndsWith(".pgn", StringComparison.OrdinalIgnoreCase))
                path += ".pgn";
            File.WriteAllText(path, BuildFullPgn(), Encoding.UTF8);
            _hud.ShowToast($"Partida salva em {Path.GetFileName(path)}");
            _audio.PlaySelect();
        }
        catch (Exception ex)
        {
            _hud.ShowToast($"Erro ao salvar arquivo: {ex.Message}");
        }
    }

    private void RestoreMouseModeAfterDialog()
    {
        if (DisplayServer.GetName() != "headless" && _displayMode == DisplayScreenMode.ExclusiveFullscreen)
        {
            Input.MouseMode = Input.MouseModeEnum.Confined;
        }
    }

    private void ApplyDisplayMode(DisplayScreenMode mode, bool showFeedback, bool save = true)
    {
        _displayMode = mode;
        _hud.SetDisplayModeHighlight(mode);

        if (save)
        {
            _settings.ScreenMode = mode;
            SettingsManager.Save(_settings);
        }

        if (DisplayServer.GetName() != "headless")
        {
            switch (mode)
            {
                case DisplayScreenMode.Windowed:
                    DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
                    DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless, false);
                    DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.ResizeDisabled, false);
                    Input.MouseMode = Input.MouseModeEnum.Visible;

                    int screen = DisplayServer.WindowGetCurrentScreen();
                    Rect2I usable = DisplayServer.ScreenGetUsableRect(screen);
                    if (usable.Size.X > 0 && usable.Size.Y > 0)
                    {
                        int maxW = Math.Max(640, usable.Size.X - 60);
                        int maxH = Math.Max(480, usable.Size.Y - 80);
                        int w = Math.Min(1280, maxW);
                        int h = Math.Min(720, maxH);
                        var targetSize = new Vector2I(w, h);
                        DisplayServer.WindowSetSize(targetSize);

                        int posX = usable.Position.X + (usable.Size.X - w) / 2;
                        int posY = Math.Max(usable.Position.Y + 32, usable.Position.Y + (usable.Size.Y - h) / 2);
                        DisplayServer.WindowSetPosition(new Vector2I(posX, posY));
                    }
                    break;

                case DisplayScreenMode.BorderlessFullscreen:
                    DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless, true);
                    DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);
                    Input.MouseMode = Input.MouseModeEnum.Visible;
                    break;

                case DisplayScreenMode.ExclusiveFullscreen:
                    DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless, false);
                    DisplayServer.WindowSetMode(DisplayServer.WindowMode.ExclusiveFullscreen);
                    Input.MouseMode = Input.MouseModeEnum.Confined;
                    break;
            }
        }

        if (showFeedback)
        {
            string label = mode switch
            {
                DisplayScreenMode.Windowed => "Modo de Exibição: Janela",
                DisplayScreenMode.BorderlessFullscreen => "Modo de Exibição: Tela Cheia sem Bordas",
                _ => "Modo de Exibição: Tela Cheia (Exclusiva)"
            };
            _hud.ShowToast(label);
        }
    }

    public override void _Notification(int what)
    {
        if (DisplayServer.GetName() == "headless") return;
        if (what == NotificationApplicationFocusOut)
        {
            Input.MouseMode = Input.MouseModeEnum.Visible;
        }
        else if (what == NotificationApplicationFocusIn && _displayMode == DisplayScreenMode.ExclusiveFullscreen)
        {
            Input.MouseMode = Input.MouseModeEnum.Confined;
        }
    }

    private void UpdateHudStatus()
    {
        _hud.UpdateStatus(
            _board,
            _whiteIsAi,
            _blackIsAi,
            _aiDifficulty,
            _lastTelemetry,
            _capturedWhiteCount,
            _capturedBlackCount,
            canUndo: _moveLog.Count > 0 && !IsAnimating,
            isAiTurn: IsAiTurn()
        );
    }

    // -------------------------------------------------------------------------
    // INPUT: 3D RAYCASTING, DRAG-AND-DROP, CLICK-TO-MOVE, ORBIT & CTRL+Z
    // -------------------------------------------------------------------------
    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey keyEvent && keyEvent.Pressed && !keyEvent.Echo)
        {
            if (keyEvent.Keycode == Key.F11)
            {
                DisplayScreenMode next = _displayMode switch
                {
                    DisplayScreenMode.Windowed => DisplayScreenMode.BorderlessFullscreen,
                    DisplayScreenMode.BorderlessFullscreen => DisplayScreenMode.ExclusiveFullscreen,
                    _ => DisplayScreenMode.Windowed
                };
                ApplyDisplayMode(next, showFeedback: true);
                _audio.PlaySelect();
                GetViewport().SetInputAsHandled();
                return;
            }
            if (keyEvent.Keycode == Key.Escape)
            {
                _hud.HandleEscapePressed();
                _audio.PlaySelect();
                GetViewport().SetInputAsHandled();
                return;
            }
            if (_hud.IsPauseMenuOpen || _hud.IsGameOverOverlayOpen) return;
            if (keyEvent.Keycode == Key.Z && (keyEvent.CtrlPressed || keyEvent.MetaPressed))
            {
                UndoMove();
                GetViewport().SetInputAsHandled();
                return;
            }
        }

        if (_hud.IsPauseMenuOpen || _hud.IsGameOverOverlayOpen) return;

        if (@event is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.WheelUp && mb.Pressed)
            {
                if (GetViewport().GuiGetHoveredControl() == null) _cameraCtrl.Zoom(-1f);
                return;
            }
            if (mb.ButtonIndex == MouseButton.WheelDown && mb.Pressed)
            {
                if (GetViewport().GuiGetHoveredControl() == null) _cameraCtrl.Zoom(1f);
                return;
            }

            if (mb.ButtonIndex == MouseButton.Left)
            {
                if (mb.Pressed)
                {
                    if (GetViewport().GuiGetHoveredControl() != null) return;
                    OnPointerDown(mb.Position);
                }
                else
                {
                    OnPointerUp(mb.Position);
                }
            }
        }
        else if (@event is InputEventMouseMotion mm)
        {
            OnPointerMove(mm.Position);
        }
    }

    private void OnPointerDown(Vector2 screenPos)
    {
        _dragDistance = 0f;
        _prevPointer = screenPos;

        bool canControl = !IsAnimating && !_board.IsGameOver() && IsHumanTurn();
        if (canControl)
        {
            string? hitSq = GetSquareUnderPointer(screenPos);
            if (hitSq != null)
            {
                Piece p = _board.GetPiece(hitSq);
                if (!p.IsEmpty && p.Color == _board.Turn && _pieceNodes.TryGetValue(hitSq, out Piece3D? pieceNode))
                {
                    _isDraggingPiece = true;
                    _draggedPiece = pieceNode;
                    _draggedFromSquare = hitSq;
                    _selectedSquare = hitSq;
                    _validMoves = _board.GenerateLegalMovesForSquare(hitSq, false);
                    _board3D.ShowMoveHighlights(hitSq, _validMoves);
                    _board3D.UpdateDragHoverRing(hitSq, _draggedFromSquare, _validMoves);
                    _dragHoverSquare = hitSq;
                    _audio.PlaySelect();
                    return;
                }
            }
        }

        _isOrbitDragging = true;
    }

    private void OnPointerMove(Vector2 screenPos)
    {
        if (_isDraggingPiece && _draggedPiece != null)
        {
            Vector2 delta = screenPos - _prevPointer;
            _dragDistance += MathF.Abs(delta.X) + MathF.Abs(delta.Y);
            _prevPointer = screenPos;

            Vector3? hit = IntersectBoardPlane(screenPos);
            if (hit.HasValue)
            {
                float clampedX = Math.Clamp(hit.Value.X, -4.1f, 4.1f);
                float clampedZ = Math.Clamp(hit.Value.Z, -4.1f, 4.1f);

                float velX = clampedX - _draggedPiece.Position.X;
                float velZ = clampedZ - _draggedPiece.Position.Z;
                _draggedPiece.Rotation = new Vector3(
                    Math.Clamp(velZ * 1.4f, -0.28f, 0.28f),
                    0f,
                    Math.Clamp(-velX * 1.4f, -0.28f, 0.28f)
                );
                _draggedPiece.Position = new Vector3(clampedX, 0.52f, clampedZ);

                string? hoveredSq = ChessBoard3D.WorldToSquare(clampedX, clampedZ);
                _dragHoverSquare = hoveredSq;
                _board3D.UpdateDragHoverRing(hoveredSq, _draggedFromSquare, _validMoves);
            }
            return;
        }

        if (!_isOrbitDragging) return;
        Vector2 orbitDelta = screenPos - _prevPointer;
        _dragDistance += MathF.Abs(orbitDelta.X) + MathF.Abs(orbitDelta.Y);
        _cameraCtrl.OrbitDrag(orbitDelta);
        _prevPointer = screenPos;
    }

    private void OnPointerUp(Vector2 screenPos)
    {
        if (_isDraggingPiece && _draggedPiece != null && _draggedFromSquare != null)
        {
            Piece3D mesh = _draggedPiece;
            string fromSq = _draggedFromSquare;
            string? dropSq = _dragHoverSquare;

            _isDraggingPiece = false;
            _draggedPiece = null;
            _draggedFromSquare = null;
            _board3D.ClearDragHoverRing();

            if (dropSq != null && dropSq != fromSq)
            {
                ChessMove? matching = FindMatchingMove(dropSq);
                if (matching.HasValue)
                {
                    var currentPos = new Vector3(mesh.Position.X, 0f, mesh.Position.Z);
                    mesh.Rotation = Vector3.Zero;
                    ExecuteMove(matching.Value, currentPos);
                    return;
                }
            }

            Vector3 originPos = ChessBoard3D.SquareToWorld(fromSq);
            if (dropSq != fromSq && _dragDistance >= 12f)
            {
                ClearSelection();
            }

            _activeAnim = new ActiveAnimation
            {
                Kind = AnimKind.SnapBack,
                Attacker = mesh,
                StartPos = mesh.Position,
                EndPos = originPos,
                Duration = 0.22f
            };
            return;
        }

        if (!_isOrbitDragging) return;
        _isOrbitDragging = false;

        if (_dragDistance < 9f)
        {
            string? sq = GetSquareUnderPointer(screenPos);
            if (sq != null) OnSquareClicked(sq);
            else ClearSelection();
        }
    }

    private void OnSquareClicked(string square)
    {
        if (IsAnimating || _board.IsGameOver() || !IsHumanTurn()) return;

        if (_selectedSquare != null)
        {
            ChessMove? matching = FindMatchingMove(square);
            if (matching.HasValue)
            {
                ExecuteMove(matching.Value, customStartPos: null);
                return;
            }
        }

        Piece piece = _board.GetPiece(square);
        if (!piece.IsEmpty && piece.Color == _board.Turn)
        {
            _selectedSquare = square;
            _validMoves = _board.GenerateLegalMovesForSquare(square, false);
            _board3D.ShowMoveHighlights(square, _validMoves);
            _audio.PlaySelect();
        }
        else
        {
            ClearSelection();
        }
    }

    private ChessMove? FindMatchingMove(string targetSquare)
    {
        for (int i = 0; i < _validMoves.Count; i++)
        {
            ChessMove m = _validMoves[i];
            if (m.ToSquare == targetSquare)
            {
                if (m.IsPromotion && m.Promotion != PieceType.Queen) continue;
                return m;
            }
        }
        return null;
    }

    private string? GetSquareUnderPointer(Vector2 screenPos)
    {
        Camera3D cam = _cameraCtrl.Camera;
        Vector3 from = cam.ProjectRayOrigin(screenPos);
        Vector3 to = from + cam.ProjectRayNormal(screenPos) * 100f;
        var space = GetWorld3D().DirectSpaceState;

        // 1. Check Pieces first (Layer 2)
        var pieceQuery = PhysicsRayQueryParameters3D.Create(from, to, ChessBoard3D.PieceCollisionLayer);
        var pieceHit = space.IntersectRay(pieceQuery);
        if (pieceHit.Count > 0 && pieceHit["collider"].AsGodotObject() is Node colNode)
        {
            if (colNode.GetParent() is Piece3D piece3D && !string.IsNullOrEmpty(piece3D.Square))
                return piece3D.Square;
        }

        // 2. Check Board Tiles (Layer 1)
        var tileQuery = PhysicsRayQueryParameters3D.Create(from, to, ChessBoard3D.TileCollisionLayer);
        var tileHit = space.IntersectRay(tileQuery);
        if (tileHit.Count > 0 && tileHit["collider"].AsGodotObject() is Node tileCol && tileCol.HasMeta("square"))
        {
            return tileCol.GetMeta("square").AsString();
        }

        return null;
    }

    private Vector3? IntersectBoardPlane(Vector2 screenPos)
    {
        Camera3D cam = _cameraCtrl.Camera;
        Vector3 origin = cam.ProjectRayOrigin(screenPos);
        Vector3 dir = cam.ProjectRayNormal(screenPos);
        var plane = new Plane(Vector3.Up, _boardAnchor.GlobalPosition.Y);
        Vector3? worldHit = plane.IntersectsRay(origin, dir);
        return worldHit.HasValue ? _boardAnchor.ToLocal(worldHit.Value) : null;
    }

    // -------------------------------------------------------------------------
    // MAIN LOOP: PROCEDURAL ANIMATIONS + PIECE IDLE
    // -------------------------------------------------------------------------
    public override void _Process(double delta)
    {
        float dt = MathF.Min((float)delta, 0.1f);
        _elapsed += dt;

        _cameraCtrl.UpdateFreeMovement(dt, allowInput: !_hud.IsPauseMenuOpen && !_hud.IsGameOverOverlayOpen);

        if (_activeAnim != null)
        {
            StepAnimation(_activeAnim, dt);
            return;
        }

        foreach (var kvp in _pieceNodes)
        {
            bool isSel = kvp.Key == _selectedSquare;
            bool isDrag = _isDraggingPiece && kvp.Value == _draggedPiece;
            kvp.Value.UpdateIdle(_elapsed, isSel, isDrag);
        }
    }

    private void StepAnimation(ActiveAnimation anim, float dt)
    {
        anim.Elapsed += dt;
        float t = Math.Clamp(anim.Elapsed / anim.Duration, 0f, 1f);

        if (anim.Kind == AnimKind.SnapBack)
        {
            float ease = 1f - MathF.Pow(1f - t, 3f);
            Vector3 pos = anim.StartPos.Lerp(anim.EndPos, ease);
            pos.Y = (1f - ease) * anim.StartPos.Y;
            anim.Attacker.Position = pos;
            anim.Attacker.Rotation *= (1f - ease);

            if (t >= 1f)
            {
                anim.Attacker.Position = anim.EndPos;
                anim.Attacker.Rotation = Vector3.Zero;
                _activeAnim = null;
            }
            return;
        }

        if (anim.Kind == AnimKind.Glide)
        {
            float ease = t < 0.5f ? 4f * t * t * t : 1f - MathF.Pow(-2f * t + 2f, 3f) * 0.5f;
            Vector3 pos = anim.StartPos.Lerp(anim.EndPos, ease);
            bool isKnight = anim.Attacker.PieceType == PieceType.Knight;

            if (isKnight)
            {
                pos.Y = Mathf.Sin(t * Mathf.Pi) * 1.45f;
                anim.Attacker.Rotation = new Vector3(Mathf.Sin(t * Mathf.Pi) * 0.28f, 0f, 0f);
            }
            else
            {
                pos.Y = Mathf.Sin(t * Mathf.Pi) * 0.16f;
                Vector3 dir = (anim.EndPos - anim.StartPos).Normalized();
                anim.Attacker.Rotation = new Vector3(
                    dir.Z * Mathf.Sin(t * Mathf.Pi) * 0.14f,
                    0f,
                    -dir.X * Mathf.Sin(t * Mathf.Pi) * 0.14f
                );
            }
            anim.Attacker.Position = pos;

            if (anim.CastlingRook != null)
            {
                Vector3 rPos = anim.RookStart.Lerp(anim.RookEnd, ease);
                rPos.Y = Mathf.Sin(t * Mathf.Pi) * 0.25f;
                anim.CastlingRook.Position = rPos;
            }

            if (t >= 1f)
            {
                if (anim.CastlingRook != null)
                {
                    anim.CastlingRook.Position = anim.RookEnd;
                    anim.CastlingRook.BasePosition = anim.RookEnd;
                }
                FinalizeMove(anim.Attacker, anim.Move);
            }
            return;
        }

        if (anim.Kind == AnimKind.AttackShatter)
        {
            Vector3 dir = (anim.EndPos - anim.StartPos).Normalized();

            if (t < 0.55f)
            {
                float p = t / 0.55f;
                float ease = 1f - MathF.Pow(1f - p, 2f);
                Vector3 pos = anim.StartPos.Lerp(anim.StrikePoint, ease);
                pos.Y = Mathf.Sin(p * Mathf.Pi * 0.5f) * 0.95f;
                anim.Attacker.Position = pos;
                anim.Attacker.Rotation = new Vector3(-dir.Z * p * 0.45f, 0f, dir.X * p * 0.45f);
            }
            else if (t < 0.72f)
            {
                float p = (t - 0.55f) / 0.17f;
                Vector3 pos = anim.StrikePoint.Lerp(anim.EndPos, p);
                pos.Y = (1f - p) * 0.95f;
                anim.Attacker.Position = pos;
                anim.Attacker.Rotation = new Vector3(
                    dir.Z * Mathf.Sin(p * Mathf.Pi) * 0.65f,
                    0f,
                    -dir.X * Mathf.Sin(p * Mathf.Pi) * 0.65f
                );

                if (p >= 0.45f && !anim.Shattered && anim.Defender != null)
                {
                    anim.Shattered = true;
                    _audio.PlayAttackShatter();
                    _shatterSystem.SpawnExplosion(anim.Defender.Position, anim.Defender.PieceColor, anim.Defender.TopHeight, _materials);
                    _pieceNodes.Remove(anim.Defender.Square);
                    anim.Defender.QueueFree();
                    anim.Defender = null;
                }
            }
            else
            {
                float p = (t - 0.72f) / 0.28f;
                anim.Attacker.Position = new Vector3(anim.EndPos.X, 0f, anim.EndPos.Z);
                anim.Attacker.Rotation *= (1f - p);
            }

            if (t >= 1f)
            {
                FinalizeMove(anim.Attacker, anim.Move);
            }
        }
    }
}

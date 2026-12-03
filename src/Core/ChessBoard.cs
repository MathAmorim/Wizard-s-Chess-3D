using System;
using System.Collections.Generic;
using System.Text;

namespace WizardsChess.Core;

/// <summary>
/// Complete FIDE chess rules engine in pure C# (zero Godot dependencies).
/// Board layout: row 0 = rank 8 (Black back rank) down to row 7 = rank 1 (White back rank).
/// col 0 = file 'a' to col 7 = file 'h'. Square index = row * 8 + col.
/// </summary>
public sealed class ChessBoard
{
    public const string InitialFen = "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1";

    private readonly Piece[] _squares = new Piece[64];
    private readonly Stack<UndoRecord> _undoStack = new(128);
    private readonly List<string> _positionKeys = new(128);

    public PieceColor Turn { get; private set; } = PieceColor.White;
    public CastlingRights Castling { get; private set; } = CastlingRights.All;
    public int EnPassantSquare { get; private set; } = -1;
    public int HalfMoveClock { get; private set; }
    public int FullMoveNumber { get; private set; } = 1;
    public int WhiteKingSquare { get; private set; } = 60;
    public int BlackKingSquare { get; private set; } = 4;

    private static readonly (int dr, int dc)[] KnightOffsets =
    {
        (-2, -1), (-2, 1), (-1, -2), (-1, 2),
        (1, -2), (1, 2), (2, -1), (2, 1)
    };

    private static readonly (int dr, int dc)[] BishopDirs = { (-1, -1), (-1, 1), (1, -1), (1, 1) };
    private static readonly (int dr, int dc)[] RookDirs = { (-1, 0), (1, 0), (0, -1), (0, 1) };
    private static readonly (int dr, int dc)[] QueenDirs =
    {
        (-1, -1), (-1, 1), (1, -1), (1, 1),
        (-1, 0), (1, 0), (0, -1), (0, 1)
    };

    private static readonly PieceType[] PromotionTypes =
    {
        PieceType.Queen, PieceType.Rook, PieceType.Bishop, PieceType.Knight
    };

    private struct UndoRecord
    {
        public ChessMove Move;
        public Piece CapturedPiece;
        public int CapturedSquare;
        public CastlingRights PrevCastling;
        public int PrevEnPassant;
        public int PrevHalfMove;
        public int PrevFullMove;
        public int PrevWhiteKing;
        public int PrevBlackKing;
    }

    public ChessBoard()
    {
        Reset();
    }

    public ChessBoard(string fen)
    {
        LoadFen(fen);
    }

    public Piece GetPiece(int sq) => (uint)sq < 64 ? _squares[sq] : Piece.Empty;
    public Piece GetPiece(int row, int col) => SquareUtil.IsValid(row, col) ? _squares[row * 8 + col] : Piece.Empty;
    public Piece GetPiece(string algebraic)
    {
        int sq = SquareUtil.AlgebraicToIndex(algebraic);
        return sq >= 0 ? _squares[sq] : Piece.Empty;
    }

    public void Reset() => LoadFen(InitialFen);

    public ChessBoard Clone()
    {
        var copy = new ChessBoard();
        Array.Copy(_squares, copy._squares, 64);
        copy.Turn = Turn;
        copy.Castling = Castling;
        copy.EnPassantSquare = EnPassantSquare;
        copy.HalfMoveClock = HalfMoveClock;
        copy.FullMoveNumber = FullMoveNumber;
        copy.WhiteKingSquare = WhiteKingSquare;
        copy.BlackKingSquare = BlackKingSquare;
        copy._undoStack.Clear();
        copy._positionKeys.Clear();
        copy._positionKeys.AddRange(_positionKeys);
        return copy;
    }

    public void LoadFen(string fen)
    {
        Array.Fill(_squares, Piece.Empty);
        _undoStack.Clear();
        _positionKeys.Clear();

        string[] parts = fen.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2) throw new ArgumentException($"Invalid FEN: {fen}");

        string[] ranks = parts[0].Split('/');
        if (ranks.Length != 8) throw new ArgumentException($"Invalid FEN board: {fen}");

        WhiteKingSquare = -1;
        BlackKingSquare = -1;

        for (int r = 0; r < 8; r++)
        {
            int c = 0;
            foreach (char ch in ranks[r])
            {
                if (ch >= '1' && ch <= '8')
                {
                    c += ch - '0';
                }
                else
                {
                    Piece p = Piece.FromFenChar(ch);
                    int sq = r * 8 + c;
                    _squares[sq] = p;
                    if (p.Type == PieceType.King)
                    {
                        if (p.Color == PieceColor.White) WhiteKingSquare = sq;
                        else BlackKingSquare = sq;
                    }
                    c++;
                }
            }
        }

        Turn = parts[1] == "b" ? PieceColor.Black : PieceColor.White;

        Castling = CastlingRights.None;
        if (parts.Length > 2 && parts[2] != "-")
        {
            foreach (char ch in parts[2])
            {
                if (ch == 'K') Castling |= CastlingRights.WhiteKing;
                else if (ch == 'Q') Castling |= CastlingRights.WhiteQueen;
                else if (ch == 'k') Castling |= CastlingRights.BlackKing;
                else if (ch == 'q') Castling |= CastlingRights.BlackQueen;
            }
        }

        EnPassantSquare = (parts.Length > 3 && parts[3] != "-")
            ? SquareUtil.AlgebraicToIndex(parts[3])
            : -1;

        HalfMoveClock = parts.Length > 4 && int.TryParse(parts[4], out int hm) ? hm : 0;
        FullMoveNumber = parts.Length > 5 && int.TryParse(parts[5], out int fm) ? fm : 1;

        _positionKeys.Add(GetPositionKey());
    }

    public string ToFen()
    {
        var sb = new StringBuilder(72);
        for (int r = 0; r < 8; r++)
        {
            int empty = 0;
            for (int c = 0; c < 8; c++)
            {
                Piece p = _squares[r * 8 + c];
                if (p.IsEmpty)
                {
                    empty++;
                }
                else
                {
                    if (empty > 0)
                    {
                        sb.Append(empty);
                        empty = 0;
                    }
                    sb.Append(p.ToFenChar());
                }
            }
            if (empty > 0) sb.Append(empty);
            if (r < 7) sb.Append('/');
        }

        sb.Append(' ');
        sb.Append(Turn == PieceColor.White ? 'w' : 'b');
        sb.Append(' ');

        if (Castling == CastlingRights.None)
        {
            sb.Append('-');
        }
        else
        {
            if ((Castling & CastlingRights.WhiteKing) != 0) sb.Append('K');
            if ((Castling & CastlingRights.WhiteQueen) != 0) sb.Append('Q');
            if ((Castling & CastlingRights.BlackKing) != 0) sb.Append('k');
            if ((Castling & CastlingRights.BlackQueen) != 0) sb.Append('q');
        }

        sb.Append(' ');
        sb.Append(EnPassantSquare >= 0 ? SquareUtil.IndexToAlgebraic(EnPassantSquare) : "-");
        sb.Append(' ');
        sb.Append(HalfMoveClock);
        sb.Append(' ');
        sb.Append(FullMoveNumber);
        return sb.ToString();
    }

    /// <summary>
    /// Compact key: piece placement + active color + castling rights (matches JS getPositionKey).
    /// </summary>
    public string GetPositionKey()
    {
        string fen = ToFen();
        int spaces = 0;
        for (int i = 0; i < fen.Length; i++)
        {
            if (fen[i] == ' ')
            {
                spaces++;
                if (spaces == 3) return fen[..i];
            }
        }
        return fen;
    }

    /// <summary>
    /// Fast zero-allocation 64-bit position hash (piece placement + active color + castling rights).
    /// Used by the AI engine to detect repetitions without allocating FEN strings.
    /// </summary>
    public ulong ComputePositionHash()
    {
        ulong hash = 14695981039346656037UL;
        for (int sq = 0; sq < 64; sq++)
        {
            Piece p = _squares[sq];
            byte code = (byte)(((byte)p.Type) | (((byte)p.Color) << 4));
            hash ^= code;
            hash *= 1099511628211UL;
        }
        hash ^= (byte)Turn;
        hash *= 1099511628211UL;
        hash ^= (byte)Castling;
        hash *= 1099511628211UL;
        return hash;
    }

    /// <summary>
    /// Opening book key: piece placement + active color.
    /// </summary>
    public string GetBookKey()
    {
        string fen = ToFen();
        int spaces = 0;
        for (int i = 0; i < fen.Length; i++)
        {
            if (fen[i] == ' ')
            {
                spaces++;
                if (spaces == 2) return fen[..i];
            }
        }
        return fen;
    }

    public bool IsSquareAttacked(int sq, PieceColor byColor)
    {
        int r = sq >> 3;
        int c = sq & 7;

        // Pawn attacks
        int pawnSourceRow = byColor == PieceColor.White ? r + 1 : r - 1;
        if ((uint)pawnSourceRow < 8)
        {
            if (c > 0)
            {
                Piece p = _squares[pawnSourceRow * 8 + (c - 1)];
                if (p.Type == PieceType.Pawn && p.Color == byColor) return true;
            }
            if (c < 7)
            {
                Piece p = _squares[pawnSourceRow * 8 + (c + 1)];
                if (p.Type == PieceType.Pawn && p.Color == byColor) return true;
            }
        }

        // Knight attacks
        for (int i = 0; i < KnightOffsets.Length; i++)
        {
            int nr = r + KnightOffsets[i].dr;
            int nc = c + KnightOffsets[i].dc;
            if ((uint)nr < 8 && (uint)nc < 8)
            {
                Piece p = _squares[nr * 8 + nc];
                if (p.Type == PieceType.Knight && p.Color == byColor) return true;
            }
        }

        // King attacks
        for (int dr = -1; dr <= 1; dr++)
        {
            for (int dc = -1; dc <= 1; dc++)
            {
                if (dr == 0 && dc == 0) continue;
                int nr = r + dr;
                int nc = c + dc;
                if ((uint)nr < 8 && (uint)nc < 8)
                {
                    Piece p = _squares[nr * 8 + nc];
                    if (p.Type == PieceType.King && p.Color == byColor) return true;
                }
            }
        }

        // Diagonal sliders (Bishop / Queen)
        for (int i = 0; i < BishopDirs.Length; i++)
        {
            int nr = r + BishopDirs[i].dr;
            int nc = c + BishopDirs[i].dc;
            while ((uint)nr < 8 && (uint)nc < 8)
            {
                Piece p = _squares[nr * 8 + nc];
                if (!p.IsEmpty)
                {
                    if (p.Color == byColor && (p.Type == PieceType.Bishop || p.Type == PieceType.Queen))
                        return true;
                    break;
                }
                nr += BishopDirs[i].dr;
                nc += BishopDirs[i].dc;
            }
        }

        // Orthogonal sliders (Rook / Queen)
        for (int i = 0; i < RookDirs.Length; i++)
        {
            int nr = r + RookDirs[i].dr;
            int nc = c + RookDirs[i].dc;
            while ((uint)nr < 8 && (uint)nc < 8)
            {
                Piece p = _squares[nr * 8 + nc];
                if (!p.IsEmpty)
                {
                    if (p.Color == byColor && (p.Type == PieceType.Rook || p.Type == PieceType.Queen))
                        return true;
                    break;
                }
                nr += RookDirs[i].dr;
                nc += RookDirs[i].dc;
            }
        }

        return false;
    }

    public bool IsInCheck(PieceColor color)
    {
        int kingSq = color == PieceColor.White ? WhiteKingSquare : BlackKingSquare;
        return kingSq >= 0 && IsSquareAttacked(kingSq, color.Opposite());
    }

    public bool IsInCheck() => IsInCheck(Turn);

    public void GenerateLegalMovesInto(List<ChessMove> destination, List<ChessMove> scratchPseudo, bool capturesOrPromotionsOnly = false)
    {
        destination.Clear();
        scratchPseudo.Clear();
        GeneratePseudoLegalMoves(scratchPseudo, capturesOrPromotionsOnly);

        PieceColor mover = Turn;
        for (int i = 0; i < scratchPseudo.Count; i++)
        {
            ChessMove m = scratchPseudo[i];
            MakeMoveInternal(m, trackPositionKey: false);
            bool inCheck = IsInCheck(mover);
            UndoMoveInternal(trackPositionKey: false);

            if (!inCheck)
            {
                destination.Add(m);
            }
        }
    }

    public List<ChessMove> GenerateLegalMoves(bool capturesOrPromotionsOnly = false, bool computeSan = false)
    {
        var pseudo = new List<ChessMove>(48);
        GeneratePseudoLegalMoves(pseudo, capturesOrPromotionsOnly);

        var legal = new List<ChessMove>(pseudo.Count);
        PieceColor mover = Turn;

        for (int i = 0; i < pseudo.Count; i++)
        {
            ChessMove m = pseudo[i];
            MakeMoveInternal(m, trackPositionKey: false);
            bool inCheck = IsInCheck(mover);
            UndoMoveInternal(trackPositionKey: false);

            if (!inCheck)
            {
                legal.Add(m);
            }
        }

        if (computeSan)
        {
            for (int i = 0; i < legal.Count; i++)
            {
                ChessMove m = legal[i];
                m.San = BuildSan(m, legal);
                legal[i] = m;
            }
        }

        return legal;
    }

    public List<ChessMove> GenerateLegalMovesForSquare(string algebraic, bool computeSan = false)
    {
        int sq = SquareUtil.AlgebraicToIndex(algebraic);
        if (sq < 0) return new List<ChessMove>();
        var all = GenerateLegalMoves(false, computeSan);
        var filtered = new List<ChessMove>(16);
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].From == sq) filtered.Add(all[i]);
        }
        return filtered;
    }

    private void GeneratePseudoLegalMoves(List<ChessMove> moves, bool noisyOnly)
    {
        PieceColor us = Turn;
        PieceColor them = us.Opposite();

        for (int sq = 0; sq < 64; sq++)
        {
            Piece p = _squares[sq];
            if (p.IsEmpty || p.Color != us) continue;

            int r = sq >> 3;
            int c = sq & 7;

            switch (p.Type)
            {
                case PieceType.Pawn:
                    GeneratePawnMoves(moves, sq, r, c, us, them, noisyOnly);
                    break;
                case PieceType.Knight:
                    GenerateStepMoves(moves, sq, r, c, us, PieceType.Knight, KnightOffsets, noisyOnly);
                    break;
                case PieceType.Bishop:
                    GenerateSlidingMoves(moves, sq, r, c, us, PieceType.Bishop, BishopDirs, noisyOnly);
                    break;
                case PieceType.Rook:
                    GenerateSlidingMoves(moves, sq, r, c, us, PieceType.Rook, RookDirs, noisyOnly);
                    break;
                case PieceType.Queen:
                    GenerateSlidingMoves(moves, sq, r, c, us, PieceType.Queen, QueenDirs, noisyOnly);
                    break;
                case PieceType.King:
                    GenerateStepMoves(moves, sq, r, c, us, PieceType.King, QueenDirs, noisyOnly);
                    if (!noisyOnly) GenerateCastlingMoves(moves, us, them);
                    break;
            }
        }
    }

    private void GeneratePawnMoves(List<ChessMove> moves, int sq, int r, int c, PieceColor us, PieceColor them, bool noisyOnly)
    {
        int dir = us == PieceColor.White ? -1 : 1;
        int startRow = us == PieceColor.White ? 6 : 1;
        int promoRow = us == PieceColor.White ? 0 : 7;

        int oneStepRow = r + dir;
        if ((uint)oneStepRow < 8)
        {
            int oneSq = oneStepRow * 8 + c;
            if (_squares[oneSq].IsEmpty)
            {
                if (oneStepRow == promoRow)
                {
                    AddPromotionMoves(moves, sq, oneSq, us, PieceType.None, MoveFlags.Promotion);
                }
                else if (!noisyOnly)
                {
                    moves.Add(new ChessMove
                    {
                        From = sq, To = oneSq, Piece = PieceType.Pawn, Color = us,
                        Captured = PieceType.None, Promotion = PieceType.None, Flags = MoveFlags.None, San = ""
                    });

                    if (r == startRow)
                    {
                        int twoSq = (r + dir * 2) * 8 + c;
                        if (_squares[twoSq].IsEmpty)
                        {
                            moves.Add(new ChessMove
                            {
                                From = sq, To = twoSq, Piece = PieceType.Pawn, Color = us,
                                Captured = PieceType.None, Promotion = PieceType.None, Flags = MoveFlags.DoublePawnPush, San = ""
                            });
                        }
                    }
                }
            }

            // Captures (diagonal left & right)
            for (int dc = -1; dc <= 1; dc += 2)
            {
                int nc = c + dc;
                if ((uint)nc >= 8) continue;
                int targetSq = oneStepRow * 8 + nc;
                Piece target = _squares[targetSq];

                if (!target.IsEmpty && target.Color == them)
                {
                    if (oneStepRow == promoRow)
                    {
                        AddPromotionMoves(moves, sq, targetSq, us, target.Type, MoveFlags.Capture | MoveFlags.Promotion);
                    }
                    else
                    {
                        moves.Add(new ChessMove
                        {
                            From = sq, To = targetSq, Piece = PieceType.Pawn, Color = us,
                            Captured = target.Type, Promotion = PieceType.None, Flags = MoveFlags.Capture, San = ""
                        });
                    }
                }
                else if (targetSq == EnPassantSquare)
                {
                    moves.Add(new ChessMove
                    {
                        From = sq, To = targetSq, Piece = PieceType.Pawn, Color = us,
                        Captured = PieceType.Pawn, Promotion = PieceType.None, Flags = MoveFlags.EnPassant, San = ""
                    });
                }
            }
        }
    }

    private static void AddPromotionMoves(List<ChessMove> moves, int from, int to, PieceColor color, PieceType captured, MoveFlags flags)
    {
        for (int i = 0; i < PromotionTypes.Length; i++)
        {
            moves.Add(new ChessMove
            {
                From = from, To = to, Piece = PieceType.Pawn, Color = color,
                Captured = captured, Promotion = PromotionTypes[i], Flags = flags, San = ""
            });
        }
    }

    private void GenerateStepMoves(List<ChessMove> moves, int sq, int r, int c, PieceColor us, PieceType type, (int dr, int dc)[] offsets, bool noisyOnly)
    {
        for (int i = 0; i < offsets.Length; i++)
        {
            int nr = r + offsets[i].dr;
            int nc = c + offsets[i].dc;
            if ((uint)nr >= 8 || (uint)nc >= 8) continue;

            int targetSq = nr * 8 + nc;
            Piece target = _squares[targetSq];
            if (target.IsEmpty)
            {
                if (!noisyOnly)
                {
                    moves.Add(new ChessMove
                    {
                        From = sq, To = targetSq, Piece = type, Color = us,
                        Captured = PieceType.None, Promotion = PieceType.None, Flags = MoveFlags.None, San = ""
                    });
                }
            }
            else if (target.Color != us)
            {
                moves.Add(new ChessMove
                {
                    From = sq, To = targetSq, Piece = type, Color = us,
                    Captured = target.Type, Promotion = PieceType.None, Flags = MoveFlags.Capture, San = ""
                });
            }
        }
    }

    private void GenerateSlidingMoves(List<ChessMove> moves, int sq, int r, int c, PieceColor us, PieceType type, (int dr, int dc)[] dirs, bool noisyOnly)
    {
        for (int i = 0; i < dirs.Length; i++)
        {
            int nr = r + dirs[i].dr;
            int nc = c + dirs[i].dc;
            while ((uint)nr < 8 && (uint)nc < 8)
            {
                int targetSq = nr * 8 + nc;
                Piece target = _squares[targetSq];
                if (target.IsEmpty)
                {
                    if (!noisyOnly)
                    {
                        moves.Add(new ChessMove
                        {
                            From = sq, To = targetSq, Piece = type, Color = us,
                            Captured = PieceType.None, Promotion = PieceType.None, Flags = MoveFlags.None, San = ""
                        });
                    }
                }
                else
                {
                    if (target.Color != us)
                    {
                        moves.Add(new ChessMove
                        {
                            From = sq, To = targetSq, Piece = type, Color = us,
                            Captured = target.Type, Promotion = PieceType.None, Flags = MoveFlags.Capture, San = ""
                        });
                    }
                    break;
                }
                nr += dirs[i].dr;
                nc += dirs[i].dc;
            }
        }
    }

    private void GenerateCastlingMoves(List<ChessMove> moves, PieceColor us, PieceColor them)
    {
        if (us == PieceColor.White)
        {
            if (WhiteKingSquare != 60) return;
            if ((Castling & CastlingRights.WhiteKing) != 0 &&
                _squares[61].IsEmpty && _squares[62].IsEmpty &&
                _squares[63].Type == PieceType.Rook && _squares[63].Color == PieceColor.White &&
                !IsSquareAttacked(60, them) && !IsSquareAttacked(61, them) && !IsSquareAttacked(62, them))
            {
                moves.Add(new ChessMove
                {
                    From = 60, To = 62, Piece = PieceType.King, Color = us,
                    Captured = PieceType.None, Promotion = PieceType.None, Flags = MoveFlags.CastleKing, San = ""
                });
            }
            if ((Castling & CastlingRights.WhiteQueen) != 0 &&
                _squares[59].IsEmpty && _squares[58].IsEmpty && _squares[57].IsEmpty &&
                _squares[56].Type == PieceType.Rook && _squares[56].Color == PieceColor.White &&
                !IsSquareAttacked(60, them) && !IsSquareAttacked(59, them) && !IsSquareAttacked(58, them))
            {
                moves.Add(new ChessMove
                {
                    From = 60, To = 58, Piece = PieceType.King, Color = us,
                    Captured = PieceType.None, Promotion = PieceType.None, Flags = MoveFlags.CastleQueen, San = ""
                });
            }
        }
        else
        {
            if (BlackKingSquare != 4) return;
            if ((Castling & CastlingRights.BlackKing) != 0 &&
                _squares[5].IsEmpty && _squares[6].IsEmpty &&
                _squares[7].Type == PieceType.Rook && _squares[7].Color == PieceColor.Black &&
                !IsSquareAttacked(4, them) && !IsSquareAttacked(5, them) && !IsSquareAttacked(6, them))
            {
                moves.Add(new ChessMove
                {
                    From = 4, To = 6, Piece = PieceType.King, Color = us,
                    Captured = PieceType.None, Promotion = PieceType.None, Flags = MoveFlags.CastleKing, San = ""
                });
            }
            if ((Castling & CastlingRights.BlackQueen) != 0 &&
                _squares[3].IsEmpty && _squares[2].IsEmpty && _squares[1].IsEmpty &&
                _squares[0].Type == PieceType.Rook && _squares[0].Color == PieceColor.Black &&
                !IsSquareAttacked(4, them) && !IsSquareAttacked(3, them) && !IsSquareAttacked(2, them))
            {
                moves.Add(new ChessMove
                {
                    From = 4, To = 2, Piece = PieceType.King, Color = us,
                    Captured = PieceType.None, Promotion = PieceType.None, Flags = MoveFlags.CastleQueen, San = ""
                });
            }
        }
    }

    public ChessMove MakeMove(ChessMove move, bool computeSan = true)
    {
        if (computeSan && string.IsNullOrEmpty(move.San))
        {
            var legal = GenerateLegalMoves(false, false);
            move.San = BuildSan(move, legal);
        }
        MakeMoveInternal(move, trackPositionKey: true);
        return move;
    }

    public bool TryMakeMove(string fromSq, string toSq, PieceType promotion, out ChessMove executed)
    {
        executed = default;
        int from = SquareUtil.AlgebraicToIndex(fromSq);
        int to = SquareUtil.AlgebraicToIndex(toSq);
        if (from < 0 || to < 0) return false;

        var legal = GenerateLegalMoves(false, false);
        for (int i = 0; i < legal.Count; i++)
        {
            ChessMove m = legal[i];
            if (m.From == from && m.To == to)
            {
                if (m.IsPromotion && m.Promotion != promotion) continue;
                m.San = BuildSan(m, legal);
                MakeMoveInternal(m, trackPositionKey: true);
                executed = m;
                return true;
            }
        }
        return false;
    }

    public bool UndoMove()
    {
        if (_undoStack.Count == 0) return false;
        UndoMoveInternal(trackPositionKey: true);
        return true;
    }

    public void MakeMoveFast(ChessMove move) => MakeMoveInternal(move, trackPositionKey: false);
    public void UndoMoveFast() => UndoMoveInternal(trackPositionKey: false);

    private void MakeMoveInternal(ChessMove move, bool trackPositionKey)
    {
        var rec = new UndoRecord
        {
            Move = move,
            CapturedPiece = Piece.Empty,
            CapturedSquare = move.To,
            PrevCastling = Castling,
            PrevEnPassant = EnPassantSquare,
            PrevHalfMove = HalfMoveClock,
            PrevFullMove = FullMoveNumber,
            PrevWhiteKing = WhiteKingSquare,
            PrevBlackKing = BlackKingSquare
        };

        Piece moving = _squares[move.From];
        _squares[move.From] = Piece.Empty;

        if (move.IsEnPassant)
        {
            int epCapSq = (move.Color == PieceColor.White) ? move.To + 8 : move.To - 8;
            rec.CapturedSquare = epCapSq;
            rec.CapturedPiece = _squares[epCapSq];
            _squares[epCapSq] = Piece.Empty;
        }
        else
        {
            rec.CapturedPiece = _squares[move.To];
        }

        _squares[move.To] = move.IsPromotion
            ? new Piece(move.Promotion, move.Color)
            : moving;

        // Castling rook shift
        if (move.IsCastleKing)
        {
            if (move.Color == PieceColor.White)
            {
                _squares[61] = _squares[63];
                _squares[63] = Piece.Empty;
            }
            else
            {
                _squares[5] = _squares[7];
                _squares[7] = Piece.Empty;
            }
        }
        else if (move.IsCastleQueen)
        {
            if (move.Color == PieceColor.White)
            {
                _squares[59] = _squares[56];
                _squares[56] = Piece.Empty;
            }
            else
            {
                _squares[3] = _squares[0];
                _squares[0] = Piece.Empty;
            }
        }

        // Update King squares
        if (moving.Type == PieceType.King)
        {
            if (moving.Color == PieceColor.White) WhiteKingSquare = move.To;
            else BlackKingSquare = move.To;
        }

        // Update castling rights
        if (move.From == 60 || move.To == 60) Castling &= ~(CastlingRights.WhiteKing | CastlingRights.WhiteQueen);
        if (move.From == 4 || move.To == 4) Castling &= ~(CastlingRights.BlackKing | CastlingRights.BlackQueen);
        if (move.From == 63 || move.To == 63) Castling &= ~CastlingRights.WhiteKing;
        if (move.From == 56 || move.To == 56) Castling &= ~CastlingRights.WhiteQueen;
        if (move.From == 7 || move.To == 7) Castling &= ~CastlingRights.BlackKing;
        if (move.From == 0 || move.To == 0) Castling &= ~CastlingRights.BlackQueen;

        // Update en passant target
        if ((move.Flags & MoveFlags.DoublePawnPush) != 0)
        {
            EnPassantSquare = (move.From + move.To) / 2;
        }
        else
        {
            EnPassantSquare = -1;
        }

        // Clocks
        if (moving.Type == PieceType.Pawn || move.IsCapture)
            HalfMoveClock = 0;
        else
            HalfMoveClock++;

        if (Turn == PieceColor.Black) FullMoveNumber++;
        Turn = Turn.Opposite();

        _undoStack.Push(rec);
        if (trackPositionKey) _positionKeys.Add(GetPositionKey());
    }

    private void UndoMoveInternal(bool trackPositionKey)
    {
        UndoRecord rec = _undoStack.Pop();
        if (trackPositionKey && _positionKeys.Count > 1)
        {
            _positionKeys.RemoveAt(_positionKeys.Count - 1);
        }

        ChessMove move = rec.Move;
        Turn = Turn.Opposite();
        Castling = rec.PrevCastling;
        EnPassantSquare = rec.PrevEnPassant;
        HalfMoveClock = rec.PrevHalfMove;
        FullMoveNumber = rec.PrevFullMove;
        WhiteKingSquare = rec.PrevWhiteKing;
        BlackKingSquare = rec.PrevBlackKing;

        // Restore moving piece
        Piece originalPiece = new(move.Piece, move.Color);
        _squares[move.From] = originalPiece;
        _squares[move.To] = Piece.Empty;

        // Restore captured piece
        if (!rec.CapturedPiece.IsEmpty)
        {
            _squares[rec.CapturedSquare] = rec.CapturedPiece;
        }

        // Undo castling rook
        if (move.IsCastleKing)
        {
            if (move.Color == PieceColor.White)
            {
                _squares[63] = _squares[61];
                _squares[61] = Piece.Empty;
            }
            else
            {
                _squares[7] = _squares[5];
                _squares[5] = Piece.Empty;
            }
        }
        else if (move.IsCastleQueen)
        {
            if (move.Color == PieceColor.White)
            {
                _squares[56] = _squares[59];
                _squares[59] = Piece.Empty;
            }
            else
            {
                _squares[0] = _squares[3];
                _squares[3] = Piece.Empty;
            }
        }
    }

    private string BuildSan(ChessMove move, List<ChessMove> allLegalMoves)
    {
        var sb = new StringBuilder(8);
        if (move.IsCastleKing)
        {
            sb.Append("O-O");
        }
        else if (move.IsCastleQueen)
        {
            sb.Append("O-O-O");
        }
        else
        {
            if (move.Piece != PieceType.Pawn)
            {
                sb.Append(SquareUtil.PieceTypeToSanUpper(move.Piece));

                // Disambiguation
                bool sameFile = false;
                bool sameRank = false;
                bool ambiguous = false;
                int fromRow = move.From >> 3;
                int fromCol = move.From & 7;

                for (int i = 0; i < allLegalMoves.Count; i++)
                {
                    ChessMove other = allLegalMoves[i];
                    if (other.From == move.From) continue;
                    if (other.To == move.To && other.Piece == move.Piece)
                    {
                        ambiguous = true;
                        if ((other.From & 7) == fromCol) sameFile = true;
                        if ((other.From >> 3) == fromRow) sameRank = true;
                    }
                }

                if (ambiguous)
                {
                    if (!sameFile)
                    {
                        sb.Append((char)('a' + fromCol));
                    }
                    else if (!sameRank)
                    {
                        sb.Append((char)('8' - fromRow));
                    }
                    else
                    {
                        sb.Append((char)('a' + fromCol));
                        sb.Append((char)('8' - fromRow));
                    }
                }
            }
            else if (move.IsCapture)
            {
                sb.Append((char)('a' + (move.From & 7)));
            }

            if (move.IsCapture) sb.Append('x');
            sb.Append(SquareUtil.IndexToAlgebraic(move.To));

            if (move.IsPromotion)
            {
                sb.Append('=');
                sb.Append(SquareUtil.PieceTypeToSanUpper(move.Promotion));
            }
        }

        // Check / Checkmate suffix
        MakeMoveInternal(move, trackPositionKey: false);
        bool opponentInCheck = IsInCheck(Turn);
        if (opponentInCheck)
        {
            bool hasResponse = HasAnyLegalMove();
            sb.Append(hasResponse ? '+' : '#');
        }
        UndoMoveInternal(trackPositionKey: false);

        return sb.ToString();
    }

    public bool HasAnyLegalMove()
    {
        var pseudo = new List<ChessMove>(48);
        GeneratePseudoLegalMoves(pseudo, false);
        PieceColor mover = Turn;
        for (int i = 0; i < pseudo.Count; i++)
        {
            MakeMoveInternal(pseudo[i], trackPositionKey: false);
            bool inCheck = IsInCheck(mover);
            UndoMoveInternal(trackPositionKey: false);
            if (!inCheck) return true;
        }
        return false;
    }

    public bool IsCheckmate() => IsInCheck() && !HasAnyLegalMove();
    public bool IsStalemate() => !IsInCheck() && !HasAnyLegalMove();
    public bool IsFiftyMoveDraw() => HalfMoveClock >= 100;

    public bool IsThreefoldRepetition()
    {
        string current = GetPositionKey();
        int count = 0;
        for (int i = 0; i < _positionKeys.Count; i++)
        {
            if (_positionKeys[i] == current) count++;
            if (count >= 3) return true;
        }
        return false;
    }

    public bool IsInsufficientMaterial()
    {
        int knights = 0, bishops = 0;
        int bishopSquareColor = -1;
        for (int sq = 0; sq < 64; sq++)
        {
            Piece p = _squares[sq];
            if (p.IsEmpty || p.Type == PieceType.King) continue;
            if (p.Type == PieceType.Pawn || p.Type == PieceType.Rook || p.Type == PieceType.Queen)
                return false;
            if (p.Type == PieceType.Knight) knights++;
            else if (p.Type == PieceType.Bishop)
            {
                bishops++;
                int sqColor = ((sq >> 3) + (sq & 7)) & 1;
                if (bishopSquareColor == -1) bishopSquareColor = sqColor;
                else if (bishopSquareColor != sqColor) return false;
            }
        }
        int totalMinors = knights + bishops;
        return totalMinors <= 1 || (knights == 0 && bishops >= 2);
    }

    public bool IsDraw() => IsStalemate() || IsFiftyMoveDraw() || IsThreefoldRepetition() || IsInsufficientMaterial();
    public bool IsGameOver() => IsCheckmate() || IsDraw();

    public static string BuildPgn(IReadOnlyList<MoveLogEntry> moveLog)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < moveLog.Count; i += 2)
        {
            int turnNum = (i / 2) + 1;
            if (i > 0) sb.Append(' ');
            sb.Append(turnNum).Append(". ").Append(moveLog[i].San);
            if (i + 1 < moveLog.Count)
            {
                sb.Append(' ').Append(moveLog[i + 1].San);
            }
        }
        return sb.ToString();
    }
}

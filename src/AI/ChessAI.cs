using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using WizardsChess.Core;

namespace WizardsChess.AI;

public enum AiDifficulty
{
    Easy,
    Medium,
    Master
}

public readonly record struct AiTelemetry(string Depth, int Nodes, int Score);

public readonly record struct AiSearchResult(ChessMove? BestMove, AiTelemetry Telemetry);

public sealed class ChessAI
{
    private const int InfinityScore = 1_000_000;

    private static readonly HashSet<int> CenterSquares = new()
    {
        SquareUtil.AlgebraicToIndex("d4"),
        SquareUtil.AlgebraicToIndex("d5"),
        SquareUtil.AlgebraicToIndex("e4"),
        SquareUtil.AlgebraicToIndex("e5")
    };

    private static readonly HashSet<int> ExtendedCenterSquares = new()
    {
        SquareUtil.AlgebraicToIndex("c3"), SquareUtil.AlgebraicToIndex("d3"),
        SquareUtil.AlgebraicToIndex("e3"), SquareUtil.AlgebraicToIndex("f3"),
        SquareUtil.AlgebraicToIndex("c4"), SquareUtil.AlgebraicToIndex("f4"),
        SquareUtil.AlgebraicToIndex("c5"), SquareUtil.AlgebraicToIndex("f5"),
        SquareUtil.AlgebraicToIndex("c6"), SquareUtil.AlgebraicToIndex("d6"),
        SquareUtil.AlgebraicToIndex("e6"), SquareUtil.AlgebraicToIndex("f6")
    };

    private int _nodesEvaluated;
    private readonly string?[,] _killerMoves = new string?[12, 2];
    private List<string> _positionHistory = new();
    private MoveLogEntry? _lastWhiteMove;
    private MoveLogEntry? _lastBlackMove;
    private readonly Random _rng = new();

    public Task<AiSearchResult> FindBestMoveAsync(
        string fen,
        AiDifficulty difficulty,
        int moveLogLength,
        IReadOnlyList<string> positionHistory,
        MoveLogEntry? lastWhiteMove,
        MoveLogEntry? lastBlackMove,
        CancellationToken ct = default)
    {
        var historyCopy = new List<string>(positionHistory);
        return Task.Run(() => FindBestMove(fen, difficulty, moveLogLength, historyCopy, lastWhiteMove, lastBlackMove, ct), ct);
    }

    public AiSearchResult FindBestMove(
        string fen,
        AiDifficulty difficulty,
        int moveLogLength,
        IReadOnlyList<string> positionHistory,
        MoveLogEntry? lastWhiteMove,
        MoveLogEntry? lastBlackMove,
        CancellationToken ct = default)
    {
        _positionHistory = new List<string>(positionHistory);
        _lastWhiteMove = lastWhiteMove;
        _lastBlackMove = lastBlackMove;
        Array.Clear(_killerMoves, 0, _killerMoves.Length);

        var board = new ChessBoard(fen);
        PieceColor aiColor = board.Turn;
        GamePhase phase = ChessEvaluators.DetectGamePhase(board, moveLogLength);
        var legalMoves = OrderMoves(board.GenerateLegalMoves(false, false), 0, phase);

        if (legalMoves.Count == 0)
        {
            return new AiSearchResult(null, new AiTelemetry("0", 0, 0));
        }

        // 1. Grandmaster Opening Book
        if (difficulty != AiDifficulty.Easy && moveLogLength < 10)
        {
            string bookKey = board.GetBookKey();
            if (ChessEvaluators.OpeningBook.TryGetValue(bookKey, out string[]? candidates) && candidates.Length > 0)
            {
                var matching = new List<ChessMove>();
                for (int i = 0; i < legalMoves.Count; i++)
                {
                    string uci = legalMoves[i].FromSquare + legalMoves[i].ToSquare;
                    for (int j = 0; j < candidates.Length; j++)
                    {
                        if (candidates[j] == uci)
                        {
                            matching.Add(legalMoves[i]);
                            break;
                        }
                    }
                }
                if (matching.Count > 0)
                {
                    ChessMove chosen = matching[_rng.Next(matching.Count)];
                    return new AiSearchResult(chosen, new AiTelemetry("Livro", 1, 25));
                }
            }
        }

        _nodesEvaluated = 0;
        int searchDepth;
        double noiseRange;
        bool useQuiescence;

        switch (difficulty)
        {
            case AiDifficulty.Easy:
                searchDepth = 1;
                noiseRange = 55.0;
                useQuiescence = false;
                break;
            case AiDifficulty.Master:
                searchDepth = 4;
                noiseRange = 0.0;
                useQuiescence = true;
                break;
            default: // Medium
                searchDepth = 3;
                noiseRange = 12.0;
                useQuiescence = true;
                break;
        }

        ChessMove bestMove = legalMoves[0];
        double bestScore = -InfinityScore;
        int alpha = -InfinityScore;
        const int beta = InfinityScore;

        for (int i = 0; i < legalMoves.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            ChessMove move = legalMoves[i];

            // Skip underpromotions in root search to keep branching focused unless it's the only option
            if (move.IsPromotion && move.Promotion != PieceType.Queen && move.Promotion != PieceType.Knight)
                continue;

            board.MakeMoveFast(move);
            int rootAdjustment = ComputeRootMoveBonus(board, move, aiColor, phase);
            int rawScore = -Negamax(board, searchDepth - 1, -beta, -alpha, 1, useQuiescence, phase, ct);
            board.UndoMoveFast();

            double totalScore = rawScore + rootAdjustment + (_rng.NextDouble() - 0.5) * noiseRange;

            if (totalScore > bestScore)
            {
                bestScore = totalScore;
                bestMove = move;
            }
            if ((int)totalScore > alpha)
            {
                alpha = (int)totalScore;
            }
        }

        string depthLabel = useQuiescence ? $"{searchDepth}+Q" : $"{searchDepth}";
        return new AiSearchResult(bestMove, new AiTelemetry(depthLabel, _nodesEvaluated, (int)Math.Round(bestScore)));
    }

    private int Negamax(ChessBoard board, int depth, int alpha, int beta, int ply, bool useQuiescence, GamePhase phase, CancellationToken ct)
    {
        if ((_nodesEvaluated & 1023) == 0) ct.ThrowIfCancellationRequested();
        _nodesEvaluated++;

        if (ply > 0 && CountPositionRepetitions(board) >= 1)
        {
            return -95;
        }

        var moves = board.GenerateLegalMoves(false, false);
        if (moves.Count == 0)
        {
            if (board.IsInCheck())
            {
                return -95000 + ply * 120;
            }
            return 0; // Stalemate
        }

        if (board.IsFiftyMoveDraw() || board.IsInsufficientMaterial())
        {
            return 0;
        }

        if (depth <= 0)
        {
            if (useQuiescence)
            {
                return QuiescenceNegamax(board, alpha, beta, 3, phase, ct);
            }
            return ChessEvaluators.EvaluateForSideToMove(board, phase);
        }

        var ordered = OrderMoves(moves, ply, phase);
        int bestScore = -InfinityScore;

        for (int i = 0; i < ordered.Count; i++)
        {
            ChessMove move = ordered[i];
            if (move.IsPromotion && move.Promotion != PieceType.Queen) continue;

            board.MakeMoveFast(move);
            int score = -Negamax(board, depth - 1, -beta, -alpha, ply + 1, useQuiescence, phase, ct);
            board.UndoMoveFast();

            if (score > bestScore) bestScore = score;
            if (score > alpha) alpha = score;
            if (alpha >= beta)
            {
                if (!move.IsCapture && ply < _killerMoves.GetLength(0))
                {
                    string key = move.FromSquare + move.ToSquare;
                    if (_killerMoves[ply, 0] != key)
                    {
                        _killerMoves[ply, 1] = _killerMoves[ply, 0];
                        _killerMoves[ply, 0] = key;
                    }
                }
                break;
            }
        }

        return bestScore;
    }

    private int QuiescenceNegamax(ChessBoard board, int alpha, int beta, int qDepthLeft, GamePhase phase, CancellationToken ct)
    {
        if ((_nodesEvaluated & 1023) == 0) ct.ThrowIfCancellationRequested();
        _nodesEvaluated++;

        if (board.IsCheckmate())
        {
            return -95000 - qDepthLeft * 50;
        }
        if (board.IsDraw())
        {
            return 0;
        }

        int standPat = ChessEvaluators.EvaluateForSideToMove(board, phase);
        if (qDepthLeft <= 0) return standPat;

        if (standPat >= beta) return beta;
        if (standPat > alpha) alpha = standPat;

        var noisy = OrderMoves(board.GenerateLegalMoves(capturesOrPromotionsOnly: true, computeSan: false), 0, phase);
        for (int i = 0; i < noisy.Count; i++)
        {
            ChessMove move = noisy[i];
            if (move.IsPromotion && move.Promotion != PieceType.Queen) continue;

            board.MakeMoveFast(move);
            int score = -QuiescenceNegamax(board, -beta, -alpha, qDepthLeft - 1, phase, ct);
            board.UndoMoveFast();

            if (score >= beta) return beta;
            if (score > alpha) alpha = score;
        }

        return alpha;
    }

    private List<ChessMove> OrderMoves(List<ChessMove> moves, int ply, GamePhase phase)
    {
        string? k0 = ply < _killerMoves.GetLength(0) ? _killerMoves[ply, 0] : null;
        string? k1 = ply < _killerMoves.GetLength(0) ? _killerMoves[ply, 1] : null;

        var scored = new (ChessMove Move, int Priority)[moves.Count];
        for (int i = 0; i < moves.Count; i++)
        {
            ChessMove m = moves[i];
            int priority = 0;

            if (m.IsCapture)
            {
                int victimVal = ChessEvaluators.GetPieceValue(m.Captured);
                int attackerVal = ChessEvaluators.GetPieceValue(m.Piece);
                priority += 10000 + victimVal * 12 - attackerVal;
            }

            if (m.IsPromotion)
            {
                priority += 9000 + ChessEvaluators.GetPieceValue(m.Promotion);
            }

            if (!m.IsCapture && (k0 != null || k1 != null))
            {
                string key = m.FromSquare + m.ToSquare;
                if (key == k0 || key == k1) priority += 4500;
            }

            if (m.IsCastle) priority += 1800;

            if (CenterSquares.Contains(m.To))
                priority += 260;
            else if (ExtendedCenterSquares.Contains(m.To) && (m.Piece == PieceType.Knight || m.Piece == PieceType.Bishop))
                priority += 180;

            if (m.Piece == PieceType.Rook && !m.IsCapture && phase == GamePhase.Opening)
                priority -= 500;

            scored[i] = (m, priority);
        }

        Array.Sort(scored, (a, b) => b.Priority.CompareTo(a.Priority));

        var result = new List<ChessMove>(moves.Count);
        for (int i = 0; i < scored.Length; i++) result.Add(scored[i].Move);
        return result;
    }

    private int ComputeRootMoveBonus(ChessBoard boardAfterMove, ChessMove move, PieceColor aiColor, GamePhase phase)
    {
        int adjustment = 0;

        int repCount = CountPositionRepetitions(boardAfterMove);
        if (repCount >= 1)
        {
            adjustment -= 220 * repCount;
        }

        MoveLogEntry? prevAiMove = aiColor == PieceColor.White ? _lastWhiteMove : _lastBlackMove;
        if (prevAiMove != null && !move.IsCapture && !boardAfterMove.IsInCheck())
        {
            if (move.Piece == prevAiMove.Piece && move.FromSquare == prevAiMove.To && move.ToSquare == prevAiMove.From)
            {
                adjustment -= 240;
            }
            else if (move.Piece == PieceType.Rook && prevAiMove.Piece == PieceType.Rook && !prevAiMove.IsCapture)
            {
                adjustment -= 135;
            }
        }

        if (phase == GamePhase.Opening)
        {
            if (move.IsCastle) adjustment += 75;

            int backRow = aiColor == PieceColor.White ? 7 : 0;
            if ((move.Piece == PieceType.Knight || move.Piece == PieceType.Bishop) &&
                SquareUtil.Row(move.From) == backRow && SquareUtil.Row(move.To) != backRow)
            {
                adjustment += 38;
            }

            if (move.Piece == PieceType.Rook && !move.IsCapture)
            {
                adjustment -= 95;
            }

            if (move.Piece == PieceType.King && !move.IsCastle)
            {
                adjustment -= 110;
            }
        }

        return adjustment;
    }

    private int CountPositionRepetitions(ChessBoard board)
    {
        string key = board.GetPositionKey();
        int count = 0;
        for (int i = 0; i < _positionHistory.Count; i++)
        {
            if (_positionHistory[i] == key) count++;
        }
        return count;
    }
}

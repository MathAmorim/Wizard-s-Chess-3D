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
    private const int MaxSearchPlies = 20;

    private static readonly bool[] CenterSquareTable = BuildSquareMask("d4", "d5", "e4", "e5");
    private static readonly bool[] ExtendedCenterTable = BuildSquareMask(
        "c3", "d3", "e3", "f3", "c4", "f4", "c5", "f5", "c6", "d6", "e6", "f6");

    private int _nodesEvaluated;
    private readonly int[,] _killerMoves = new int[MaxSearchPlies, 2];
    private ulong[] _positionHashes = Array.Empty<ulong>();
    private MoveLogEntry? _lastWhiteMove;
    private MoveLogEntry? _lastBlackMove;
    private readonly Random _rng = new();

    // Reusable per-ply buffers to eliminate GC pauses during Negamax/Quiescence
    private readonly List<ChessMove>[] _legalBuffers;
    private readonly List<ChessMove>[] _pseudoBuffers;
    private readonly int[][] _priorityBuffers;

    public ChessAI()
    {
        _legalBuffers = new List<ChessMove>[MaxSearchPlies];
        _pseudoBuffers = new List<ChessMove>[MaxSearchPlies];
        _priorityBuffers = new int[MaxSearchPlies][];
        for (int i = 0; i < MaxSearchPlies; i++)
        {
            _legalBuffers[i] = new List<ChessMove>(64);
            _pseudoBuffers[i] = new List<ChessMove>(64);
            _priorityBuffers[i] = new int[256];
        }
    }

    private static bool[] BuildSquareMask(params string[] squares)
    {
        var mask = new bool[64];
        foreach (string s in squares)
        {
            int idx = SquareUtil.AlgebraicToIndex(s);
            if (idx >= 0) mask[idx] = true;
        }
        return mask;
    }

    private static int PackMove(ChessMove m) => (m.From << 6) | m.To;

    public Task<AiSearchResult> FindBestMoveAsync(
        string fen,
        AiDifficulty difficulty,
        int moveLogLength,
        IReadOnlyList<ulong> positionHashes,
        MoveLogEntry? lastWhiteMove,
        MoveLogEntry? lastBlackMove,
        CancellationToken ct = default)
    {
        ulong[] hashesCopy = new ulong[positionHashes.Count];
        for (int i = 0; i < positionHashes.Count; i++) hashesCopy[i] = positionHashes[i];
        return Task.Run(() => FindBestMove(fen, difficulty, moveLogLength, hashesCopy, lastWhiteMove, lastBlackMove, ct), ct);
    }

    public AiSearchResult FindBestMove(
        string fen,
        AiDifficulty difficulty,
        int moveLogLength,
        IReadOnlyList<ulong> positionHashes,
        MoveLogEntry? lastWhiteMove,
        MoveLogEntry? lastBlackMove,
        CancellationToken ct = default)
    {
        _positionHashes = new ulong[positionHashes.Count];
        for (int i = 0; i < positionHashes.Count; i++) _positionHashes[i] = positionHashes[i];
        _lastWhiteMove = lastWhiteMove;
        _lastBlackMove = lastBlackMove;
        Array.Clear(_killerMoves, 0, _killerMoves.Length);

        var board = new ChessBoard(fen);
        PieceColor aiColor = board.Turn;
        GamePhase phase = ChessEvaluators.DetectGamePhase(board, moveLogLength);

        var rootMoves = _legalBuffers[0];
        board.GenerateLegalMovesInto(rootMoves, _pseudoBuffers[0], capturesOrPromotionsOnly: false);
        if (rootMoves.Count == 0)
        {
            return new AiSearchResult(null, new AiTelemetry("0", 0, 0));
        }

        OrderMovesInPlace(rootMoves, 0, phase);

        // 1. Grandmaster Opening Book
        if (difficulty != AiDifficulty.Easy && moveLogLength < 10)
        {
            string bookKey = board.GetBookKey();
            if (ChessEvaluators.OpeningBook.TryGetValue(bookKey, out string[]? candidates) && candidates.Length > 0)
            {
                var matching = new List<ChessMove>(4);
                for (int i = 0; i < rootMoves.Count; i++)
                {
                    string uci = rootMoves[i].FromSquare + rootMoves[i].ToSquare;
                    for (int j = 0; j < candidates.Length; j++)
                    {
                        if (candidates[j] == uci)
                        {
                            matching.Add(rootMoves[i]);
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

        ChessMove bestMove = rootMoves[0];
        double bestScore = -InfinityScore;
        int alpha = -InfinityScore;
        const int beta = InfinityScore;

        for (int i = 0; i < rootMoves.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            ChessMove move = rootMoves[i];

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
        if ((_nodesEvaluated & 2047) == 0) ct.ThrowIfCancellationRequested();
        _nodesEvaluated++;

        if (ply > 0 && CountPositionRepetitions(board.ComputePositionHash()) >= 1)
        {
            return -95;
        }

        if (board.IsFiftyMoveDraw() || board.IsInsufficientMaterial())
        {
            return 0;
        }

        int bufIdx = ply < MaxSearchPlies ? ply : MaxSearchPlies - 1;
        var moves = _legalBuffers[bufIdx];
        board.GenerateLegalMovesInto(moves, _pseudoBuffers[bufIdx], capturesOrPromotionsOnly: false);

        if (moves.Count == 0)
        {
            return board.IsInCheck() ? -95000 + ply * 120 : 0;
        }

        if (depth <= 0)
        {
            if (useQuiescence)
            {
                return QuiescenceNegamax(board, alpha, beta, 3, ply, phase, ct);
            }
            return ChessEvaluators.EvaluateForSideToMove(board, phase);
        }

        OrderMovesInPlace(moves, bufIdx, phase);
        int bestScore = -InfinityScore;

        for (int i = 0; i < moves.Count; i++)
        {
            ChessMove move = moves[i];
            if (move.IsPromotion && move.Promotion != PieceType.Queen) continue;

            board.MakeMoveFast(move);
            int score = -Negamax(board, depth - 1, -beta, -alpha, ply + 1, useQuiescence, phase, ct);
            board.UndoMoveFast();

            if (score > bestScore) bestScore = score;
            if (score > alpha) alpha = score;
            if (alpha >= beta)
            {
                if (!move.IsCapture && ply < MaxSearchPlies)
                {
                    int packed = PackMove(move);
                    if (_killerMoves[ply, 0] != packed)
                    {
                        _killerMoves[ply, 1] = _killerMoves[ply, 0];
                        _killerMoves[ply, 0] = packed;
                    }
                }
                break;
            }
        }

        return bestScore;
    }

    private int QuiescenceNegamax(ChessBoard board, int alpha, int beta, int qDepthLeft, int ply, GamePhase phase, CancellationToken ct)
    {
        if ((_nodesEvaluated & 2047) == 0) ct.ThrowIfCancellationRequested();
        _nodesEvaluated++;

        int standPat = ChessEvaluators.EvaluateForSideToMove(board, phase);
        if (qDepthLeft <= 0) return standPat;

        if (standPat >= beta) return beta;
        if (standPat > alpha) alpha = standPat;

        int bufIdx = ply < MaxSearchPlies ? ply : MaxSearchPlies - 1;
        var noisy = _legalBuffers[bufIdx];
        board.GenerateLegalMovesInto(noisy, _pseudoBuffers[bufIdx], capturesOrPromotionsOnly: true);

        if (noisy.Count == 0) return alpha;

        OrderMovesInPlace(noisy, bufIdx, phase);

        for (int i = 0; i < noisy.Count; i++)
        {
            ChessMove move = noisy[i];
            if (move.IsPromotion && move.Promotion != PieceType.Queen) continue;

            board.MakeMoveFast(move);
            int score = -QuiescenceNegamax(board, -beta, -alpha, qDepthLeft - 1, ply + 1, phase, ct);
            board.UndoMoveFast();

            if (score >= beta) return beta;
            if (score > alpha) alpha = score;
        }

        return alpha;
    }

    private void OrderMovesInPlace(List<ChessMove> moves, int ply, GamePhase phase)
    {
        int count = moves.Count;
        if (count <= 1) return;

        int k0 = ply < MaxSearchPlies ? _killerMoves[ply, 0] : 0;
        int k1 = ply < MaxSearchPlies ? _killerMoves[ply, 1] : 0;

        int[] priorities = _priorityBuffers[ply];
        if (priorities.Length < count)
        {
            priorities = new int[count];
            _priorityBuffers[ply] = priorities;
        }

        for (int i = 0; i < count; i++)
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

            if (!m.IsCapture && (k0 != 0 || k1 != 0))
            {
                int packed = PackMove(m);
                if (packed == k0 || packed == k1) priority += 4500;
            }

            if (m.IsCastle) priority += 1800;

            if (CenterSquareTable[m.To])
                priority += 260;
            else if (ExtendedCenterTable[m.To] && (m.Piece == PieceType.Knight || m.Piece == PieceType.Bishop))
                priority += 180;

            if (m.Piece == PieceType.Rook && !m.IsCapture && phase == GamePhase.Opening)
                priority -= 500;

            priorities[i] = priority;
        }

        // Insertion sort descending (fast for 20-45 chess moves, zero allocations)
        for (int i = 1; i < count; i++)
        {
            int keyP = priorities[i];
            ChessMove keyM = moves[i];
            int j = i - 1;
            while (j >= 0 && priorities[j] < keyP)
            {
                priorities[j + 1] = priorities[j];
                moves[j + 1] = moves[j];
                j--;
            }
            priorities[j + 1] = keyP;
            moves[j + 1] = keyM;
        }
    }

    private int ComputeRootMoveBonus(ChessBoard boardAfterMove, ChessMove move, PieceColor aiColor, GamePhase phase)
    {
        int adjustment = 0;

        int repCount = CountPositionRepetitions(boardAfterMove.ComputePositionHash());
        if (repCount >= 1)
        {
            adjustment -= 220 * repCount;
        }

        MoveLogEntry? prevAiMove = aiColor == PieceColor.White ? _lastWhiteMove : _lastBlackMove;
        if (prevAiMove != null && !move.IsCapture && !boardAfterMove.IsInCheck())
        {
            int prevFrom = SquareUtil.AlgebraicToIndex(prevAiMove.From);
            int prevTo = SquareUtil.AlgebraicToIndex(prevAiMove.To);
            if (move.Piece == prevAiMove.Piece && move.From == prevTo && move.To == prevFrom)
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

    private int CountPositionRepetitions(ulong hash)
    {
        int count = 0;
        for (int i = 0; i < _positionHashes.Length; i++)
        {
            if (_positionHashes[i] == hash) count++;
        }
        return count;
    }
}

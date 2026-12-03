using System;
using System.Collections.Generic;
using WizardsChess.Core;

namespace WizardsChess.AI;

public enum GamePhase
{
    Opening,
    Middlegame,
    Endgame
}

public static class ChessEvaluators
{
    public static int GetPieceValue(PieceType type) => type switch
    {
        PieceType.Pawn => 100,
        PieceType.Knight => 320,
        PieceType.Bishop => 330,
        PieceType.Rook => 500,
        PieceType.Queen => 900,
        PieceType.King => 20000,
        _ => 0
    };

    private static readonly int[,] PstPawn =
    {
        {  0,   0,   0,   0,   0,   0,   0,   0 },
        { 50,  50,  50,  50,  50,  50,  50,  50 },
        { 10,  10,  20,  30,  30,  20,  10,  10 },
        {  5,   5,  10,  25,  25,  10,   5,   5 },
        {  0,   0,   0,  20,  20,   0,   0,   0 },
        {  5,  -5, -10,   0,   0, -10,  -5,   5 },
        {  5,  10,  10, -20, -20,  10,  10,   5 },
        {  0,   0,   0,   0,   0,   0,   0,   0 }
    };

    private static readonly int[,] PstKnight =
    {
        { -50, -40, -30, -30, -30, -30, -40, -50 },
        { -40, -20,   0,   0,   0,   0, -20, -40 },
        { -30,   0,  10,  15,  15,  10,   0, -30 },
        { -30,   5,  15,  20,  20,  15,   5, -30 },
        { -30,   0,  15,  20,  20,  15,   0, -30 },
        { -30,   5,  10,  15,  15,  10,   5, -30 },
        { -40, -20,   0,   5,   5,   0, -20, -40 },
        { -50, -40, -30, -30, -30, -30, -40, -50 }
    };

    private static readonly int[,] PstBishop =
    {
        { -20, -10, -10, -10, -10, -10, -10, -20 },
        { -10,   0,   0,   0,   0,   0,   0, -10 },
        { -10,   0,   5,  10,  10,   5,   0, -10 },
        { -10,   5,   5,  10,  10,   5,   5, -10 },
        { -10,   0,  10,  10,  10,  10,   0, -10 },
        { -10,  10,  10,  10,  10,  10,  10, -10 },
        { -10,   5,   0,   0,   0,   0,   5, -10 },
        { -20, -10, -10, -10, -10, -10, -10, -20 }
    };

    private static readonly int[,] PstRook =
    {
        {  0,   0,   0,   0,   0,   0,   0,   0 },
        {  5,  10,  10,  10,  10,  10,  10,   5 },
        { -5,   0,   0,   0,   0,   0,   0,  -5 },
        { -5,   0,   0,   0,   0,   0,   0,  -5 },
        { -5,   0,   0,   0,   0,   0,   0,  -5 },
        { -5,   0,   0,   0,   0,   0,   0,  -5 },
        { -5,   0,   0,   0,   0,   0,   0,  -5 },
        {  0,   0,   0,   5,   5,   0,   0,   0 }
    };

    private static readonly int[,] PstQueen =
    {
        { -20, -10, -10,  -5,  -5, -10, -10, -20 },
        { -10,   0,   0,   0,   0,   0,   0, -10 },
        { -10,   0,   5,   5,   5,   5,   0, -10 },
        {  -5,   0,   5,   5,   5,   5,   0,  -5 },
        {   0,   0,   5,   5,   5,   5,   0,  -5 },
        { -10,   5,   5,   5,   5,   5,   0, -10 },
        { -10,   0,   5,   0,   0,   0,   0, -10 },
        { -20, -10, -10,  -5,  -5, -10, -10, -20 }
    };

    private static readonly int[,] PstKingMid =
    {
        { -30, -40, -40, -50, -50, -40, -40, -30 },
        { -30, -40, -40, -50, -50, -40, -40, -30 },
        { -30, -40, -40, -50, -50, -40, -40, -30 },
        { -30, -40, -40, -50, -50, -40, -40, -30 },
        { -20, -30, -30, -40, -40, -30, -30, -20 },
        { -10, -20, -20, -20, -20, -20, -20, -10 },
        {  20,  20,   0,   0,   0,   0,  20,  20 },
        {  20,  30,  10,   0,   0,  10,  30,  20 }
    };

    private static readonly int[,] PstKingEndgame =
    {
        { -50, -40, -30, -20, -20, -30, -40, -50 },
        { -30, -20, -10,   0,   0, -10, -20, -30 },
        { -30, -10,  20,  30,  30,  20, -10, -30 },
        { -30, -10,  30,  40,  40,  30, -10, -30 },
        { -30, -10,  30,  40,  40,  30, -10, -30 },
        { -30, -10,  20,  30,  30,  20, -10, -30 },
        { -30, -30,   0,   0,   0,   0, -30, -30 },
        { -50, -30, -30, -30, -30, -30, -30, -50 }
    };

    public static readonly Dictionary<string, string[]> OpeningBook = new()
    {
        ["rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w"] = new[] { "e2e4", "d2d4", "g1f3", "c2c4" },
        ["rnbqkbnr/pppppppp/8/8/4P3/8/PPPP1PPP/RNBQKBNR b"] = new[] { "e7e5", "c7c5", "e7e6", "c7c6" },
        ["rnbqkbnr/pppppppp/8/8/3P4/8/PPP1PPPP/RNBQKBNR b"] = new[] { "d7d5", "g8f6", "e7e6" },
        ["rnbqkbnr/pppppppp/8/8/8/5N2/PPPPPPPP/RNBQKB1R b"] = new[] { "d7d5", "g8f6", "c7c5" },
        ["rnbqkbnr/pppppppp/8/8/2P5/8/PP1PPPPP/RNBQKBNR b"] = new[] { "e7e5", "g8f6", "c7c5" },
        ["rnbqkbnr/pppp1ppp/8/4p3/4P3/8/PPPP1PPP/RNBQKBNR w"] = new[] { "g1f3", "f1c4", "b1c3" },
        ["rnbqkbnr/pppp1ppp/8/4p3/4P3/5N2/PPPP1PPP/RNBQKB1R b"] = new[] { "b8c6", "g8f6" },
        ["r1bqkbnr/pppp1ppp/2n5/4p3/4P3/5N2/PPPP1PPP/RNBQKB1R w"] = new[] { "f1c4", "f1b5", "d2d4" },
        ["r1bqkbnr/pppp1ppp/2n5/4p3/2B1P3/5N2/PPPP1PPP/RNBQK2R b"] = new[] { "f8c5", "g8f6" },
        ["r1bqkbnr/pppp1ppp/2n5/1B2p3/4P3/5N2/PPPP1PPP/RNBQK2R b"] = new[] { "a7a6", "g8f6" },
        ["rnbqkbnr/pp1ppppp/8/2p5/4P3/8/PPPP1PPP/RNBQKBNR w"] = new[] { "g1f3", "b1c3" },
        ["rnbqkbnr/pp1ppppp/8/2p5/4P3/5N2/PPPP1PPP/RNBQKB1R b"] = new[] { "d7d6", "b8c6", "e7e6" },
        ["rnbqkbnr/ppp1pppp/8/3p4/3P4/8/PPP1PPPP/RNBQKBNR w"] = new[] { "c2c4", "g1f3", "c1f4" },
        ["rnbqkbnr/ppp1pppp/8/3p4/2PP4/8/PP2PPPP/RNBQKBNR b"] = new[] { "e7e6", "c7c6", "g8f6" }
    };

    public static GamePhase DetectGamePhase(ChessBoard board, int moveLogLength)
    {
        int nonPawnMaterial = 0;
        for (int sq = 0; sq < 64; sq++)
        {
            Piece p = board.GetPiece(sq);
            if (!p.IsEmpty && p.Type != PieceType.Pawn && p.Type != PieceType.King)
            {
                nonPawnMaterial += GetPieceValue(p.Type);
            }
        }
        if (moveLogLength < 16 && nonPawnMaterial >= 4200) return GamePhase.Opening;
        if (nonPawnMaterial <= 2200) return GamePhase.Endgame;
        return GamePhase.Middlegame;
    }

    public static int GetPositionalScore(PieceType type, int tableRow, int col, GamePhase phase)
    {
        return type switch
        {
            PieceType.Pawn => PstPawn[tableRow, col],
            PieceType.Knight => PstKnight[tableRow, col],
            PieceType.Bishop => PstBishop[tableRow, col],
            PieceType.Rook => PstRook[tableRow, col],
            PieceType.Queen => PstQueen[tableRow, col],
            PieceType.King => phase == GamePhase.Endgame ? PstKingEndgame[tableRow, col] : PstKingMid[tableRow, col],
            _ => 0
        };
    }

    public static int EvaluateWhiteMinusBlack(ChessBoard board, GamePhase phase)
    {
        int whiteScore = 0;
        int blackScore = 0;

        int wkR = 7, wkC = 4;
        int bkR = 0, bkC = 4;

        Span<int> whitePawnsOnFile = stackalloc int[8];
        Span<int> blackPawnsOnFile = stackalloc int[8];

        for (int r = 0; r < 8; r++)
        {
            for (int f = 0; f < 8; f++)
            {
                Piece p = board.GetPiece(r, f);
                if (p.IsEmpty) continue;
                if (p.Type == PieceType.Pawn)
                {
                    if (p.Color == PieceColor.White) whitePawnsOnFile[f]++;
                    else blackPawnsOnFile[f]++;
                }
                else if (p.Type == PieceType.King)
                {
                    if (p.Color == PieceColor.White) { wkR = r; wkC = f; }
                    else { bkR = r; bkC = f; }
                }
            }
        }

        for (int r = 0; r < 8; r++)
        {
            for (int f = 0; f < 8; f++)
            {
                Piece p = board.GetPiece(r, f);
                if (p.IsEmpty) continue;

                int baseMaterial = GetPieceValue(p.Type);
                int tableRow = p.Color == PieceColor.White ? r : 7 - r;
                int positional = GetPositionalScore(p.Type, tableRow, f, phase);
                int bonus = 0;

                // Minor piece development
                if (p.Type == PieceType.Knight || p.Type == PieceType.Bishop)
                {
                    if ((p.Color == PieceColor.White && r == 7) || (p.Color == PieceColor.Black && r == 0))
                        bonus -= 22;
                    else
                        bonus += 14;
                }

                // Rook heuristics
                if (p.Type == PieceType.Rook)
                {
                    int friendlyPawns = p.Color == PieceColor.White ? whitePawnsOnFile[f] : blackPawnsOnFile[f];
                    int enemyPawns = p.Color == PieceColor.White ? blackPawnsOnFile[f] : whitePawnsOnFile[f];

                    if (friendlyPawns == 0 && enemyPawns == 0) bonus += 28;
                    else if (friendlyPawns == 0 && enemyPawns > 0) bonus += 15;

                    if ((p.Color == PieceColor.White && r == 1) || (p.Color == PieceColor.Black && r == 6))
                        bonus += 32;

                    if (phase == GamePhase.Opening)
                    {
                        if (p.Color == PieceColor.White && r == 7 && f != 0 && f != 7 && f != 3 && f != 4 && f != 5)
                            bonus -= 35;
                        else if (p.Color == PieceColor.Black && r == 0 && f != 0 && f != 7 && f != 3 && f != 4 && f != 5)
                            bonus -= 35;
                    }
                }

                // Doubled pawns
                if (p.Type == PieceType.Pawn)
                {
                    int friendlyCount = p.Color == PieceColor.White ? whitePawnsOnFile[f] : blackPawnsOnFile[f];
                    if (friendlyCount > 1) bonus -= 14;
                }

                // Castled king safety
                if (p.Type == PieceType.King && phase != GamePhase.Endgame)
                {
                    if (p.Color == PieceColor.White && r == 7 && (f == 6 || f == 2)) bonus += 48;
                    else if (p.Color == PieceColor.Black && r == 0 && (f == 6 || f == 2)) bonus += 48;
                }

                if (p.Color == PieceColor.White)
                    whiteScore += baseMaterial + positional + bonus;
                else
                    blackScore += baseMaterial + positional + bonus;
            }
        }

        int diff = whiteScore - blackScore;

        // Endgame mop-up evaluation
        if (phase == GamePhase.Endgame || Math.Abs(diff) > 350)
        {
            int kingDist = Math.Abs(wkR - bkR) + Math.Abs(wkC - bkC);
            if (diff > 200)
            {
                double blackCenterDist = Math.Abs(bkR - 3.5) + Math.Abs(bkC - 3.5);
                diff += (int)Math.Round(blackCenterDist * 14.0 + (14 - kingDist) * 6.0);
            }
            else if (diff < -200)
            {
                double whiteCenterDist = Math.Abs(wkR - 3.5) + Math.Abs(wkC - 3.5);
                diff -= (int)Math.Round(whiteCenterDist * 14.0 + (14 - kingDist) * 6.0);
            }
        }

        // Active check pressure bonus
        if (board.IsInCheck())
        {
            diff += board.Turn == PieceColor.White ? -30 : 30;
        }

        return diff;
    }

    public static int EvaluateForSideToMove(ChessBoard board, GamePhase phase)
    {
        int whiteMinusBlack = EvaluateWhiteMinusBlack(board, phase);
        return board.Turn == PieceColor.White ? whiteMinusBlack : -whiteMinusBlack;
    }
}

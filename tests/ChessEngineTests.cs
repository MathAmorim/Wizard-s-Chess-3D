using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using WizardsChess.AI;
using WizardsChess.Core;

namespace WizardsChess.Tests;

internal static class Program
{
    private static int _passed;
    private static int _failed;

    private static async Task<int> Main()
    {
        Run("Initial FEN & 20 legal moves", TestInitialPosition);
        Run("Perft depth 1, 2, 3 (20, 400, 8902)", TestPerft);
        Run("Castling kingside & queenside + through-check block", TestCastling);
        Run("En passant capture & undo", TestEnPassant);
        Run("Pawn promotion & SAN/PT/PGN", TestPromotionAndSan);
        Run("Fool's Mate checkmate detection", TestCheckmate);
        Run("Stalemate detection", TestStalemate);
        Run("Threefold repetition detection", TestThreefoldRepetition);
        Run("AI Opening Book lookup", TestAiOpeningBook);
        await RunAsync("AI finds Mate-in-1 asynchronously", TestAiMateInOneAsync);

        Console.WriteLine($"\nSummary: {_passed} passed, {_failed} failed.");
        return _failed == 0 ? 0 : 1;
    }

    private static void Run(string name, Action test)
    {
        try
        {
            test();
            _passed++;
            Console.WriteLine($"[PASS] {name}");
        }
        catch (Exception ex)
        {
            _failed++;
            Console.WriteLine($"[FAIL] {name}: {ex.Message}");
        }
    }

    private static async Task RunAsync(string name, Func<Task> test)
    {
        try
        {
            await test();
            _passed++;
            Console.WriteLine($"[PASS] {name}");
        }
        catch (Exception ex)
        {
            _failed++;
            Console.WriteLine($"[FAIL] {name}: {ex.Message}");
        }
    }

    private static void Assert(bool cond, string message)
    {
        if (!cond) throw new Exception(message);
    }

    private static long Perft(ChessBoard board, int depth)
    {
        if (depth == 0) return 1;
        var moves = board.GenerateLegalMoves(false, false);
        if (depth == 1) return moves.Count;
        long nodes = 0;
        for (int i = 0; i < moves.Count; i++)
        {
            board.MakeMoveFast(moves[i]);
            nodes += Perft(board, depth - 1);
            board.UndoMoveFast();
        }
        return nodes;
    }

    private static void TestInitialPosition()
    {
        var board = new ChessBoard();
        Assert(board.ToFen() == ChessBoard.InitialFen, $"FEN mismatch: {board.ToFen()}");
        var moves = board.GenerateLegalMoves(false, true);
        Assert(moves.Count == 20, $"Expected 20 initial moves, got {moves.Count}");
    }

    private static void TestPerft()
    {
        var board = new ChessBoard();
        long d1 = Perft(board, 1);
        long d2 = Perft(board, 2);
        long d3 = Perft(board, 3);
        Assert(d1 == 20, $"Perft(1)={d1}, expected 20");
        Assert(d2 == 400, $"Perft(2)={d2}, expected 400");
        Assert(d3 == 8902, $"Perft(3)={d3}, expected 8902");
        Assert(board.ToFen() == ChessBoard.InitialFen, "Board corrupted after Perft undo");
    }

    private static void TestCastling()
    {
        var board = new ChessBoard("r3k2r/8/8/8/8/8/8/R3K2R w KQkq - 0 1");
        string before = board.ToFen();
        Assert(board.TryMakeMove("e1", "g1", PieceType.Queen, out ChessMove castleK), "Kingside castle failed");
        Assert(castleK.San == "O-O", $"Expected O-O, got {castleK.San}");
        Assert(board.GetPiece("f1").Type == PieceType.Rook, "Rook not on f1 after O-O");
        Assert(board.UndoMove(), "Undo castle failed");
        Assert(board.ToFen() == before, $"FEN mismatch after undo castle: {board.ToFen()}");

        // Through-check castle must be blocked (black rook on f8 attacks f1; black king on g8)
        var blocked = new ChessBoard("5rk1/8/8/8/8/8/8/R3K2R w KQ - 0 1");
        Assert(!blocked.TryMakeMove("e1", "g1", PieceType.Queen, out _), "Castling through check should be illegal");
        Assert(blocked.TryMakeMove("e1", "c1", PieceType.Queen, out ChessMove castleQ), "Queenside castle should be legal");
        Assert(castleQ.San == "O-O-O", $"Expected O-O-O, got {castleQ.San}");
    }

    private static void TestEnPassant()
    {
        var board = new ChessBoard();
        Assert(board.TryMakeMove("e2", "e4", PieceType.Queen, out _), "e2e4 failed");
        Assert(board.TryMakeMove("a7", "a6", PieceType.Queen, out _), "a7a6 failed");
        Assert(board.TryMakeMove("e4", "e5", PieceType.Queen, out _), "e4e5 failed");
        Assert(board.TryMakeMove("d7", "d5", PieceType.Queen, out _), "d7d5 failed");
        string fenBeforeEp = board.ToFen();
        Assert(board.TryMakeMove("e5", "d6", PieceType.Queen, out ChessMove ep), "En passant failed");
        Assert(ep.IsEnPassant, "Expected EnPassant flag");
        Assert(board.GetPiece("d5").IsEmpty, "Captured pawn still on d5");
        Assert(board.UndoMove(), "Undo en passant failed");
        Assert(board.ToFen() == fenBeforeEp, "FEN mismatch after undo en passant");
    }

    private static void TestPromotionAndSan()
    {
        var board = new ChessBoard("7k/4P3/8/8/8/8/8/4K3 w - - 0 1");
        Assert(board.TryMakeMove("e7", "e8", PieceType.Queen, out ChessMove promo), "Promotion failed");
        Assert(promo.IsPromotion && promo.San == "e8=Q+", $"Unexpected promo SAN: {promo.San}");
        Assert(board.GetPiece("e8").Type == PieceType.Queen, "Promoted piece not Queen");

        var (sanPt, icon) = SquareUtil.FormatPortugueseSan("Nf3", PieceType.Knight);
        Assert(sanPt == "Cf3" && icon == "♞", $"Portuguese SAN mismatch: {sanPt} / {icon}");

        var log = new List<MoveLogEntry>
        {
            new() { San = "e4" },
            new() { San = "e5" },
            new() { San = "Nf3" }
        };
        string pgn = ChessBoard.BuildPgn(log);
        Assert(pgn == "1. e4 e5 2. Nf3", $"Unexpected PGN: {pgn}");
    }

    private static void TestCheckmate()
    {
        var board = new ChessBoard();
        Assert(board.TryMakeMove("f2", "f3", PieceType.Queen, out _), "f3");
        Assert(board.TryMakeMove("e7", "e5", PieceType.Queen, out _), "e5");
        Assert(board.TryMakeMove("g2", "g4", PieceType.Queen, out _), "g4");
        Assert(board.TryMakeMove("d8", "h4", PieceType.Queen, out ChessMove mate), "Qh4#");
        Assert(mate.San == "Qh4#", $"Expected Qh4#, got {mate.San}");
        Assert(board.IsCheckmate() && board.IsGameOver(), "Expected checkmate");
    }

    private static void TestStalemate()
    {
        var board = new ChessBoard("7k/5Q2/6K1/8/8/8/8/8 b - - 0 1");
        Assert(board.IsStalemate() && board.IsDraw() && board.IsGameOver(), "Expected stalemate");
    }

    private static void TestThreefoldRepetition()
    {
        var board = new ChessBoard();
        string[] seq = { "g1", "f3", "g8", "f6", "f3", "g1", "f6", "g8", "g1", "f3", "g8", "f6", "f3", "g1", "f6", "g8" };
        for (int i = 0; i < seq.Length; i += 2)
        {
            Assert(board.TryMakeMove(seq[i], seq[i + 1], PieceType.Queen, out _), $"Move {seq[i]}{seq[i + 1]} failed");
        }
        Assert(board.IsThreefoldRepetition() && board.IsDraw(), "Expected threefold repetition");
    }

    private static void TestAiOpeningBook()
    {
        var ai = new ChessAI();
        var res = ai.FindBestMove(ChessBoard.InitialFen, AiDifficulty.Medium, 0, Array.Empty<ulong>(), null, null);
        Assert(res.BestMove.HasValue && res.Telemetry.Depth == "Livro", $"Expected opening book hit, got {res.Telemetry.Depth}");

        // Verify zero-allocation position hash stability across make/undo
        var b = new ChessBoard();
        ulong h0 = b.ComputePositionHash();
        Assert(b.TryMakeMove("e2", "e4", PieceType.Queen, out _), "e4");
        ulong h1 = b.ComputePositionHash();
        Assert(h0 != h1, "Position hash did not change after e4");
        Assert(b.UndoMove(), "undo e4");
        Assert(b.ComputePositionHash() == h0, "Position hash not restored after undo");
    }

    private static async Task TestAiMateInOneAsync()
    {
        // White to move: Qg7# is mate in 1
        const string mateIn1Fen = "6k1/5ppp/8/8/8/5Q2/6PP/6K1 w - - 0 1";
        var ai = new ChessAI();
        var res = await ai.FindBestMoveAsync(mateIn1Fen, AiDifficulty.Master, 20, Array.Empty<ulong>(), null, null);
        if (!res.BestMove.HasValue) throw new Exception("AI returned no move");
        var checkBoard = new ChessBoard(mateIn1Fen);
        checkBoard.MakeMove(res.BestMove.Value);
        Assert(checkBoard.IsCheckmate(), $"AI played {res.BestMove.Value.Uci} instead of mate-in-1");
    }
}

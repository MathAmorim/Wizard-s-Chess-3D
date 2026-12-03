using System;

namespace WizardsChess.Core;

public enum PieceColor : byte
{
    White = 0,
    Black = 1
}

public enum PieceType : byte
{
    None = 0,
    Pawn = 1,
    Knight = 2,
    Bishop = 3,
    Rook = 4,
    Queen = 5,
    King = 6
}

[Flags]
public enum MoveFlags : byte
{
    None = 0,
    DoublePawnPush = 1 << 0,
    Capture = 1 << 1,
    EnPassant = 1 << 2,
    CastleKing = 1 << 3,
    CastleQueen = 1 << 4,
    Promotion = 1 << 5
}

[Flags]
public enum CastlingRights : byte
{
    None = 0,
    WhiteKing = 1 << 0,
    WhiteQueen = 1 << 1,
    BlackKing = 1 << 2,
    BlackQueen = 1 << 3,
    All = WhiteKing | WhiteQueen | BlackKing | BlackQueen
}

public readonly struct Piece : IEquatable<Piece>
{
    public readonly PieceType Type;
    public readonly PieceColor Color;

    public bool IsEmpty => Type == PieceType.None;

    public static readonly Piece Empty = new(PieceType.None, PieceColor.White);

    public Piece(PieceType type, PieceColor color)
    {
        Type = type;
        Color = color;
    }

    public char ToFenChar()
    {
        char c = Type switch
        {
            PieceType.Pawn => 'p',
            PieceType.Knight => 'n',
            PieceType.Bishop => 'b',
            PieceType.Rook => 'r',
            PieceType.Queen => 'q',
            PieceType.King => 'k',
            _ => '.'
        };
        return Color == PieceColor.White ? char.ToUpperInvariant(c) : c;
    }

    public static Piece FromFenChar(char c)
    {
        PieceColor color = char.IsUpper(c) ? PieceColor.White : PieceColor.Black;
        PieceType type = char.ToLowerInvariant(c) switch
        {
            'p' => PieceType.Pawn,
            'n' => PieceType.Knight,
            'b' => PieceType.Bishop,
            'r' => PieceType.Rook,
            'q' => PieceType.Queen,
            'k' => PieceType.King,
            _ => PieceType.None
        };
        return type == PieceType.None ? Empty : new Piece(type, color);
    }

    public bool Equals(Piece other) => Type == other.Type && Color == other.Color;
    public override bool Equals(object? obj) => obj is Piece other && Equals(other);
    public override int GetHashCode() => HashCode.Combine((byte)Type, (byte)Color);
    public static bool operator ==(Piece left, Piece right) => left.Equals(right);
    public static bool operator !=(Piece left, Piece right) => !left.Equals(right);
}

public struct ChessMove
{
    public int From;
    public int To;
    public PieceType Piece;
    public PieceColor Color;
    public PieceType Captured;
    public PieceType Promotion;
    public MoveFlags Flags;
    public string San;

    public bool IsCapture => (Flags & (MoveFlags.Capture | MoveFlags.EnPassant)) != 0;
    public bool IsEnPassant => (Flags & MoveFlags.EnPassant) != 0;
    public bool IsCastle => (Flags & (MoveFlags.CastleKing | MoveFlags.CastleQueen)) != 0;
    public bool IsCastleKing => (Flags & MoveFlags.CastleKing) != 0;
    public bool IsCastleQueen => (Flags & MoveFlags.CastleQueen) != 0;
    public bool IsPromotion => (Flags & MoveFlags.Promotion) != 0;

    public string FromSquare => SquareUtil.IndexToAlgebraic(From);
    public string ToSquare => SquareUtil.IndexToAlgebraic(To);
    public string Uci => FromSquare + ToSquare + (IsPromotion ? SquareUtil.PieceTypeToLowerChar(Promotion) : "");
}

public sealed class MoveLogEntry
{
    public int Ply { get; init; }
    public int TurnNumber { get; init; }
    public PieceColor Color { get; init; }
    public PieceType Piece { get; init; }
    public string From { get; init; } = "";
    public string To { get; init; } = "";
    public string San { get; init; } = "";
    public string SanPt { get; init; } = "";
    public string Icon { get; init; } = "";
    public PieceType Captured { get; init; }
    public bool IsCapture { get; init; }
    public bool IsCastle { get; init; }
    public bool IsCheck { get; init; }
    public bool IsCheckmate { get; init; }
}

public static class SquareUtil
{
    public static PieceColor Opposite(this PieceColor color)
        => color == PieceColor.White ? PieceColor.Black : PieceColor.White;

    public static int ToIndex(int row, int col) => row * 8 + col;
    public static int Row(int sq) => sq >> 3;
    public static int Col(int sq) => sq & 7;
    public static bool IsValid(int row, int col) => (uint)row < 8 && (uint)col < 8;

    public static string IndexToAlgebraic(int sq)
    {
        if ((uint)sq >= 64) return "-";
        char file = (char)('a' + (sq & 7));
        char rank = (char)('8' - (sq >> 3));
        return $"{file}{rank}";
    }

    public static int AlgebraicToIndex(string sq)
    {
        if (string.IsNullOrEmpty(sq) || sq.Length != 2) return -1;
        int col = sq[0] - 'a';
        int row = '8' - sq[1];
        return IsValid(row, col) ? row * 8 + col : -1;
    }

    public static char PieceTypeToSanUpper(PieceType type) => type switch
    {
        PieceType.Knight => 'N',
        PieceType.Bishop => 'B',
        PieceType.Rook => 'R',
        PieceType.Queen => 'Q',
        PieceType.King => 'K',
        _ => '\0'
    };

    public static string PieceTypeToLowerChar(PieceType type) => type switch
    {
        PieceType.Pawn => "p",
        PieceType.Knight => "n",
        PieceType.Bishop => "b",
        PieceType.Rook => "r",
        PieceType.Queen => "q",
        PieceType.King => "k",
        _ => ""
    };

    public static string PieceTypeToUnicode(PieceType type) => type switch
    {
        PieceType.Knight => "♞",
        PieceType.Bishop => "♝",
        PieceType.Rook => "♜",
        PieceType.Queen => "♛",
        PieceType.King => "♚",
        _ => ""
    };

    public static (string SanPt, string Icon) FormatPortugueseSan(string san, PieceType piece)
    {
        string sanPt = san;
        if (san.Length > 0)
        {
            sanPt = san[0] switch
            {
                'N' => "C" + san[1..],
                'B' => "B" + san[1..],
                'R' => "T" + san[1..],
                'Q' => "D" + san[1..],
                'K' => "R" + san[1..],
                _ => san
            };
        }
        return (sanPt, PieceTypeToUnicode(piece));
    }
}

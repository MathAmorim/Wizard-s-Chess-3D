using System;
using System.Collections.Generic;
using Godot;
using WizardsChess.Core;

namespace WizardsChess.Visuals;

public partial class ChessBoard3D : Node3D
{
    public const uint TileCollisionLayer = 1u;
    public const uint PieceCollisionLayer = 2u;

    private readonly Dictionary<string, MeshInstance3D> _tiles = new();
    private readonly List<Node3D> _moveHighlights = new();
    private readonly List<Node3D> _logHoverHighlights = new();
    private MeshInstance3D? _dragHoverRing;
    private string? _dragHoverSquare;

    private ArrayMesh _ringSelectMesh = null!;
    private ArrayMesh _ringCaptureMesh = null!;
    private ArrayMesh _ringDragMesh = null!;
    private ArrayMesh _ringLogMesh = null!;
    private ArrayMesh _discQuietMesh = null!;

    public void Build(ChessMaterialLibrary materials)
    {
        _ringSelectMesh = ProceduralMeshBuilder.CreateRingMesh(0.36f, 0.45f, 32);
        _ringCaptureMesh = ProceduralMeshBuilder.CreateRingMesh(0.35f, 0.46f, 24);
        _ringDragMesh = ProceduralMeshBuilder.CreateRingMesh(0.38f, 0.47f, 32);
        _ringLogMesh = ProceduralMeshBuilder.CreateRingMesh(0.32f, 0.45f, 28);
        _discQuietMesh = ProceduralMeshBuilder.CreateDiscMesh(0.17f, 24);

        // 1. Carved Stone Outer Border Sanctuary Frame
        AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(9.4f, 0.42f, 9.4f) },
            MaterialOverride = materials.CathedralDarkStoneMat,
            Position = new Vector3(0f, -0.26f, 0f)
        });

        // 2. Golden Brass Grout & Inlay Bed
        AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(8.18f, 0.38f, 8.18f) },
            MaterialOverride = materials.BrassGroutMat,
            Position = new Vector3(0f, -0.215f, 0f)
        });

        // 3. 64 Individual Raised 3D Tiles
        var tileMesh = new BoxMesh { Size = new Vector3(0.94f, 0.14f, 0.94f) };
        var tileShape = new BoxShape3D { Size = new Vector3(0.96f, 0.14f, 0.96f) };
        string[] files = { "a", "b", "c", "d", "e", "f", "g", "h" };

        for (int r = 0; r < 8; r++)
        {
            for (int f = 0; f < 8; f++)
            {
                bool isLight = (r + f) % 2 == 0;
                string squareName = $"{files[f]}{8 - r}";
                Vector3 pos = SquareToWorld(squareName);

                var meshInst = new MeshInstance3D
                {
                    Name = $"Tile_{squareName}",
                    Mesh = tileMesh,
                    MaterialOverride = isLight ? materials.LightTileMat : materials.DarkTileMat,
                    Position = new Vector3(pos.X, -0.07f, pos.Z)
                };

                var body = new StaticBody3D
                {
                    CollisionLayer = TileCollisionLayer,
                    CollisionMask = 0
                };
                body.SetMeta("square", squareName);
                body.AddChild(new CollisionShape3D { Shape = tileShape });
                meshInst.AddChild(body);

                AddChild(meshInst);
                _tiles[squareName] = meshInst;
            }
        }

        // 4. Algebraic Coordinate Markings (A-H & 1-8) along all 4 rims
        Color labelColor = Color.FromHtml("#eab308");
        for (int idx = 0; idx < 8; idx++)
        {
            float x = idx - 3.5f;
            string fileText = files[idx].ToUpperInvariant();
            AddBoardLabel(fileText, new Vector3(x, -0.042f, 4.38f), new Vector3(-Mathf.Pi * 0.5f, 0f, 0f), labelColor);
            AddBoardLabel(fileText, new Vector3(x, -0.042f, -4.38f), new Vector3(-Mathf.Pi * 0.5f, Mathf.Pi, 0f), labelColor);
        }

        for (int r = 0; r < 8; r++)
        {
            float z = r - 3.5f;
            string rankText = (8 - r).ToString();
            AddBoardLabel(rankText, new Vector3(-4.38f, -0.042f, z), new Vector3(-Mathf.Pi * 0.5f, 0f, 0f), labelColor);
            AddBoardLabel(rankText, new Vector3(4.38f, -0.042f, z), new Vector3(-Mathf.Pi * 0.5f, Mathf.Pi, 0f), labelColor);
        }
    }

    private void AddBoardLabel(string text, Vector3 pos, Vector3 rot, Color color)
    {
        var label = new Label3D
        {
            Text = text,
            Position = pos,
            Rotation = rot,
            FontSize = 64,
            PixelSize = 0.0045f,
            Modulate = color,
            OutlineModulate = new Color(0f, 0f, 0f, 0.85f),
            OutlineSize = 8,
            Shaded = false
        };
        AddChild(label);
    }

    public static Vector3 SquareToWorld(string square)
    {
        int file = square[0] - 'a';
        int rank = 8 - (square[1] - '0');
        return new Vector3(file - 3.5f, 0f, rank - 3.5f);
    }

    public static string? WorldToSquare(float x, float z)
    {
        int fileIdx = (int)MathF.Round(x + 3.5f);
        int rankIdx = (int)MathF.Round(z + 3.5f);
        if ((uint)fileIdx >= 8 || (uint)rankIdx >= 8) return null;
        char file = (char)('a' + fileIdx);
        int rank = 8 - rankIdx;
        return $"{file}{rank}";
    }

    public void ClearMoveHighlights()
    {
        for (int i = 0; i < _moveHighlights.Count; i++) _moveHighlights[i].QueueFree();
        _moveHighlights.Clear();
    }

    public void ShowMoveHighlights(string selectedSquare, IReadOnlyList<ChessMove> legalMoves)
    {
        ClearMoveHighlights();

        Vector3 selPos = SquareToWorld(selectedSquare);
        var selMesh = CreateFlatMarker(_ringSelectMesh, Color.FromHtml("#facc15"), 0.95f, new Vector3(selPos.X, 0.02f, selPos.Z));
        AddChild(selMesh);
        _moveHighlights.Add(selMesh);

        for (int i = 0; i < legalMoves.Count; i++)
        {
            ChessMove m = legalMoves[i];
            Vector3 targetPos = SquareToWorld(m.ToSquare);
            MeshInstance3D marker = m.IsCapture
                ? CreateFlatMarker(_ringCaptureMesh, Color.FromHtml("#f43f5e"), 0.95f, new Vector3(targetPos.X, 0.02f, targetPos.Z))
                : CreateFlatMarker(_discQuietMesh, Color.FromHtml("#38bdf8"), 0.85f, new Vector3(targetPos.X, 0.02f, targetPos.Z));
            AddChild(marker);
            _moveHighlights.Add(marker);
        }
    }

    public void ClearDragHoverRing()
    {
        if (_dragHoverRing != null)
        {
            _dragHoverRing.QueueFree();
            _dragHoverRing = null;
        }
        _dragHoverSquare = null;
    }

    public void UpdateDragHoverRing(string? square, string? originSquare, IReadOnlyList<ChessMove> validMoves)
    {
        if (_dragHoverSquare == square) return;
        ClearDragHoverRing();
        _dragHoverSquare = square;
        if (string.IsNullOrEmpty(square)) return;

        bool isValidDest = false;
        for (int i = 0; i < validMoves.Count; i++)
        {
            if (validMoves[i].ToSquare == square) { isValidDest = true; break; }
        }
        bool isOrigin = square == originSquare;

        Color color = isValidDest
            ? Color.FromHtml("#34d399")
            : (isOrigin ? Color.FromHtml("#facc15") : Color.FromHtml("#94a3b8"));
        float alpha = isValidDest ? 0.95f : 0.45f;

        Vector3 pos = SquareToWorld(square);
        _dragHoverRing = CreateFlatMarker(_ringDragMesh, color, alpha, new Vector3(pos.X, 0.028f, pos.Z));
        AddChild(_dragHoverRing);
    }

    public void ClearLogHoverHighlights()
    {
        for (int i = 0; i < _logHoverHighlights.Count; i++) _logHoverHighlights[i].QueueFree();
        _logHoverHighlights.Clear();
    }

    public void ShowLogHoverHighlights(string fromSq, string toSq)
    {
        ClearLogHoverHighlights();
        Vector3 fromPos = SquareToWorld(fromSq);
        Vector3 toPos = SquareToWorld(toSq);

        var fromMarker = CreateFlatMarker(_ringLogMesh, Color.FromHtml("#fbbf24"), 0.92f, new Vector3(fromPos.X, 0.025f, fromPos.Z));
        var toMarker = CreateFlatMarker(_ringLogMesh, Color.FromHtml("#34d399"), 0.92f, new Vector3(toPos.X, 0.025f, toPos.Z));
        AddChild(fromMarker);
        AddChild(toMarker);
        _logHoverHighlights.Add(fromMarker);
        _logHoverHighlights.Add(toMarker);
    }

    private static MeshInstance3D CreateFlatMarker(Mesh mesh, Color color, float alpha, Vector3 pos)
    {
        var mat = new StandardMaterial3D
        {
            AlbedoColor = new Color(color.R, color.G, color.B, alpha),
            EmissionEnabled = true,
            Emission = color,
            EmissionEnergyMultiplier = 1.2f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled
        };
        return new MeshInstance3D
        {
            Mesh = mesh,
            MaterialOverride = mat,
            Position = pos,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
    }
}

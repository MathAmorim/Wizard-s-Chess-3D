using System;
using System.Collections.Generic;
using Godot;
using WizardsChess.Core;

namespace WizardsChess.Visuals;

public sealed class PieceFactory
{
    private readonly ChessMaterialLibrary _materials;
    private readonly Dictionary<PieceType, ArrayMesh> _latheCache = new();
    private readonly ArrayMesh _knightHeadMesh;
    private readonly ArrayMesh _octaPawnHead;
    private readonly ArrayMesh _octaRookCrystal;
    private readonly ArrayMesh _octaQueenGem;
    private readonly Random _rng = new();

    public PieceFactory(ChessMaterialLibrary materials)
    {
        _materials = materials;
        _knightHeadMesh = ProceduralMeshBuilder.CreateExtrudedKnightMesh(0.22f);
        _octaPawnHead = ProceduralMeshBuilder.CreateOctahedronMesh(0.18f);
        _octaRookCrystal = ProceduralMeshBuilder.CreateOctahedronMesh(0.13f);
        _octaQueenGem = ProceduralMeshBuilder.CreateOctahedronMesh(0.11f);
        BuildLatheCache();
    }

    private void BuildLatheCache()
    {
        Vector2[] basePts =
        {
            new(0.00f, 0.00f),
            new(0.38f, 0.00f),
            new(0.38f, 0.08f),
            new(0.31f, 0.14f),
            new(0.33f, 0.20f),
            new(0.24f, 0.28f)
        };

        _latheCache[PieceType.Pawn] = ProceduralMeshBuilder.CreateLatheMesh(Concat(basePts,
            new Vector2(0.16f, 0.55f), new Vector2(0.22f, 0.62f),
            new Vector2(0.13f, 0.68f), new Vector2(0.00f, 0.72f)));

        _latheCache[PieceType.Rook] = ProceduralMeshBuilder.CreateLatheMesh(Concat(basePts,
            new Vector2(0.25f, 0.85f), new Vector2(0.31f, 0.95f),
            new Vector2(0.31f, 1.12f), new Vector2(0.18f, 1.12f), new Vector2(0.00f, 0.98f)));

        _latheCache[PieceType.Knight] = ProceduralMeshBuilder.CreateLatheMesh(Concat(basePts,
            new Vector2(0.22f, 0.42f), new Vector2(0.00f, 0.45f)));

        _latheCache[PieceType.Bishop] = ProceduralMeshBuilder.CreateLatheMesh(Concat(basePts,
            new Vector2(0.17f, 0.72f), new Vector2(0.24f, 0.78f),
            new Vector2(0.25f, 1.02f), new Vector2(0.15f, 1.26f), new Vector2(0.00f, 1.38f)));

        _latheCache[PieceType.Queen] = ProceduralMeshBuilder.CreateLatheMesh(Concat(basePts,
            new Vector2(0.15f, 0.85f), new Vector2(0.25f, 0.95f),
            new Vector2(0.18f, 1.25f), new Vector2(0.28f, 1.48f),
            new Vector2(0.14f, 1.52f), new Vector2(0.00f, 1.42f)));

        _latheCache[PieceType.King] = ProceduralMeshBuilder.CreateLatheMesh(Concat(basePts,
            new Vector2(0.18f, 0.92f), new Vector2(0.27f, 1.02f),
            new Vector2(0.22f, 1.38f), new Vector2(0.30f, 1.58f), new Vector2(0.00f, 1.62f)));
    }

    private static Vector2[] Concat(Vector2[] first, params Vector2[] extra)
    {
        var result = new Vector2[first.Length + extra.Length];
        Array.Copy(first, result, first.Length);
        Array.Copy(extra, 0, result, first.Length, extra.Length);
        return result;
    }

    public Piece3D CreatePiece(PieceType type, PieceColor color, string square)
    {
        var mainMat = color == PieceColor.White ? _materials.WhitePieceMat : _materials.BlackPieceMat;
        var accentMat = color == PieceColor.White ? _materials.WhiteAccentMat : _materials.BlackAccentMat;

        float topHeight = type switch
        {
            PieceType.Pawn => 0.92f,
            PieceType.Rook => 1.20f,
            PieceType.Knight => 1.35f,
            PieceType.Bishop => 1.48f,
            PieceType.Queen => 1.65f,
            PieceType.King => 1.95f,
            _ => 1.0f
        };

        var piece = new Piece3D
        {
            Name = $"Piece_{color}_{type}_{square}",
            PieceType = type,
            PieceColor = color,
            Square = square,
            TopHeight = topHeight,
            IdlePhase = (float)(_rng.NextDouble() * Mathf.Tau)
        };

        // Main turned lathe body
        piece.AddChild(new MeshInstance3D
        {
            Mesh = _latheCache[type],
            MaterialOverride = mainMat
        });

        var floatingAccessory = new Node3D { Name = "FloatingAccessory" };
        piece.AddChild(floatingAccessory);
        piece.FloatingAccessory = floatingAccessory;

        switch (type)
        {
            case PieceType.Pawn:
                piece.AddChild(new MeshInstance3D
                {
                    Mesh = _octaPawnHead,
                    MaterialOverride = mainMat,
                    Position = new Vector3(0f, 0.86f, 0f)
                });
                floatingAccessory.AddChild(new MeshInstance3D
                {
                    Mesh = new TorusMesh { InnerRadius = 0.195f, OuterRadius = 0.245f, Rings = 24, RingSegments = 8 },
                    MaterialOverride = accentMat,
                    Position = new Vector3(0f, 0.62f, 0f)
                });
                break;

            case PieceType.Rook:
                var merlonMesh = new BoxMesh { Size = new Vector3(0.14f, 0.18f, 0.14f) };
                for (int i = 0; i < 4; i++)
                {
                    float a = i * Mathf.Pi * 0.5f;
                    piece.AddChild(new MeshInstance3D
                    {
                        Mesh = merlonMesh,
                        MaterialOverride = mainMat,
                        Position = new Vector3(Mathf.Cos(a) * 0.22f, 1.18f, Mathf.Sin(a) * 0.22f)
                    });
                }
                floatingAccessory.AddChild(new MeshInstance3D
                {
                    Mesh = _octaRookCrystal,
                    MaterialOverride = accentMat,
                    Position = new Vector3(0f, 1.24f, 0f)
                });
                break;

            case PieceType.Knight:
                piece.AddChild(new MeshInstance3D
                {
                    Mesh = _knightHeadMesh,
                    MaterialOverride = mainMat,
                    Position = new Vector3(0f, 0.85f, 0f),
                    Rotation = new Vector3(0f, color == PieceColor.White ? Mathf.Pi * 0.5f : -Mathf.Pi * 0.5f, 0f)
                });
                floatingAccessory.AddChild(new MeshInstance3D
                {
                    Mesh = new TorusMesh { InnerRadius = 0.21f, OuterRadius = 0.27f, Rings = 24, RingSegments = 8 },
                    MaterialOverride = accentMat,
                    Position = new Vector3(0f, 0.44f, 0f)
                });
                break;

            case PieceType.Bishop:
                floatingAccessory.AddChild(new MeshInstance3D
                {
                    Mesh = new SphereMesh { Radius = 0.07f, Height = 0.14f, RadialSegments = 12, Rings = 8 },
                    MaterialOverride = accentMat,
                    Position = new Vector3(0f, 1.44f, 0f)
                });
                floatingAccessory.AddChild(new MeshInstance3D
                {
                    Mesh = new TorusMesh { InnerRadius = 0.225f, OuterRadius = 0.275f, Rings = 24, RingSegments = 8 },
                    MaterialOverride = accentMat,
                    Position = new Vector3(0f, 0.82f, 0f),
                    Rotation = new Vector3(0.22f, 0f, 0f)
                });
                break;

            case PieceType.Queen:
                var spikeMesh = new CylinderMesh { TopRadius = 0.001f, BottomRadius = 0.045f, Height = 0.18f, RadialSegments = 8 };
                for (int i = 0; i < 6; i++)
                {
                    float a = (float)i / 6f * Mathf.Tau;
                    floatingAccessory.AddChild(new MeshInstance3D
                    {
                        Mesh = spikeMesh,
                        MaterialOverride = accentMat,
                        Position = new Vector3(Mathf.Cos(a) * 0.23f, 1.58f, Mathf.Sin(a) * 0.23f)
                    });
                }
                floatingAccessory.AddChild(new MeshInstance3D
                {
                    Mesh = _octaQueenGem,
                    MaterialOverride = accentMat,
                    Position = new Vector3(0f, 1.66f, 0f)
                });
                break;

            case PieceType.King:
                floatingAccessory.AddChild(new MeshInstance3D
                {
                    Mesh = new BoxMesh { Size = new Vector3(0.08f, 0.34f, 0.08f) },
                    MaterialOverride = accentMat,
                    Position = new Vector3(0f, 1.78f, 0f)
                });
                floatingAccessory.AddChild(new MeshInstance3D
                {
                    Mesh = new BoxMesh { Size = new Vector3(0.24f, 0.08f, 0.08f) },
                    MaterialOverride = accentMat,
                    Position = new Vector3(0f, 1.82f, 0f)
                });
                floatingAccessory.AddChild(new MeshInstance3D
                {
                    Mesh = new TorusMesh { InnerRadius = 0.26f, OuterRadius = 0.32f, Rings = 24, RingSegments = 8 },
                    MaterialOverride = accentMat,
                    Position = new Vector3(0f, 1.04f, 0f)
                });
                break;
        }

        // Raycast picking cylinder collider
        var body = new StaticBody3D
        {
            CollisionLayer = ChessBoard3D.PieceCollisionLayer,
            CollisionMask = 0
        };
        body.AddChild(new CollisionShape3D
        {
            Shape = new CylinderShape3D { Radius = 0.38f, Height = topHeight },
            Position = new Vector3(0f, topHeight * 0.5f, 0f)
        });
        piece.AddChild(body);

        return piece;
    }
}

using System;
using System.Collections.Generic;
using Godot;
using WizardsChess.Core;

namespace WizardsChess.Visuals;

public partial class ShatterSystem : Node3D
{
    private readonly List<ParticleItem> _particles = new();
    private readonly Random _rng = new();
    private ArrayMesh _shockRingMesh = null!;
    private ArrayMesh _shardTetraMesh = null!;
    private ArrayMesh _shardOctaMesh = null!;

    private sealed class ParticleItem
    {
        public MeshInstance3D Node { get; init; } = null!;
        public StandardMaterial3D? ShockMat { get; init; }
        public Vector3 Velocity;
        public Vector3 RotVelocity;
        public float Age;
        public float MaxAge;
        public float BaseScale;
        public bool IsShockwave;
    }

    public override void _Ready()
    {
        _shockRingMesh = ProceduralMeshBuilder.CreateRingMesh(0.10f, 0.25f, 32);
        _shardTetraMesh = ProceduralMeshBuilder.CreateTetrahedronMesh(1.0f);
        _shardOctaMesh = ProceduralMeshBuilder.CreateOctahedronMesh(1.0f);
    }

    public void SpawnExplosion(Vector3 worldPos, PieceColor color, float pieceHeight, ChessMaterialLibrary materials)
    {
        var mainMat = color == PieceColor.White ? materials.WhitePieceMat : materials.BlackPieceMat;
        var accentMat = color == PieceColor.White ? materials.WhiteAccentMat : materials.BlackAccentMat;
        const int shardCount = 38;

        for (int i = 0; i < shardCount; i++)
        {
            float radius = 0.06f + (float)_rng.NextDouble() * 0.13f;
            var shard = new MeshInstance3D
            {
                Mesh = i % 5 == 0 ? _shardOctaMesh : _shardTetraMesh,
                MaterialOverride = i % 6 == 0 ? accentMat : mainMat,
                Position = new Vector3(
                    worldPos.X + (float)(_rng.NextDouble() - 0.5) * 0.4f,
                    0.15f + (float)_rng.NextDouble() * pieceHeight,
                    worldPos.Z + (float)(_rng.NextDouble() - 0.5) * 0.4f
                ),
                Scale = Vector3.One * radius
            };
            AddChild(shard);

            float angle = (float)(_rng.NextDouble() * Mathf.Tau);
            float speed = 2.2f + (float)_rng.NextDouble() * 5.2f;

            _particles.Add(new ParticleItem
            {
                Node = shard,
                Velocity = new Vector3(
                    Mathf.Cos(angle) * speed,
                    2.5f + (float)_rng.NextDouble() * 4.8f,
                    Mathf.Sin(angle) * speed
                ),
                RotVelocity = new Vector3(
                    (float)(_rng.NextDouble() - 0.5) * 14f,
                    (float)(_rng.NextDouble() - 0.5) * 14f,
                    (float)(_rng.NextDouble() - 0.5) * 14f
                ),
                Age = 0f,
                MaxAge = 2.4f + (float)_rng.NextDouble() * 1.0f,
                BaseScale = radius,
                IsShockwave = false
            });
        }

        // Luminous shockwave ring on the board
        Color shockColor = color == PieceColor.White ? Color.FromHtml("#fef08a") : Color.FromHtml("#c084fc");
        var shockMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(shockColor.R, shockColor.G, shockColor.B, 0.9f),
            EmissionEnabled = true,
            Emission = shockColor,
            EmissionEnergyMultiplier = 1.8f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled
        };

        var shockRing = new MeshInstance3D
        {
            Mesh = _shockRingMesh,
            MaterialOverride = shockMat,
            Position = new Vector3(worldPos.X, 0.03f, worldPos.Z),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(shockRing);

        _particles.Add(new ParticleItem
        {
            Node = shockRing,
            ShockMat = shockMat,
            Age = 0f,
            MaxAge = 0.55f,
            BaseScale = 1.0f,
            IsShockwave = true
        });
    }

    public void ClearAll()
    {
        for (int i = 0; i < _particles.Count; i++) _particles[i].Node.QueueFree();
        _particles.Clear();
    }

    public override void _Process(double delta)
    {
        float dt = MathF.Min((float)delta, 0.1f);
        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            ParticleItem p = _particles[i];
            p.Age += dt;

            if (p.Age >= p.MaxAge)
            {
                p.Node.QueueFree();
                _particles.RemoveAt(i);
                continue;
            }

            float lifeRatio = 1f - p.Age / p.MaxAge;

            if (p.IsShockwave)
            {
                float s = 1f + p.Age * 16f;
                p.Node.Scale = new Vector3(s, 1f, s);
                if (p.ShockMat != null)
                {
                    Color c = p.ShockMat.AlbedoColor;
                    c.A = lifeRatio * 0.85f;
                    p.ShockMat.AlbedoColor = c;
                }
            }
            else
            {
                p.Velocity.Y -= 13.5f * dt;
                Vector3 pos = p.Node.Position + p.Velocity * dt;
                if (pos.Y < 0.06f)
                {
                    pos.Y = 0.06f;
                    p.Velocity.Y *= -0.42f;
                    p.Velocity.X *= 0.72f;
                    p.Velocity.Z *= 0.72f;
                }
                p.Node.Position = pos;
                p.Node.Rotation += p.RotVelocity * dt;
                p.Node.Scale = Vector3.One * MathF.Max(0.005f, p.BaseScale * lifeRatio);
            }
        }
    }
}

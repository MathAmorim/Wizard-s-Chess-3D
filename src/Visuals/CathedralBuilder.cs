using System;
using System.Collections.Generic;
using Godot;

namespace WizardsChess.Visuals;

public partial class CathedralBuilder : Node3D
{
    private const string ColumnAssetPath = "res://assets/models/cathedral/gothic_column.glb";
    private const string ArchAssetPath = "res://assets/models/cathedral/gothic_arch.glb";
    private const string RoseWindowAssetPath = "res://assets/models/cathedral/gothic_rose_window.glb";
    private const string DaisAssetPath = "res://assets/models/cathedral/gothic_dais.glb";
    private const string CandleAssetPath = "res://assets/models/cathedral/enchanted_candle.glb";

    private readonly List<FloatingCandle> _candles = new();
    private float _elapsed;

    private sealed class FloatingCandle
    {
        public Node3D Node { get; init; } = null!;
        public float BaseY { get; init; }
        public float Speed { get; init; }
        public float Phase { get; init; }
    }

    public void Build(ChessMaterialLibrary materials)
    {
        BuildEnvironmentAndLights();

        // Sanctuary slate floor beneath the raised chessboard dais
        var floor = new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 28f, BottomRadius = 28f, Height = 0.5f, RadialSegments = 48 },
            MaterialOverride = materials.CathedralDarkStoneMat,
            Position = new Vector3(0f, -0.85f, 0f)
        };
        AddChild(floor);

        // Raised stepped stone dais under the chessboard (Tripo .glb with procedural fallback)
        Node3D? tripoDais = ModelLoader.LoadFitWidth(DaisAssetPath, 11.8f, PivotAnchor.TopCenter);
        if (tripoDais != null)
        {
            tripoDais.Name = "GothicDais";
            tripoDais.Position = new Vector3(0f, -0.47f, 0f);
            AddChild(tripoDais);
        }
        else
        {
            AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(11.4f, 0.45f, 11.4f) },
                MaterialOverride = materials.CathedralStoneMat,
                Position = new Vector3(0f, -0.58f, 0f)
            });
        }

        // Clustered Gothic Columns + Transverse Pointed Vault Arches
        float[] colZPositions = { -14f, -7f, 0f, 7f, 14f };
        const float colXOffset = 10.5f;

        foreach (float zPos in colZPositions)
        {
            foreach (int side in new[] { -1, 1 })
            {
                Node3D col = ModelLoader.LoadFitHeight(ColumnAssetPath, 11.2f, PivotAnchor.BottomCenter)
                    ?? CreateClusteredColumn(materials.CathedralStoneMat);
                col.Position = new Vector3(side * colXOffset, -0.6f, zPos);
                AddChild(col);
            }

            // Omit central z=0 arch so Top-Down view directly above the board is 100% unobstructed
            if (MathF.Abs(zPos) > 0.5f)
            {
                Node3D? tripoArch = ModelLoader.LoadFitWidth(ArchAssetPath, colXOffset * 2f + 0.6f, PivotAnchor.BottomCenter);
                if (tripoArch != null)
                {
                    // Tripo arch spans along Z in its native space -> rotate 90° around Y to span across X
                    tripoArch.Rotation = new Vector3(0f, Mathf.Pi * 0.5f, 0f);
                    tripoArch.Position = new Vector3(0f, 9.8f, zPos);
                    AddChild(tripoArch);
                }
                else
                {
                    Node3D fallbackArch = CreatePointedArch(colXOffset * 2f, 7.2f, 0.42f, materials.CathedralStoneMat);
                    fallbackArch.Position = new Vector3(0f, 10.1f, zPos);
                    AddChild(fallbackArch);
                }
            }
        }

        // Continuous Gothic Cathedral Side Walls + North Sanctuary Wall (so windows are embedded, never floating)
        BuildCathedralWallsAndWindows(materials);

        // Grand North Rose Window behind Black's side (Tripo .glb with procedural fallback)
        Node3D? tripoRose = ModelLoader.LoadFitHeight(RoseWindowAssetPath, 8.8f, PivotAnchor.Center);
        if (tripoRose != null)
        {
            tripoRose.Name = "NorthRoseWindow";
            // Tripo rose window faces X in native space -> rotate 90° around Y to face +Z (toward chessboard)
            tripoRose.Rotation = new Vector3(0f, Mathf.Pi * 0.5f, 0f);
            tripoRose.Position = new Vector3(0f, 8.8f, -19.5f);
            AddChild(tripoRose);

            var roseGlow = new OmniLight3D
            {
                LightColor = Color.FromHtml("#818cf8"),
                LightEnergy = 1.8f,
                OmniRange = 16f,
                Position = new Vector3(0f, 8.8f, -17.5f)
            };
            AddChild(roseGlow);
        }
        else
        {
            BuildProceduralRoseWindow(materials);
        }

        // 18 Floating Enchanted Cathedral Candles (Tripo .glb with procedural fallback)
        var candleBodyMat = new StandardMaterial3D
        {
            AlbedoColor = Color.FromHtml("#fef3c7"),
            Roughness = 0.65f
        };
        var flameMat = new StandardMaterial3D
        {
            AlbedoColor = Color.FromHtml("#fde047"),
            EmissionEnabled = true,
            Emission = Color.FromHtml("#fde047"),
            EmissionEnergyMultiplier = 2.2f,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
        };

        var waxMesh = new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.09f, Height = 0.65f, RadialSegments = 10 };
        var flameMesh = new CylinderMesh { TopRadius = 0.001f, BottomRadius = 0.06f, Height = 0.18f, RadialSegments = 8 };
        var rng = new Random(777);

        for (int i = 0; i < 18; i++)
        {
            float angle = (float)i / 18f * Mathf.Tau;
            float radius = 7.2f + (i % 3) * 2.2f;
            float baseY = 4.6f + (i % 4) * 1.15f;

            Node3D? candleGroup = ModelLoader.LoadFitHeight(CandleAssetPath, 1.05f, PivotAnchor.Center);
            if (candleGroup == null)
            {
                candleGroup = new Node3D();
                candleGroup.AddChild(new MeshInstance3D { Mesh = waxMesh, MaterialOverride = candleBodyMat });
                candleGroup.AddChild(new MeshInstance3D { Mesh = flameMesh, MaterialOverride = flameMat, Position = new Vector3(0f, 0.44f, 0f) });
            }

            candleGroup.Position = new Vector3(Mathf.Cos(angle) * radius, baseY, Mathf.Sin(angle) * radius);
            candleGroup.Rotation = new Vector3(0f, -angle, 0f);
            AddChild(candleGroup);

            _candles.Add(new FloatingCandle
            {
                Node = candleGroup,
                BaseY = baseY,
                Speed = 1.1f + (float)rng.NextDouble() * 0.8f,
                Phase = (float)(rng.NextDouble() * Mathf.Tau)
            });
        }
    }

    private void BuildCathedralWallsAndWindows(ChessMaterialLibrary materials)
    {
        var sideWallMesh = new BoxMesh { Size = new Vector3(0.6f, 15.0f, 40.0f) };
        var corniceMesh = new BoxMesh { Size = new Vector3(1.1f, 0.55f, 40.0f) };
        var plinthWallMesh = new BoxMesh { Size = new Vector3(1.0f, 1.4f, 40.0f) };

        foreach (int side in new[] { -1, 1 })
        {
            // Main Gothic side wall
            AddChild(new MeshInstance3D
            {
                Mesh = sideWallMesh,
                MaterialOverride = materials.CathedralDarkStoneMat,
                Position = new Vector3(side * 13.1f, 6.7f, 0f)
            });
            // Lower stone wainscot plinth
            AddChild(new MeshInstance3D
            {
                Mesh = plinthWallMesh,
                MaterialOverride = materials.CathedralStoneMat,
                Position = new Vector3(side * 12.8f, 0.1f, 0f)
            });
            // Upper stone cornice
            AddChild(new MeshInstance3D
            {
                Mesh = corniceMesh,
                MaterialOverride = materials.CathedralStoneMat,
                Position = new Vector3(side * 12.75f, 13.8f, 0f)
            });
        }

        // North Sanctuary back wall behind the Rose Window
        AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(26.8f, 16.5f, 0.7f) },
            MaterialOverride = materials.CathedralDarkStoneMat,
            Position = new Vector3(0f, 7.4f, -20.3f)
        });

        // Embedded Gothic Stained-Glass Lancet Windows with carved stone frames & mullions
        var lancetMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.231f, 0.510f, 0.965f, 0.34f),
            EmissionEnabled = true,
            Emission = Color.FromHtml("#3b82f6"),
            EmissionEnergyMultiplier = 1.35f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
        };
        var glassMesh = new QuadMesh { Size = new Vector2(2.1f, 7.2f) };
        var jambMesh = new BoxMesh { Size = new Vector3(0.45f, 7.7f, 0.32f) };
        var sillMesh = new BoxMesh { Size = new Vector3(0.65f, 0.34f, 2.85f) };
        var mullionV = new BoxMesh { Size = new Vector3(0.22f, 7.2f, 0.12f) };
        var mullionH = new BoxMesh { Size = new Vector3(0.22f, 0.14f, 2.2f) };
        var lintelArch = new BoxMesh { Size = new Vector3(0.55f, 0.45f, 2.75f) };

        foreach (float zPos in new[] { -10.5f, -3.5f, 3.5f, 10.5f })
        {
            foreach (int side in new[] { -1, 1 })
            {
                var winGroup = new Node3D
                {
                    Position = new Vector3(side * 12.72f, 6.0f, zPos)
                };

                // Glowing stained glass slightly proud of the dark wall
                winGroup.AddChild(new MeshInstance3D
                {
                    Mesh = glassMesh,
                    MaterialOverride = lancetMat,
                    Position = new Vector3(-side * 0.05f, 0f, 0f),
                    Rotation = new Vector3(0f, side == -1 ? Mathf.Pi * 0.5f : -Mathf.Pi * 0.5f, 0f)
                });

                // Left & right carved stone jambs
                winGroup.AddChild(new MeshInstance3D { Mesh = jambMesh, MaterialOverride = materials.CathedralStoneMat, Position = new Vector3(-side * 0.08f, 0f, -1.15f) });
                winGroup.AddChild(new MeshInstance3D { Mesh = jambMesh, MaterialOverride = materials.CathedralStoneMat, Position = new Vector3(-side * 0.08f, 0f,  1.15f) });

                // Sill & top lintel
                winGroup.AddChild(new MeshInstance3D { Mesh = sillMesh, MaterialOverride = materials.CathedralStoneMat, Position = new Vector3(-side * 0.12f, -3.72f, 0f) });
                winGroup.AddChild(new MeshInstance3D { Mesh = lintelArch, MaterialOverride = materials.CathedralStoneMat, Position = new Vector3(-side * 0.10f, 3.72f, 0f) });

                // Gothic cross mullions
                winGroup.AddChild(new MeshInstance3D { Mesh = mullionV, MaterialOverride = materials.CathedralStoneMat, Position = new Vector3(-side * 0.10f, 0f, 0f) });
                winGroup.AddChild(new MeshInstance3D { Mesh = mullionH, MaterialOverride = materials.CathedralStoneMat, Position = new Vector3(-side * 0.10f, 1.3f, 0f) });
                winGroup.AddChild(new MeshInstance3D { Mesh = mullionH, MaterialOverride = materials.CathedralStoneMat, Position = new Vector3(-side * 0.10f, -1.3f, 0f) });

                AddChild(winGroup);
            }
        }
    }

    private void BuildProceduralRoseWindow(ChessMaterialLibrary materials)
    {
        var roseGroup = new Node3D { Position = new Vector3(0f, 8.8f, -19.5f) };
        var roseOuter = new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 3.96f, OuterRadius = 4.44f, Rings = 36, RingSegments = 12 },
            MaterialOverride = materials.CathedralStoneMat,
            Rotation = new Vector3(Mathf.Pi * 0.5f, 0f, 0f)
        };
        var roseGlassMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.388f, 0.400f, 0.945f, 0.28f),
            EmissionEnabled = true,
            Emission = Color.FromHtml("#6366f1"),
            EmissionEnergyMultiplier = 1.3f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
        };
        var roseGlass = new MeshInstance3D
        {
            Mesh = ProceduralMeshBuilder.CreateDiscMesh(4.05f, 32),
            MaterialOverride = roseGlassMat,
            Rotation = new Vector3(Mathf.Pi * 0.5f, 0f, 0f)
        };
        roseGroup.AddChild(roseOuter);
        roseGroup.AddChild(roseGlass);

        var spokeMesh = new BoxMesh { Size = new Vector3(0.14f, 8.1f, 0.16f) };
        for (int i = 0; i < 6; i++)
        {
            var spoke = new MeshInstance3D
            {
                Mesh = spokeMesh,
                MaterialOverride = materials.CathedralStoneMat,
                Rotation = new Vector3(0f, 0f, i * Mathf.Pi / 6f)
            };
            roseGroup.AddChild(spoke);
        }
        AddChild(roseGroup);
    }

    private void BuildEnvironmentAndLights()
    {
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = Color.FromHtml("#0b0c12"),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = Color.FromHtml("#6b7aa1"),
            AmbientLightEnergy = 0.55f,
            TonemapMode = Godot.Environment.ToneMapper.Aces,
            TonemapExposure = 1.15f,
            FogEnabled = true,
            FogMode = Godot.Environment.FogModeEnum.Exponential,
            FogLightColor = Color.FromHtml("#0b0c12"),
            FogDensity = 0.022f,
            GlowEnabled = true,
            GlowIntensity = 0.35f,
            GlowBloom = 0.12f
        };
        AddChild(new WorldEnvironment { Environment = env });

        // Primary overhead key light
        var mainLight = new DirectionalLight3D
        {
            LightColor = Color.FromHtml("#fff4e0"),
            LightEnergy = 1.35f,
            ShadowEnabled = true,
            ShadowBias = 0.04f,
            DirectionalShadowMaxDistance = 42f
        };
        mainLight.Position = new Vector3(6f, 18f, 8f);
        mainLight.LookAtFromPosition(new Vector3(6f, 18f, 8f), Vector3.Zero, Vector3.Up);
        AddChild(mainLight);

        // Cool stained-glass rim light from North Rose Window
        var rimLight = new DirectionalLight3D
        {
            LightColor = Color.FromHtml("#93c5fd"),
            LightEnergy = 0.55f,
            ShadowEnabled = false
        };
        rimLight.LookAtFromPosition(new Vector3(-8f, 12f, -14f), Vector3.Zero, Vector3.Up);
        AddChild(rimLight);

        // Warm sanctuary point light hovering gently above the chessboard
        var boardGlow = new OmniLight3D
        {
            LightColor = Color.FromHtml("#fde68a"),
            LightEnergy = 1.1f,
            OmniRange = 22f,
            OmniAttenuation = 1.5f,
            Position = new Vector3(0f, 7.5f, 0f)
        };
        AddChild(boardGlow);
    }

    private static Node3D CreateClusteredColumn(StandardMaterial3D stoneMat)
    {
        var group = new Node3D();

        group.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0.95f, BottomRadius = 1.15f, Height = 0.8f, RadialSegments = 8 },
            MaterialOverride = stoneMat,
            Position = new Vector3(0f, 0.4f, 0f)
        });

        group.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0.6f, BottomRadius = 0.65f, Height = 10.2f, RadialSegments = 12 },
            MaterialOverride = stoneMat,
            Position = new Vector3(0f, 5.5f, 0f)
        });

        var shaftMesh = new CylinderMesh { TopRadius = 0.22f, BottomRadius = 0.24f, Height = 10.2f, RadialSegments = 8 };
        for (int i = 0; i < 4; i++)
        {
            float a = i * Mathf.Pi * 0.5f;
            group.AddChild(new MeshInstance3D
            {
                Mesh = shaftMesh,
                MaterialOverride = stoneMat,
                Position = new Vector3(Mathf.Cos(a) * 0.58f, 5.5f, Mathf.Sin(a) * 0.58f)
            });
        }

        group.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 1.1f, BottomRadius = 0.75f, Height = 0.7f, RadialSegments = 8 },
            MaterialOverride = stoneMat,
            Position = new Vector3(0f, 10.6f, 0f)
        });

        return group;
    }

    private static Node3D CreatePointedArch(float span, float height, float thickness, StandardMaterial3D stoneMat)
    {
        var group = new Node3D();
        const int segments = 14;
        float halfSpan = span * 0.5f;
        var ribMesh = new BoxMesh { Size = new Vector3(thickness, thickness * 1.4f, thickness) };

        foreach (int side in new[] { -1, 1 })
        {
            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                float x = side * halfSpan * (1f - t);
                float y = Mathf.Sin(t * Mathf.Pi * 0.5f) * height;
                group.AddChild(new MeshInstance3D
                {
                    Mesh = ribMesh,
                    MaterialOverride = stoneMat,
                    Position = new Vector3(x, y, 0f)
                });
            }
        }
        return group;
    }

    public override void _Process(double delta)
    {
        _elapsed += (float)delta;
        for (int i = 0; i < _candles.Count; i++)
        {
            FloatingCandle c = _candles[i];
            Vector3 p = c.Node.Position;
            p.Y = c.BaseY + Mathf.Sin(_elapsed * c.Speed + c.Phase) * 0.28f;
            c.Node.Position = p;
        }
    }
}

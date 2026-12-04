using System;
using System.Collections.Generic;
using Godot;

namespace WizardsChess.Visuals;

/// <summary>
/// Root script of scenes/cathedral.tscn.
/// In-game: hides the editor-only BoardGuideEditorOnly mesh and animates
/// all floating candles found under the "Candles" child node.
/// Also provides BakeCathedralScene() to generate/regenerate scenes/cathedral.tscn.
/// </summary>
public partial class CathedralBuilder : Node3D
{
    public const string CathedralScenePath = "res://scenes/cathedral.tscn";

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
        public OmniLight3D? FlameLight { get; init; }
        public float BaseY { get; init; }
        public float BaseEnergy { get; init; }
        public float Speed { get; init; }
        public float Phase { get; init; }
    }

    public Vector3 GetBoardTopWorldOrigin()
    {
        Node3D? guide = GetNodeOrNull<Node3D>("BoardGuideEditorOnly");
        if (guide != null)
        {
            // BoardGuideEditorOnly represents the outer stone frame centered at y = -0.26 below board top (y = 0)
            return guide.GlobalPosition + new Vector3(0f, 0.26f, 0f);
        }
        return Vector3.Zero;
    }

    public override void _Ready()
    {
        // Hide the editor-only chessboard footprint guide at runtime
        Node3D? guide = GetNodeOrNull<Node3D>("BoardGuideEditorOnly");
        if (guide != null)
        {
            guide.Visible = false;
        }

        RegisterCandlesFromTree();
    }

    private void RegisterCandlesFromTree()
    {
        _candles.Clear();
        Node? candlesRoot = GetNodeOrNull("Candles");
        if (candlesRoot == null) return;

        var rng = new Random(777);
        foreach (Node child in candlesRoot.GetChildren())
        {
            if (child is Node3D candleNode)
            {
                OmniLight3D? flameLight = candleNode.GetNodeOrNull<OmniLight3D>("CandleFlameLight");
                if (flameLight == null)
                {
                    flameLight = new OmniLight3D
                    {
                        Name = "CandleFlameLight",
                        LightColor = Color.FromHtml("#ffcf70"),
                        LightEnergy = 0.65f,
                        OmniRange = 15.0f,
                        OmniAttenuation = 1.35f,
                        ShadowEnabled = false,
                        Position = new Vector3(0f, 0.52f, 0f)
                    };
                    candleNode.AddChild(flameLight);
                }

                _candles.Add(new FloatingCandle
                {
                    Node = candleNode,
                    FlameLight = flameLight,
                    BaseY = candleNode.Position.Y,
                    BaseEnergy = flameLight.LightEnergy,
                    Speed = 1.1f + (float)rng.NextDouble() * 0.8f,
                    Phase = (float)(rng.NextDouble() * Mathf.Tau)
                });
            }
        }
    }

    public override void _Process(double delta)
    {
        _elapsed += (float)delta;
        for (int i = 0; i < _candles.Count; i++)
        {
            FloatingCandle c = _candles[i];
            if (!IsInstanceValid(c.Node)) continue;
            Vector3 p = c.Node.Position;
            p.Y = c.BaseY + Mathf.Sin(_elapsed * c.Speed + c.Phase) * 0.28f;
            c.Node.Position = p;

            if (c.FlameLight != null && IsInstanceValid(c.FlameLight))
            {
                float flicker =
                    Mathf.Sin(_elapsed * 7.3f + c.Phase * 2.1f) * 0.07f +
                    Mathf.Sin(_elapsed * 13.7f + c.Phase * 3.7f) * 0.05f;
                c.FlameLight.LightEnergy = c.BaseEnergy * (1f + flicker);
            }
        }
    }

    /// <summary>
    /// Builds the complete organized Gothic Cathedral node hierarchy and saves it
    /// as an editable Godot scene at res://scenes/cathedral.tscn.
    /// </summary>
    public static Error BakeCathedralScene()
    {
        var materials = new ChessMaterialLibrary();
        var root = new CathedralBuilder { Name = "Cathedral" };

        // 1. WorldEnvironment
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
        AddOwned(root, root, new WorldEnvironment { Name = "WorldEnvironment", Environment = env });

        // 2. Lights
        var lightsGroup = AddOwned(root, root, new Node3D { Name = "Lights" });

        var mainLight = new DirectionalLight3D
        {
            Name = "MainLight",
            LightColor = Color.FromHtml("#fff4e0"),
            LightEnergy = 1.35f,
            ShadowEnabled = true,
            ShadowBias = 0.04f,
            DirectionalShadowMaxDistance = 42f
        };
        mainLight.LookAtFromPosition(new Vector3(6f, 18f, 8f), Vector3.Zero, Vector3.Up);
        AddOwned(root, lightsGroup, mainLight);

        var rimLight = new DirectionalLight3D
        {
            Name = "RimLight",
            LightColor = Color.FromHtml("#93c5fd"),
            LightEnergy = 0.55f,
            ShadowEnabled = false
        };
        rimLight.LookAtFromPosition(new Vector3(-8f, 12f, -14f), Vector3.Zero, Vector3.Up);
        AddOwned(root, lightsGroup, rimLight);

        AddOwned(root, lightsGroup, new OmniLight3D
        {
            Name = "BoardGlow",
            LightColor = Color.FromHtml("#fde68a"),
            LightEnergy = 1.1f,
            OmniRange = 22f,
            OmniAttenuation = 1.5f,
            Position = new Vector3(0f, 7.5f, 0f)
        });

        AddOwned(root, lightsGroup, new OmniLight3D
        {
            Name = "RoseGlow",
            LightColor = Color.FromHtml("#818cf8"),
            LightEnergy = 1.8f,
            OmniRange = 16f,
            Position = new Vector3(0f, 8.8f, -17.5f)
        });

        // 3. Editor-Only Chessboard Footprint Guide (hidden at runtime)
        var guideMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.98f, 0.80f, 0.08f, 0.22f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
        };
        AddOwned(root, root, new MeshInstance3D
        {
            Name = "BoardGuideEditorOnly",
            Mesh = new BoxMesh { Size = new Vector3(9.4f, 0.42f, 9.4f) },
            MaterialOverride = guideMat,
            Position = new Vector3(0f, -0.26f, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });

        // 4. Architecture (Floor, Side Walls, North Wall, Framed Stained-Glass Windows)
        var archGroup = AddOwned(root, root, new Node3D { Name = "Architecture" });

        AddOwned(root, archGroup, new MeshInstance3D
        {
            Name = "SanctuaryFloor",
            Mesh = new CylinderMesh { TopRadius = 28f, BottomRadius = 28f, Height = 0.5f, RadialSegments = 48 },
            MaterialOverride = materials.CathedralDarkStoneMat,
            Position = new Vector3(0f, -0.85f, 0f)
        });

        BuildWallsAndWindowsForBake(root, archGroup, materials);

        // 5. Gothic Dais (Altar under chessboard)
        Node3D? dais = InstantiateNormalizedGlb(DaisAssetPath, 11.8f, fitByWidth: true, PivotAnchor.TopCenter,
            new Vector3(0f, -0.47f, 0f), rotY: 0f, "GothicDais");
        if (dais != null)
        {
            AddOwned(root, root, dais);
        }

        // 6. North Rose Window (facing +Z toward chessboard)
        Node3D? rose = InstantiateNormalizedGlb(RoseWindowAssetPath, 8.8f, fitByWidth: false, PivotAnchor.Center,
            new Vector3(0f, 8.8f, -19.5f), rotY: Mathf.Pi * 0.5f, "NorthRoseWindow");
        if (rose != null)
        {
            AddOwned(root, root, rose);
        }

        // 7. Columns (10 instances) & Arches (4 instances, omitting z=0 for unobstructed Top-Down)
        var columnsGroup = AddOwned(root, root, new Node3D { Name = "Columns" });
        var archesGroup = AddOwned(root, root, new Node3D { Name = "Arches" });

        float[] colZPositions = { -14f, -7f, 0f, 7f, 14f };
        const float colXOffset = 10.5f;
        int colIdx = 1;
        int archIdx = 1;

        foreach (float zPos in colZPositions)
        {
            foreach (int side in new[] { -1, 1 })
            {
                string sideTag = side < 0 ? "West" : "East";
                Node3D? col = InstantiateNormalizedGlb(ColumnAssetPath, 11.2f, fitByWidth: false, PivotAnchor.BottomCenter,
                    new Vector3(side * colXOffset, -0.6f, zPos), rotY: 0f, $"Column_{colIdx:00}_{sideTag}");
                if (col != null) AddOwned(root, columnsGroup, col);
                colIdx++;
            }

            if (MathF.Abs(zPos) > 0.5f)
            {
                Node3D? arch = InstantiateNormalizedGlb(ArchAssetPath, colXOffset * 2f + 0.6f, fitByWidth: true, PivotAnchor.BottomCenter,
                    new Vector3(0f, 9.8f, zPos), rotY: Mathf.Pi * 0.5f, $"Arch_{archIdx:00}");
                if (arch != null) AddOwned(root, archesGroup, arch);
                archIdx++;
            }
        }

        // 8. 18 Floating Enchanted Candles
        var candlesGroup = AddOwned(root, root, new Node3D { Name = "Candles" });
        for (int i = 0; i < 18; i++)
        {
            float angle = (float)i / 18f * Mathf.Tau;
            float radius = 7.2f + (i % 3) * 2.2f;
            float baseY = 4.6f + (i % 4) * 1.15f;
            Vector3 pos = new(Mathf.Cos(angle) * radius, baseY, Mathf.Sin(angle) * radius);

            Node3D? candle = InstantiateNormalizedGlb(CandleAssetPath, 1.05f, fitByWidth: false, PivotAnchor.Center,
                pos, rotY: -angle, $"Candle_{i + 1:00}");
            if (candle != null) AddOwned(root, candlesGroup, candle);
        }

        var packed = new PackedScene();
        Error packErr = packed.Pack(root);
        if (packErr != Error.Ok)
        {
            GD.PrintErr($"Failed to pack cathedral scene: {packErr}");
            root.QueueFree();
            return packErr;
        }

        Error saveErr = ResourceSaver.Save(packed, CathedralScenePath);
        root.QueueFree();
        GD.Print($"Baked {CathedralScenePath}: {saveErr}");
        return saveErr;
    }

    private static T AddOwned<T>(Node owner, Node parent, T child) where T : Node
    {
        parent.AddChild(child);
        child.Owner = owner;
        return child;
    }

    private static Node3D? InstantiateNormalizedGlb(
        string resPath, float targetSize, bool fitByWidth, PivotAnchor anchor,
        Vector3 targetPos, float rotY, string nodeName)
    {
        if (!ResourceLoader.Exists(resPath)) return null;
        PackedScene? packed = ResourceLoader.Load<PackedScene>(resPath);
        if (packed == null || packed.Instantiate() is not Node3D instance) return null;

        instance.Name = nodeName;
        Aabb bounds = ModelLoader.ComputeCombinedAabb(instance);
        float currentDim = fitByWidth ? MathF.Max(bounds.Size.X, bounds.Size.Z) : bounds.Size.Y;

        float scale = currentDim > 0.0001f ? targetSize / currentDim : 1f;
        Vector3 center = bounds.Position + bounds.Size * 0.5f;
        float offsetY = anchor switch
        {
            PivotAnchor.BottomCenter => -bounds.Position.Y * scale,
            PivotAnchor.TopCenter => -(bounds.Position.Y + bounds.Size.Y) * scale,
            _ => -center.Y * scale
        };

        var localOffset = new Vector3(-center.X * scale, offsetY, -center.Z * scale);
        Vector3 rotatedOffset = Basis.FromEuler(new Vector3(0f, rotY, 0f)) * localOffset;

        instance.Scale = Vector3.One * scale;
        instance.Rotation = new Vector3(0f, rotY, 0f);
        instance.Position = targetPos + rotatedOffset;
        return instance;
    }

    private static void BuildWallsAndWindowsForBake(Node owner, Node3D archGroup, ChessMaterialLibrary materials)
    {
        var wallsGroup = AddOwned(owner, archGroup, new Node3D { Name = "Walls" });
        var windowsGroup = AddOwned(owner, archGroup, new Node3D { Name = "Windows" });

        var sideWallMesh = new BoxMesh { Size = new Vector3(0.6f, 15.0f, 40.0f) };
        var corniceMesh = new BoxMesh { Size = new Vector3(1.1f, 0.55f, 40.0f) };
        var plinthWallMesh = new BoxMesh { Size = new Vector3(1.0f, 1.4f, 40.0f) };

        foreach (int side in new[] { -1, 1 })
        {
            string tag = side < 0 ? "West" : "East";
            AddOwned(owner, wallsGroup, new MeshInstance3D
            {
                Name = $"SideWall_{tag}",
                Mesh = sideWallMesh,
                MaterialOverride = materials.CathedralDarkStoneMat,
                Position = new Vector3(side * 13.1f, 6.7f, 0f)
            });
            AddOwned(owner, wallsGroup, new MeshInstance3D
            {
                Name = $"Plinth_{tag}",
                Mesh = plinthWallMesh,
                MaterialOverride = materials.CathedralStoneMat,
                Position = new Vector3(side * 12.8f, 0.1f, 0f)
            });
            AddOwned(owner, wallsGroup, new MeshInstance3D
            {
                Name = $"Cornice_{tag}",
                Mesh = corniceMesh,
                MaterialOverride = materials.CathedralStoneMat,
                Position = new Vector3(side * 12.75f, 13.8f, 0f)
            });
        }

        AddOwned(owner, wallsGroup, new MeshInstance3D
        {
            Name = "NorthWall",
            Mesh = new BoxMesh { Size = new Vector3(26.8f, 16.5f, 0.7f) },
            MaterialOverride = materials.CathedralDarkStoneMat,
            Position = new Vector3(0f, 7.4f, -20.3f)
        });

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

        int winIdx = 1;
        foreach (float zPos in new[] { -10.5f, -3.5f, 3.5f, 10.5f })
        {
            foreach (int side in new[] { -1, 1 })
            {
                string tag = side < 0 ? "West" : "East";
                var winGroup = AddOwned(owner, windowsGroup, new Node3D
                {
                    Name = $"Window_{winIdx:00}_{tag}",
                    Position = new Vector3(side * 12.72f, 6.0f, zPos)
                });
                winIdx++;

                AddOwned(owner, winGroup, new MeshInstance3D
                {
                    Name = "Glass",
                    Mesh = glassMesh,
                    MaterialOverride = lancetMat,
                    Position = new Vector3(-side * 0.05f, 0f, 0f),
                    Rotation = new Vector3(0f, side == -1 ? Mathf.Pi * 0.5f : -Mathf.Pi * 0.5f, 0f)
                });
                AddOwned(owner, winGroup, new MeshInstance3D { Name = "JambLeft", Mesh = jambMesh, MaterialOverride = materials.CathedralStoneMat, Position = new Vector3(-side * 0.08f, 0f, -1.15f) });
                AddOwned(owner, winGroup, new MeshInstance3D { Name = "JambRight", Mesh = jambMesh, MaterialOverride = materials.CathedralStoneMat, Position = new Vector3(-side * 0.08f, 0f,  1.15f) });
                AddOwned(owner, winGroup, new MeshInstance3D { Name = "Sill", Mesh = sillMesh, MaterialOverride = materials.CathedralStoneMat, Position = new Vector3(-side * 0.12f, -3.72f, 0f) });
                AddOwned(owner, winGroup, new MeshInstance3D { Name = "Lintel", Mesh = lintelArch, MaterialOverride = materials.CathedralStoneMat, Position = new Vector3(-side * 0.10f, 3.72f, 0f) });
                AddOwned(owner, winGroup, new MeshInstance3D { Name = "MullionV", Mesh = mullionV, MaterialOverride = materials.CathedralStoneMat, Position = new Vector3(-side * 0.10f, 0f, 0f) });
                AddOwned(owner, winGroup, new MeshInstance3D { Name = "MullionH1", Mesh = mullionH, MaterialOverride = materials.CathedralStoneMat, Position = new Vector3(-side * 0.10f, 1.3f, 0f) });
                AddOwned(owner, winGroup, new MeshInstance3D { Name = "MullionH2", Mesh = mullionH, MaterialOverride = materials.CathedralStoneMat, Position = new Vector3(-side * 0.10f, -1.3f, 0f) });
            }
        }
    }
}

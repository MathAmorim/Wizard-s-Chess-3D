using System;
using Godot;

namespace WizardsChess.Controllers;

public partial class OrbitCameraController : Node3D
{
    public readonly record struct CameraPreset(string Name, float ThetaOffset, float Phi, float Radius);

    private static readonly CameraPreset[] Presets =
    {
        new("Cathedral",     0f,       0.88f, 16.5f),
        new("Player View",   0f,       1.05f, 13.8f),
        new("Opponent View", Mathf.Pi, 1.05f, 13.8f),
        new("Top-Down",      0f,       0.18f, 17.5f)
    };

    public Camera3D Camera { get; private set; } = null!;
    public int PresetIndex { get; private set; }
    public string CurrentPresetName => Presets[PresetIndex].Name;

    private float _theta;
    private float _phi = 0.88f;
    private float _radius = 16.5f;
    private float _targetTheta;
    private float _targetPhi = 0.88f;
    private float _targetRadius = 16.5f;

    public override void _Ready()
    {
        Camera = new Camera3D
        {
            Name = "MainCamera",
            Fov = 45f,
            Near = 0.1f,
            Far = 120f,
            Current = true
        };
        AddChild(Camera);
        ApplyCameraTransform();
    }

    public void InitializeOrientation(bool playerControlsBlackOnly)
    {
        float initialTheta = playerControlsBlackOnly ? Mathf.Pi : 0f;
        _theta = initialTheta;
        _targetTheta = initialTheta;
        _phi = 0.88f;
        _targetPhi = 0.88f;
        _radius = 16.5f;
        _targetRadius = 16.5f;
        PresetIndex = 0;
        ApplyCameraTransform();
    }

    public string OrientToPlayer(int presetIndex, bool playerControlsBlackOnly)
    {
        PresetIndex = ((presetIndex % Presets.Length) + Presets.Length) % Presets.Length;
        CameraPreset preset = Presets[PresetIndex];
        float baseTheta = playerControlsBlackOnly ? Mathf.Pi : 0f;
        _targetTheta = baseTheta + preset.ThetaOffset;
        _targetPhi = preset.Phi;
        _targetRadius = preset.Radius;
        return preset.Name;
    }

    public string CyclePreset(bool playerControlsBlackOnly)
    {
        return OrientToPlayer((PresetIndex + 1) % Presets.Length, playerControlsBlackOnly);
    }

    public void OrbitDrag(Vector2 delta)
    {
        _targetTheta -= delta.X * 0.007f;
        _targetPhi = Math.Clamp(_targetPhi - delta.Y * 0.006f, 0.15f, 1.38f);
    }

    public void Zoom(float scrollSteps)
    {
        _targetRadius = Math.Clamp(_targetRadius + scrollSteps * 1.15f, 9.0f, 25.0f);
    }

    public override void _Process(double delta)
    {
        float factor = 1f - MathF.Pow(1f - 0.09f, (float)(delta * 60.0));
        _theta += (_targetTheta - _theta) * factor;
        _phi += (_targetPhi - _phi) * factor;
        _radius += (_targetRadius - _radius) * factor;
        ApplyCameraTransform();
    }

    private void ApplyCameraTransform()
    {
        if (Camera == null) return;
        Vector3 pos = new(
            _radius * Mathf.Sin(_phi) * Mathf.Sin(_theta),
            _radius * Mathf.Cos(_phi),
            _radius * Mathf.Sin(_phi) * Mathf.Cos(_theta)
        );
        Camera.LookAtFromPosition(pos, new Vector3(0f, 0.4f, 0f), Vector3.Up);
    }
}

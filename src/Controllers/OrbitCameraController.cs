using System;
using Godot;

namespace WizardsChess.Controllers;

public partial class OrbitCameraController : Node3D
{
    public readonly record struct CameraPreset(string Name, float ThetaOffset, float Phi, float Radius, bool IsFreeCam = false);

    private static readonly CameraPreset[] Presets =
    {
        new("Cathedral",     0f,       0.88f, 16.5f),
        new("Player View",   0f,       1.05f, 13.8f),
        new("Opponent View", Mathf.Pi, 1.05f, 13.8f),
        new("Top-Down",      0f,       0.14f, 14.5f),
        new("Free Cam",      0f,       0.88f, 16.5f, IsFreeCam: true)
    };

    public Camera3D Camera { get; private set; } = null!;
    public int PresetIndex { get; private set; }
    public string CurrentPresetName => Presets[PresetIndex].Name;
    public bool IsFreeCam => Presets[PresetIndex].IsFreeCam;
    public Vector3 LookTarget { get; set; } = new(0f, 0.4f, 0f);

    private float _theta;
    private float _phi = 0.88f;
    private float _radius = 16.5f;
    private float _targetTheta;
    private float _targetPhi = 0.88f;
    private float _targetRadius = 16.5f;

    // Free Camera state
    private Vector3 _freePos = new(0f, 8f, 12f);
    private float _freeYaw;
    private float _freePitch = -0.55f;
    private float _freeMoveSpeed = 10.5f;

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
        ApplyOrbitTransform();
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
        ApplyOrbitTransform();
    }

    public string OrientToPlayer(int presetIndex, bool playerControlsBlackOnly)
    {
        PresetIndex = ((presetIndex % Presets.Length) + Presets.Length) % Presets.Length;
        CameraPreset preset = Presets[PresetIndex];

        if (preset.IsFreeCam)
        {
            EnterFreeCamFromCurrentCamera();
            return preset.Name;
        }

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

    private void EnterFreeCamFromCurrentCamera()
    {
        if (Camera == null) return;
        _freePos = Camera.GlobalPosition;
        Vector3 forward = -Camera.GlobalTransform.Basis.Z.Normalized();
        _freeYaw = Mathf.Atan2(-forward.X, -forward.Z);
        _freePitch = Math.Clamp(Mathf.Asin(Math.Clamp(forward.Y, -0.99f, 0.99f)), -1.45f, 1.45f);
        ApplyFreeTransform();
    }

    public void OrbitDrag(Vector2 delta)
    {
        if (IsFreeCam)
        {
            _freeYaw -= delta.X * 0.0055f;
            _freePitch = Math.Clamp(_freePitch - delta.Y * 0.0055f, -1.45f, 1.45f);
            ApplyFreeTransform();
            return;
        }

        _targetTheta -= delta.X * 0.007f;
        _targetPhi = Math.Clamp(_targetPhi - delta.Y * 0.006f, 0.12f, 1.38f);
    }

    public void Zoom(float scrollSteps)
    {
        if (IsFreeCam)
        {
            Vector3 forward = -Camera.GlobalTransform.Basis.Z.Normalized();
            _freePos = ClampFreePosition(_freePos - forward * (scrollSteps * 1.4f));
            ApplyFreeTransform();
            return;
        }

        _targetRadius = Math.Clamp(_targetRadius + scrollSteps * 1.15f, 9.0f, 25.0f);
    }

    public void UpdateFreeMovement(float dt, bool allowInput)
    {
        if (!IsFreeCam || !allowInput) return;

        Vector3 forward = new(-Mathf.Sin(_freeYaw), 0f, -Mathf.Cos(_freeYaw));
        Vector3 right = new(Mathf.Cos(_freeYaw), 0f, -Mathf.Sin(_freeYaw));
        Vector3 move = Vector3.Zero;

        if (Input.IsKeyPressed(Key.Up) || Input.IsKeyPressed(Key.W)) move += forward;
        if (Input.IsKeyPressed(Key.Down) || Input.IsKeyPressed(Key.S)) move -= forward;
        if (Input.IsKeyPressed(Key.Right) || Input.IsKeyPressed(Key.D)) move += right;
        if (Input.IsKeyPressed(Key.Left) || Input.IsKeyPressed(Key.A)) move -= right;
        if (Input.IsKeyPressed(Key.Space)) move += Vector3.Up;
        if (Input.IsKeyPressed(Key.Shift)) move += Vector3.Down;

        if (move.LengthSquared() > 0.0001f)
        {
            _freePos = ClampFreePosition(_freePos + move.Normalized() * (_freeMoveSpeed * dt));
            ApplyFreeTransform();
        }
    }

    private static Vector3 ClampFreePosition(Vector3 p)
    {
        return new Vector3(
            Math.Clamp(p.X, -24.0f, 24.0f),
            Math.Clamp(p.Y, 0.8f, 42.0f),
            Math.Clamp(p.Z, -24.0f, 24.0f)
        );
    }

    public override void _Process(double delta)
    {
        if (IsFreeCam) return;

        float factor = 1f - MathF.Pow(1f - 0.09f, (float)(delta * 60.0));
        _theta += (_targetTheta - _theta) * factor;
        _phi += (_targetPhi - _phi) * factor;
        _radius += (_targetRadius - _radius) * factor;
        ApplyOrbitTransform();
    }

    private void ApplyOrbitTransform()
    {
        if (Camera == null) return;
        Vector3 offset = new(
            _radius * Mathf.Sin(_phi) * Mathf.Sin(_theta),
            _radius * Mathf.Cos(_phi),
            _radius * Mathf.Sin(_phi) * Mathf.Cos(_theta)
        );
        Camera.LookAtFromPosition(LookTarget + offset, LookTarget, Vector3.Up);
    }

    private void ApplyFreeTransform()
    {
        if (Camera == null) return;
        Camera.Position = _freePos;
        Camera.Rotation = new Vector3(_freePitch, _freeYaw, 0f);
    }
}

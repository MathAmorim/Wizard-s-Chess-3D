using Godot;
using WizardsChess.Core;

namespace WizardsChess.Visuals;

public partial class Piece3D : Node3D
{
    public PieceType PieceType { get; set; }
    public PieceColor PieceColor { get; set; }
    public string Square { get; set; } = "";
    public float TopHeight { get; set; } = 1.0f;
    public float IdlePhase { get; set; }
    public Vector3 BasePosition { get; set; }
    public Node3D? FloatingAccessory { get; set; }

    public void UpdateIdle(float elapsed, bool isSelected, bool isDragged)
    {
        if (isDragged)
        {
            if (FloatingAccessory != null)
            {
                Vector3 rot = FloatingAccessory.Rotation;
                rot.Y = elapsed * 2.2f;
                FloatingAccessory.Rotation = rot;
            }
            return;
        }

        float breathe = Mathf.Sin(elapsed * 2.2f + IdlePhase) * 0.032f;
        Vector3 pos = Position;
        pos.Y = isSelected ? 0.24f + breathe * 1.5f : Mathf.Max(0f, breathe);
        Position = pos;

        Rotation = new Vector3(
            Mathf.Cos(elapsed * 1.2f + IdlePhase) * 0.022f,
            0f,
            Mathf.Sin(elapsed * 1.4f + IdlePhase) * 0.022f
        );

        if (FloatingAccessory != null)
        {
            FloatingAccessory.Rotation = new Vector3(0f, elapsed * 0.85f + IdlePhase, 0f);
            FloatingAccessory.Position = new Vector3(0f, Mathf.Sin(elapsed * 3.0f + IdlePhase) * 0.035f, 0f);
        }
    }
}

using System;
using Godot;

namespace WizardsChess.Visuals;

public enum PivotAnchor
{
    BottomCenter,
    TopCenter,
    Center
}

/// <summary>
/// Loads .glb/.gltf PackedScene assets and normalizes their scale and pivot
/// based on the combined AABB of all MeshInstance3D descendants.
/// </summary>
public static class ModelLoader
{
    public static Node3D? LoadFitHeight(string resPath, float targetHeight, PivotAnchor anchor = PivotAnchor.BottomCenter)
    {
        return LoadNormalized(resPath, targetHeight, fitByWidth: false, anchor);
    }

    public static Node3D? LoadFitWidth(string resPath, float targetWidth, PivotAnchor anchor = PivotAnchor.BottomCenter)
    {
        return LoadNormalized(resPath, targetWidth, fitByWidth: true, anchor);
    }

    private static Node3D? LoadNormalized(string resPath, float targetSize, bool fitByWidth, PivotAnchor anchor)
    {
        if (!ResourceLoader.Exists(resPath))
            return null;

        PackedScene? packed = ResourceLoader.Load<PackedScene>(resPath);
        if (packed == null)
            return null;

        if (packed.Instantiate() is not Node3D instance)
            return null;

        Aabb bounds = ComputeCombinedAabb(instance);
        float currentDim = fitByWidth
            ? MathF.Max(bounds.Size.X, bounds.Size.Z)
            : bounds.Size.Y;

        var wrapper = new Node3D();
        wrapper.AddChild(instance);

        if (currentDim > 0.0001f)
        {
            float scale = targetSize / currentDim;
            instance.Scale = Vector3.One * scale;

            Vector3 center = bounds.Position + bounds.Size * 0.5f;
            float offsetY = anchor switch
            {
                PivotAnchor.BottomCenter => -bounds.Position.Y * scale,
                PivotAnchor.TopCenter => -(bounds.Position.Y + bounds.Size.Y) * scale,
                _ => -center.Y * scale
            };

            instance.Position = new Vector3(
                -center.X * scale,
                offsetY,
                -center.Z * scale
            );
        }

        return wrapper;
    }

    public static Aabb ComputeCombinedAabb(Node3D root)
    {
        bool hasAny = false;
        Aabb combined = default;
        AccumulateAabb(root, Transform3D.Identity, ref hasAny, ref combined);
        return hasAny ? combined : new Aabb(Vector3.Zero, Vector3.One);
    }

    private static void AccumulateAabb(Node node, Transform3D parentTransform, ref bool hasAny, ref Aabb combined)
    {
        Transform3D current = parentTransform;
        if (node is Node3D n3d)
        {
            current = parentTransform * n3d.Transform;
        }

        if (node is MeshInstance3D meshInst && meshInst.Mesh != null)
        {
            Aabb local = meshInst.Mesh.GetAabb();
            Aabb transformed = TransformAabb(local, current);
            if (!hasAny)
            {
                combined = transformed;
                hasAny = true;
            }
            else
            {
                combined = combined.Merge(transformed);
            }
        }

        foreach (Node child in node.GetChildren())
        {
            AccumulateAabb(child, current, ref hasAny, ref combined);
        }
    }

    private static Aabb TransformAabb(Aabb aabb, Transform3D xform)
    {
        Vector3 min = new(float.MaxValue, float.MaxValue, float.MaxValue);
        Vector3 max = new(float.MinValue, float.MinValue, float.MinValue);

        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = new(
                (i & 1) == 0 ? aabb.Position.X : aabb.End.X,
                (i & 2) == 0 ? aabb.Position.Y : aabb.End.Y,
                (i & 4) == 0 ? aabb.Position.Z : aabb.End.Z
            );
            Vector3 p = xform * corner;
            min = min.Min(p);
            max = max.Max(p);
        }

        return new Aabb(min, max - min);
    }
}

using System;
using Godot;

namespace WizardsChess.Visuals;

public sealed class ChessMaterialLibrary
{
    public StandardMaterial3D WhitePieceMat { get; }
    public StandardMaterial3D BlackPieceMat { get; }
    public StandardMaterial3D WhiteAccentMat { get; }
    public StandardMaterial3D BlackAccentMat { get; }
    public StandardMaterial3D LightTileMat { get; }
    public StandardMaterial3D DarkTileMat { get; }
    public StandardMaterial3D BrassGroutMat { get; }
    public StandardMaterial3D CathedralStoneMat { get; }
    public StandardMaterial3D CathedralDarkStoneMat { get; }

    public ChessMaterialLibrary()
    {
        var whiteMarbleTex = CreateMarbleTexture(true, false, seed: 101);
        var blackObsidianTex = CreateMarbleTexture(false, false, seed: 202);
        var lightTileTex = CreateMarbleTexture(true, true, seed: 303);
        var darkTileTex = CreateMarbleTexture(false, true, seed: 404);

        WhitePieceMat = new StandardMaterial3D
        {
            AlbedoColor = Color.FromHtml("#faf7f0"),
            AlbedoTexture = whiteMarbleTex,
            Roughness = 0.22f,
            Metallic = 0.04f,
            ClearcoatEnabled = true,
            Clearcoat = 0.85f,
            ClearcoatRoughness = 0.14f
        };

        BlackPieceMat = new StandardMaterial3D
        {
            AlbedoColor = Color.FromHtml("#221c33"),
            AlbedoTexture = blackObsidianTex,
            Roughness = 0.14f,
            Metallic = 0.18f,
            ClearcoatEnabled = true,
            Clearcoat = 1.0f,
            ClearcoatRoughness = 0.08f
        };

        WhiteAccentMat = new StandardMaterial3D
        {
            AlbedoColor = Color.FromHtml("#fbbf24"),
            EmissionEnabled = true,
            Emission = Color.FromHtml("#78350f"),
            EmissionEnergyMultiplier = 0.55f,
            Roughness = 0.25f,
            Metallic = 0.85f
        };

        BlackAccentMat = new StandardMaterial3D
        {
            AlbedoColor = Color.FromHtml("#a855f7"),
            EmissionEnabled = true,
            Emission = Color.FromHtml("#581c87"),
            EmissionEnergyMultiplier = 0.85f,
            Roughness = 0.20f,
            Metallic = 0.75f
        };

        LightTileMat = new StandardMaterial3D
        {
            AlbedoColor = Color.FromHtml("#f5f0e4"),
            AlbedoTexture = lightTileTex,
            Roughness = 0.28f,
            Metallic = 0.02f,
            ClearcoatEnabled = true,
            Clearcoat = 0.55f,
            ClearcoatRoughness = 0.20f
        };

        DarkTileMat = new StandardMaterial3D
        {
            AlbedoColor = Color.FromHtml("#1b1729"),
            AlbedoTexture = darkTileTex,
            Roughness = 0.18f,
            Metallic = 0.14f,
            ClearcoatEnabled = true,
            Clearcoat = 0.85f,
            ClearcoatRoughness = 0.12f
        };

        BrassGroutMat = new StandardMaterial3D
        {
            AlbedoColor = Color.FromHtml("#d9a441"),
            Roughness = 0.32f,
            Metallic = 0.85f
        };

        CathedralStoneMat = new StandardMaterial3D
        {
            AlbedoColor = Color.FromHtml("#1e202c"),
            Roughness = 0.85f,
            Metallic = 0.08f
        };

        CathedralDarkStoneMat = new StandardMaterial3D
        {
            AlbedoColor = Color.FromHtml("#13141c"),
            Roughness = 0.72f,
            Metallic = 0.15f
        };
    }

    public static ImageTexture CreateMarbleTexture(bool isWhite, bool withTileBorder, int seed)
    {
        const int size = 256;
        var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        Color baseColor = isWhite ? Color.FromHtml("#f8f5ec") : Color.FromHtml("#100e18");
        img.Fill(baseColor);

        var rng = new Random(seed);

        // Mineral veins
        for (int i = 0; i < 32; i++)
        {
            float x = (float)(rng.NextDouble() * size);
            float y = (float)(rng.NextDouble() * size);
            float alpha = isWhite
                ? (float)(0.12 + rng.NextDouble() * 0.16)
                : (float)(0.10 + rng.NextDouble() * 0.18);
            Color veinColor = isWhite
                ? new Color(170f / 255f, 148f / 255f, 112f / 255f, alpha)
                : new Color(139f / 255f, 92f / 255f, 246f / 255f, alpha);
            int width = Math.Max(1, (int)Math.Round(1.0 + rng.NextDouble() * 2.0));

            for (int s = 0; s < 12; s++)
            {
                float nx = x + (float)((rng.NextDouble() - 0.5) * 45.0);
                float ny = y + (float)((rng.NextDouble() - 0.5) * 45.0);
                DrawLineBlended(img, x, y, nx, ny, veinColor, width);
                x = nx;
                y = ny;
            }
        }

        if (withTileBorder)
        {
            Color outerBorder = isWhite
                ? new Color(180f / 255f, 150f / 255f, 95f / 255f, 0.55f)
                : new Color(168f / 255f, 85f / 255f, 247f / 255f, 0.38f);
            DrawRectBorder(img, 4, size - 5, outerBorder, 6);

            Color innerBorder = isWhite
                ? new Color(1f, 1f, 1f, 0.7f)
                : new Color(1f, 1f, 1f, 0.12f);
            DrawRectBorder(img, 10, size - 11, innerBorder, 2);
        }

        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }

    private static void DrawLineBlended(Image img, float x0, float y0, float x1, float y1, Color color, int radius)
    {
        int w = img.GetWidth();
        int h = img.GetHeight();
        int steps = Math.Max(1, (int)MathF.Ceiling(MathF.Max(MathF.Abs(x1 - x0), MathF.Abs(y1 - y0))));
        for (int i = 0; i <= steps; i++)
        {
            float t = (float)i / steps;
            int px = (int)MathF.Round(x0 + (x1 - x0) * t);
            int py = (int)MathF.Round(y0 + (y1 - y0) * t);

            for (int dy = -radius + 1; dy < radius; dy++)
            {
                for (int dx = -radius + 1; dx < radius; dx++)
                {
                    int cx = px + dx;
                    int cy = py + dy;
                    if ((uint)cx < (uint)w && (uint)cy < (uint)h)
                    {
                        Color dst = img.GetPixel(cx, cy);
                        img.SetPixel(cx, cy, dst.Lerp(new Color(color.R, color.G, color.B, 1f), color.A));
                    }
                }
            }
        }
    }

    private static void DrawRectBorder(Image img, int min, int max, Color color, int thickness)
    {
        int w = img.GetWidth();
        int h = img.GetHeight();
        for (int t = 0; t < thickness; t++)
        {
            int a = min + t;
            int b = max - t;
            if (a > b) break;
            for (int x = a; x <= b; x++)
            {
                BlendPixel(img, x, a, color, w, h);
                BlendPixel(img, x, b, color, w, h);
            }
            for (int y = a + 1; y < b; y++)
            {
                BlendPixel(img, a, y, color, w, h);
                BlendPixel(img, b, y, color, w, h);
            }
        }
    }

    private static void BlendPixel(Image img, int x, int y, Color color, int w, int h)
    {
        if ((uint)x < (uint)w && (uint)y < (uint)h)
        {
            Color dst = img.GetPixel(x, y);
            img.SetPixel(x, y, dst.Lerp(new Color(color.R, color.G, color.B, 1f), color.A));
        }
    }
}

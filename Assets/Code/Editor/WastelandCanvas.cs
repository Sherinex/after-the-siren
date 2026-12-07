using System.IO;
using UnityEditor;
using UnityEngine;

// Холст для рисования спрайтов простыми фигурами со сглаженными краями.
// Фигура задаётся функцией расстояния (SDF): отрицательная внутри, положительная снаружи.
public class WastelandCanvas
{
    public delegate float Sdf(Vector2 p);

    public readonly int Width, Height;
    public readonly float Ppu;
    public readonly Vector2 Min;
    public readonly Color[] Pixels;

    public WastelandCanvas(Vector2 min, Vector2 size, float ppu, Color clear)
    {
        Min = min;
        Ppu = ppu;
        Width = Mathf.RoundToInt(size.x * ppu);
        Height = Mathf.RoundToInt(size.y * ppu);
        Pixels = new Color[Width * Height];
        for (int i = 0; i < Pixels.Length; i++) Pixels[i] = clear;
    }

    public Vector2 ToWorld(int x, int y)
    {
        return new Vector2(Min.x + (x + 0.5f) / Ppu, Min.y + (y + 0.5f) / Ppu);
    }

    public float Coverage(float sd)
    {
        return Mathf.Clamp01(0.5f - sd * Ppu);
    }

    // Рисует фигуру в прямоугольнике center ± extent
    public void Fill(Vector2 center, Vector2 extent, Sdf sdf, Color color, float alpha = 1f)
    {
        int x0 = Mathf.Max(0, Mathf.FloorToInt((center.x - extent.x - Min.x) * Ppu));
        int x1 = Mathf.Min(Width - 1, Mathf.CeilToInt((center.x + extent.x - Min.x) * Ppu));
        int y0 = Mathf.Max(0, Mathf.FloorToInt((center.y - extent.y - Min.y) * Ppu));
        int y1 = Mathf.Min(Height - 1, Mathf.CeilToInt((center.y + extent.y - Min.y) * Ppu));
        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                float a = Coverage(sdf(ToWorld(x, y))) * alpha;
                if (a > 0f) Blend(y * Width + x, color, a);
            }
        }
    }

    public void Fill(Vector2 center, float extent, Sdf sdf, Color color, float alpha = 1f)
    {
        Fill(center, new Vector2(extent, extent), sdf, color, alpha);
    }

    // Мягкое пятно: прозрачность плавно убывает от центра к краю
    public void SoftCircle(Vector2 center, float radius, Color color, float alpha)
    {
        int x0 = Mathf.Max(0, Mathf.FloorToInt((center.x - radius - Min.x) * Ppu));
        int x1 = Mathf.Min(Width - 1, Mathf.CeilToInt((center.x + radius - Min.x) * Ppu));
        int y0 = Mathf.Max(0, Mathf.FloorToInt((center.y - radius - Min.y) * Ppu));
        int y1 = Mathf.Min(Height - 1, Mathf.CeilToInt((center.y + radius - Min.y) * Ppu));
        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                float t = Mathf.Clamp01(1f - Vector2.Distance(ToWorld(x, y), center) / radius);
                if (t > 0f) Blend(y * Width + x, color, t * t * alpha);
            }
        }
    }

    // Наложение цвета поверх с учётом прозрачности (работает и на прозрачном холсте)
    public void Blend(int i, Color color, float a)
    {
        Color d = Pixels[i];
        float outA = a + d.a * (1f - a);
        if (outA <= 0f) return;
        float k = d.a * (1f - a);
        Pixels[i] = new Color(
            (color.r * a + d.r * k) / outA,
            (color.g * a + d.g * k) / outA,
            (color.b * a + d.b * k) / outA,
            outA);
    }

    public void Save(string path)
    {
        var tex = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
        tex.SetPixels(Pixels);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    #region Фигуры

    public static float Circle(Vector2 p, Vector2 c, float r)
    {
        return Vector2.Distance(p, c) - r;
    }

    public static float Ellipse(Vector2 p, Vector2 c, float rx, float ry)
    {
        Vector2 q = new Vector2((p.x - c.x) / rx, (p.y - c.y) / ry);
        return (q.magnitude - 1f) * Mathf.Min(rx, ry);
    }

    // Прямоугольник со скруглёнными углами, повёрнутый на angle (радианы)
    public static float Box(Vector2 p, Vector2 c, Vector2 half, float radius, float angle = 0f)
    {
        Vector2 q = Rotate(p - c, -angle);
        q = new Vector2(Mathf.Abs(q.x), Mathf.Abs(q.y)) - half + new Vector2(radius, radius);
        return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - radius;
    }

    // Отрезок толщиной 2 * r со скруглёнными концами
    public static float Segment(Vector2 p, Vector2 a, Vector2 b, float r)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
        return Vector2.Distance(p, a + ab * t) - r;
    }

    public static Vector2 Rotate(Vector2 v, float radians)
    {
        float cos = Mathf.Cos(radians), sin = Mathf.Sin(radians);
        return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
    }

    #endregion

    #region Утилиты

    public static Color Rgb(byte r, byte g, byte b)
    {
        return new Color32(r, g, b, 255);
    }

    public static float Hash(int x, int y)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777216f;
        }
    }

    public static float Fbm(float x, float y, int octaves)
    {
        float sum = 0f, amp = 1f, freq = 1f, total = 0f;
        for (int i = 0; i < octaves; i++)
        {
            sum += Mathf.PerlinNoise(x * freq + 1000f, y * freq + 1000f) * amp;
            total += amp;
            amp *= 0.5f;
            freq *= 2f;
        }
        return sum / total;
    }

    // Импортирует PNG как спрайт с нужным масштабом и точкой опоры (pivot: 0..1)
    public static Sprite ImportSprite(string path, float ppu, Vector2 pivot)
    {
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = ppu;
        importer.filterMode = FilterMode.Bilinear;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.maxTextureSize = 4096;

        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.Custom;
        settings.spritePivot = pivot;
        importer.SetTextureSettings(settings);

        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    #endregion
}

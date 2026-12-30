using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>창고 경기장의 바닥 그림, 벽화, 요철, 전광판 글자를 코드로 그려 PNG로 저장한다. 외부 이미지는 쓰지 않는다.</summary>
public static class ArenaTexturePainter
{
    private static readonly Color Field = new Color(0.045f, 0.36f, 0.33f);
    private static readonly Color FieldLight = new Color(0.06f, 0.43f, 0.38f);
    private static readonly Color RunOff = new Color(0.075f, 0.10f, 0.22f);
    private static readonly Color Blue = new Color(0.10f, 0.30f, 0.86f);
    private static readonly Color Red = new Color(0.90f, 0.20f, 0.17f);
    private static readonly Color Ivory = new Color(0.90f, 0.90f, 0.86f);

    /// <summary>알파는 광택이다. 가로 72m, 세로 36m를 덮는다.</summary>
    public static Texture2D Court(string path)
    {
        return Paint(path, 4096, 2048, false, (u, v) =>
        {
            float x = (u - 0.5f) * 72f, z = (v - 0.5f) * 36f, edge = 0.02f;
            float side = Mathf.Abs(x), lateral = Mathf.Abs(z);
            Color team = x < 0f ? Blue : Red;

            Color outside = RunOff;
            float chevron = Mathf.Repeat(side + lateral * 0.6f, 3f) - 1.5f;
            outside = Color.Lerp(outside, team * 0.75f, Step(0.55f - Mathf.Abs(chevron), edge) * Step(side - 30f, edge));

            float band = Mathf.Repeat(side, 10f) - 5f;
            Color inside = Color.Lerp(FieldLight, Field, Step(band, edge));
            float box = Mathf.Max(0f, lateral - WarehouseArenaLayout.GoalHalfWidth);
            float toGoal = Mathf.Sqrt(box * box + (30f - side) * (30f - side));
            inside = Color.Lerp(inside, team * 0.82f, Step(WarehouseArenaLayout.PenaltyRadius - toGoal, edge));
            float radius = Mathf.Sqrt(x * x + z * z);
            inside = Color.Lerp(inside, RunOff, Step(WarehouseArenaLayout.CenterRadius - radius, edge));
            inside = Color.Lerp(inside, x < 0f ? Blue : Red, CenterMark(x, z, radius, edge));

            float playing = Step(30f - side, edge) * Step(17.4f - lateral, edge);
            Color color = Color.Lerp(outside, inside, playing);
            float wear = Fbm(x * 0.35f, z * 0.35f), scuff = Fbm(x * 2.3f + 40f, z * 0.6f);
            color *= 0.94f + 0.12f * wear;
            color.a = Mathf.Clamp01(0.90f - 0.16f * wear - 0.18f * Mathf.Max(0f, scuff - 0.55f) * 2f);
            return color;
        }, true);
    }

    /// <summary>골대 뒤 벽 전체를 덮는 벽화. 골대 위에서 팀 색 빛살과 고리가 퍼진다.</summary>
    public static Texture2D Mural(string path, bool blue)
    {
        Color main = blue ? new Color(0.09f, 0.27f, 0.80f) : new Color(0.84f, 0.16f, 0.15f);
        Color light = blue ? new Color(0.16f, 0.42f, 0.95f) : new Color(0.96f, 0.30f, 0.22f);
        Color dark = blue ? new Color(0.05f, 0.09f, 0.32f) : new Color(0.33f, 0.05f, 0.13f);
        Color accent = blue ? new Color(0.22f, 0.80f, 0.92f) : new Color(1f, 0.66f, 0.18f);
        return Paint(path, 4096, 1024, false, (u, v) =>
        {
            const float edge = 0.014f;
            float x = (u - 0.5f) * 50.5f, y = v * 11.6f - 2.2f;
            float radius = Mathf.Sqrt(x * x + y * y);
            float angle = Mathf.Atan2(y, x) * Mathf.Rad2Deg;

            float ray = Mathf.Abs(Mathf.Repeat(angle + 7.5f, 15f) - 7.5f) - 3.75f;
            Color color = Color.Lerp(main, light, Step(-ray * Mathf.Deg2Rad * radius, edge));

            // 바깥으로 갈수록 커지는 망점이 팀 색을 어두운 색으로 넘긴다.
            float grow = Mathf.Clamp01((radius - 11f) / 13f);
            float dotX = Mathf.Repeat(x + (Mathf.FloorToInt(y / 0.42f) % 2 == 0 ? 0.21f : 0f), 0.42f) - 0.21f;
            float dotY = Mathf.Repeat(y, 0.42f) - 0.21f;
            color = Color.Lerp(color, dark, Step(grow * 0.32f - Mathf.Sqrt(dotX * dotX + dotY * dotY), edge));

            color = Color.Lerp(color, dark, Step(5.4f - radius, edge));
            color = Color.Lerp(color, Ivory, Step(0.42f - Mathf.Abs(radius - 5.9f), edge));
            color = Color.Lerp(color, accent, Step(0.14f - Mathf.Abs(radius - 6.75f), edge));
            float dash = Mathf.Repeat(angle, 12f) < 8f ? 1f : 0f;
            color = Color.Lerp(color, Ivory, dash * Step(0.10f - Mathf.Abs(radius - 9.2f), edge));

            float slash = Mathf.Abs(x) - y * 0.6f;
            color = Color.Lerp(color, accent, Step(0.55f - Mathf.Abs(slash - 15.2f), edge));
            color = Color.Lerp(color, Ivory, Step(0.16f - Mathf.Abs(slash - 16.4f), edge));
            color *= 0.95f + 0.10f * Fbm(x * 0.8f, y * 0.8f);
            color.a = 1f;
            return color;
        }, true);
    }

    /// <summary>창과 천창 너머로 보이는 맑은 하늘. 가로로 이어 붙일 수 있다.</summary>
    public static Texture2D Sky(string path)
    {
        return Paint(path, 1024, 512, false, (u, v) =>
        {
            float cloud = Mathf.SmoothStep(0f, 1f, (TileFbm(u, v, 5) - 0.47f) * 4.5f);
            return Color.Lerp(new Color(0.20f, 0.52f, 0.93f), new Color(0.93f, 0.97f, 1f), cloud);
        }, false);
    }

    /// <summary>타일링되는 회색 얼룩. 알파는 광택이다.</summary>
    public static Texture2D Plaster(string path, float smoothness)
    {
        return Paint(path, 1024, 1024, false, (u, v) =>
        {
            float cloud = TileFbm(u, v, 4), grain = TileFbm(u, v, 48);
            float value = 0.86f + 0.10f * (cloud - 0.5f) + 0.06f * (grain - 0.5f);
            return new Color(value, value, value, Mathf.Clamp01(smoothness + 0.35f * (cloud - 0.5f)));
        }, true);
    }

    /// <summary>한 칸에 골 4개가 반복되는 골판 요철.</summary>
    public static Texture2D CorrugatedNormal(string path)
    {
        return Normal(path, 256, 256, 1.6f, (u, v) =>
            Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Abs(Mathf.Repeat(u * 4f, 1f) - 0.5f) * 5f - 0.75f)) * 6f);
    }

    public static Texture2D GrainNormal(string path)
    {
        return Normal(path, 512, 512, 1f, (u, v) => TileFbm(u, v, 64) * 2.2f + TileFbm(u, v, 12) * 1.5f);
    }

    /// <summary>전광판 점 하나가 픽셀 하나다. 빨강은 글자, 초록은 배경 무늬.</summary>
    public static Texture2D LedMask(string path)
    {
        const int width = 512, height = 32;
        var pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                // 글자 뒤 화살표는 앞으로 갈수록 밝고 굵어진다.
                float along = (x - 268f) / 200f;
                bool arrow = along >= 0f && along < 1f && Mathf.Repeat(x + Mathf.Abs(y - 15.5f), 25f) < 5f + 11f * along;
                bool edge = y < 2 || y >= height - 2;
                float glow = arrow ? 0.25f + 0.75f * along : edge ? 0.6f : 0f;
                pixels[y * width + x] = new Color(0f, glow, 0f, 1f);
            }
        ArenaLedFont.Write("FUTSAL BRAWL", 24, 6, 3, (x, y) =>
        {
            if (x < width && y < height)
                pixels[y * width + x] = new Color32(255, 0, 0, 255);
        });
        Texture2D texture = Save(path, width, height, pixels, importer =>
        {
            importer.sRGBTexture = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
        });
        return texture;
    }

    private static float CenterMark(float x, float z, float radius, float edge)
    {
        float angle = Mathf.Repeat(Mathf.Atan2(z, x) * Mathf.Rad2Deg, 60f) - 30f;
        float hexagon = radius * Mathf.Cos(angle * Mathf.Deg2Rad);
        return Step(0.32f - Mathf.Abs(hexagon - 3.1f), edge) + Step(1.3f - hexagon, edge);
    }

    private static Texture2D Normal(string path, int width, int height, float strength, Func<float, float, float> heightAt)
    {
        var heights = new float[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                heights[y * width + x] = heightAt((x + 0.5f) / width, (y + 0.5f) / height);
        var pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float dx = heights[y * width + (x + 1) % width] - heights[y * width + (x + width - 1) % width];
                float dy = heights[(y + 1) % height * width + x] - heights[(y + height - 1) % height * width + x];
                Vector3 n = new Vector3(-dx * strength, -dy * strength, 1f).normalized;
                pixels[y * width + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }
        return Save(path, width, height, pixels, importer => importer.textureType = TextureImporterType.NormalMap);
    }

    private static Texture2D Paint(string path, int width, int height, bool linear, Func<float, float, Color> colorAt, bool alpha)
    {
        var pixels = new Color32[width * height];
        System.Threading.Tasks.Parallel.For(0, height, y =>
        {
            for (int x = 0; x < width; x++)
                pixels[y * width + x] = colorAt((x + 0.5f) / width, (y + 0.5f) / height);
        });
        return Save(path, width, height, pixels, importer =>
        {
            importer.sRGBTexture = !linear;
            importer.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            importer.maxTextureSize = Mathf.Max(width, height);
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
        });
    }

    private static Texture2D Save(string path, int width, int height, Color32[] pixels, Action<TextureImporter> configure)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.SetPixels32(pixels);
        File.WriteAllBytes(path, texture.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.anisoLevel = 8;
        importer.wrapMode = TextureWrapMode.Repeat;
        configure(importer);
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static float Step(float distance, float edge)
    {
        return Mathf.Clamp01(distance / edge + 0.5f);
    }

    private static float Fbm(float x, float y)
    {
        float total = 0f, weight = 0.5f;
        for (int i = 0; i < 4; i++, x *= 2.03f, y *= 2.03f, weight *= 0.5f)
            total += weight * Noise(x, y, 1 << 20);
        return total / 0.9375f;
    }

    private static float TileFbm(float u, float v, int cells)
    {
        float total = 0f, weight = 0.5f;
        for (int i = 0; i < 4; i++, cells *= 2, weight *= 0.5f)
            total += weight * Noise(u * cells, v * cells, cells);
        return total / 0.9375f;
    }

    private static float Noise(float x, float y, int period)
    {
        int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
        float fx = x - ix, fy = y - iy;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        return Mathf.Lerp(
            Mathf.Lerp(Hash(ix, iy, period), Hash(ix + 1, iy, period), fx),
            Mathf.Lerp(Hash(ix, iy + 1, period), Hash(ix + 1, iy + 1, period), fx), fy);
    }

    private static float Hash(int x, int y, int period)
    {
        x = (x % period + period) % period;
        y = (y % period + period) % period;
        unchecked
        {
            uint h = (uint)x * 374761393u + (uint)y * 668265263u;
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
        }
    }
}

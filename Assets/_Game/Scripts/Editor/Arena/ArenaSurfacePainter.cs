using System;
using UnityEditor;
using UnityEngine;

/// <summary>재질 하나의 바탕색(알파는 광택)과 요철.</summary>
public readonly struct ArenaSurface
{
    public readonly Texture2D Color, Normal;

    public ArenaSurface(Texture2D color, Texture2D normal)
    {
        Color = color;
        Normal = normal;
    }
}

/// <summary>벽 패널, 콘크리트, 도장 철판, 블록, 코트 표면의 질감. 모두 이어 붙일 수 있고 높이는 미터 단위다.</summary>
public static partial class ArenaTexturePainter
{
    public const float PanelMeters = 2f, ConcreteMeters = 3f, MetalMeters = 1.5f, BlockMeters = 1.6f, CourtDetailMeters = 1f;

    private const int SurfaceSize = 1024;

    /// <summary>골이 진 외벽 패널. 이음매, 나사, 나사 밑으로 흐른 물자국이 있다.</summary>
    public static ArenaSurface Panel(string path)
    {
        return Surface(path, PanelMeters, false, (u, v) =>
        {
            float rib = Mathf.Abs(Mathf.Repeat(u * 8f, 1f) - 0.5f) * 2f;
            float height = 0.022f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.42f, 0.66f, rib));
            height -= 0.005f * Line(u * PanelMeters, 1f, 0.006f);
            height -= 0.006f * Line(v * PanelMeters, 2f, 0.007f);
            return height + 0.004f * Screw(u, v, out _) + 0.0006f * TileFbm(u, v, 24);
        }, (u, v, height) =>
        {
            float screw = Screw(u, v, out float below);
            float valley = 1f - Mathf.Clamp01(height / 0.022f);
            float streak = TileFbm(u, v, 60, 3), cloud = TileFbm(u, v, 5);
            float run = below * Mathf.SmoothStep(0f, 1f, (streak - 0.35f) * 2.5f);
            float value = 0.86f - 0.17f * valley + 0.09f * (cloud - 0.5f) - 0.10f * Mathf.Max(0f, streak - 0.55f) * 2f;
            Color color = Color.Lerp(new Color(value, value, value), new Color(0.50f, 0.40f, 0.32f), run * 0.35f);
            color = Color.Lerp(color, new Color(0.42f, 0.43f, 0.45f), screw);
            color.a = Mathf.Clamp01(0.62f - 0.35f * valley + 0.4f * (cloud - 0.5f) - 0.3f * run);
            return color;
        });
    }

    /// <summary>거푸집 이음매와 구멍, 기포 자국이 있는 노출 콘크리트.</summary>
    public static ArenaSurface Concrete(string path)
    {
        return Surface(path, ConcreteMeters, false, (u, v) =>
        {
            float pore = Mathf.Clamp01((TileFbm(u, v, 90) - 0.66f) * 9f);
            float height = 0.0025f * TileFbm(u, v, 14) - 0.0022f * pore;
            height -= 0.006f * Line(u * ConcreteMeters, 1.5f, 0.008f) + 0.006f * Line(v * ConcreteMeters, 1.5f, 0.008f);
            return height - 0.012f * TieHole(u, v);
        }, (u, v, height) =>
        {
            float cloud = TileFbm(u, v, 3), stain = TileFbm(u + 0.37f, v, 9), grain = TileFbm(u, v, 110);
            float pore = Mathf.Clamp01((TileFbm(u, v, 90) - 0.66f) * 9f);
            float joint = Mathf.Max(Line(u * ConcreteMeters, 1.5f, 0.012f), Line(v * ConcreteMeters, 1.5f, 0.012f));
            float value = 0.80f + 0.26f * (cloud - 0.5f) + 0.14f * (grain - 0.5f) - 0.16f * Mathf.Max(0f, stain - 0.56f) * 3f;
            value *= 1f - 0.30f * pore - 0.40f * joint - 0.55f * TieHole(u, v);
            return new Color(value, value * 0.99f, value * 0.965f, Mathf.Clamp01(0.70f + 0.6f * (cloud - 0.5f) - 0.4f * pore - 0.4f * joint));
        });
    }

    /// <summary>칠한 철판. 붓결과 긁힘, 칠이 벗겨진 자리가 있다.</summary>
    public static ArenaSurface PaintedMetal(string path)
    {
        return Surface(path, MetalMeters, false, (u, v) =>
            0.0010f * TileFbm(u, v, 40) - 0.0009f * Chip(u, v), (u, v, height) =>
        {
            float cloud = TileFbm(u, v, 4), scratch = Mathf.Clamp01((TileFbm(u, v, 5, 160) - 0.68f) * 7f), chip = Chip(u, v);
            float value = 0.88f + 0.20f * (cloud - 0.5f) + 0.22f * scratch;
            Color color = Color.Lerp(new Color(value, value, value), new Color(0.62f, 0.40f, 0.27f), chip * 0.8f);
            color.a = Mathf.Clamp01(0.75f + 0.5f * (cloud - 0.5f) - 0.55f * chip);
            return color;
        });
    }

    /// <summary>벽화 밑에 비치는 칠한 콘크리트 블록. 색은 0.5가 변화 없음이다.</summary>
    public static ArenaSurface PaintedBlock(string path)
    {
        return Surface(path, BlockMeters, true, (u, v) =>
            -0.007f * Mortar(u, v, out _) + 0.0028f * TileFbm(u, v, 70), (u, v, height) =>
        {
            float mortar = Mortar(u, v, out float tone);
            float value = 0.5f + 0.07f * (tone - 0.5f) + 0.10f * (TileFbm(u, v, 60) - 0.5f) - 0.13f * mortar;
            return new Color(value, value, value, 1f);
        });
    }

    /// <summary>가까이에서 보이는 코트 바닥의 고운 알갱이. 색은 0.5가 변화 없음이다.</summary>
    public static ArenaSurface CourtDetail(string path)
    {
        return Surface(path, CourtDetailMeters, true, (u, v) =>
            0.0011f * TileFbm(u, v, 110) + 0.0008f * TileFbm(u, v, 30), (u, v, height) =>
        {
            float grain = TileFbm(u, v, 150), fleck = Noise(u * 210f, v * 210f, 210, 210);
            float value = 0.5f + 0.16f * (grain - 0.5f) + (fleck > 0.93f ? 0.10f : fleck < 0.06f ? -0.09f : 0f);
            return new Color(value, value, value, 1f);
        });
    }

    private static ArenaSurface Surface(string path, float meters, bool linear, Func<float, float, float> heightAt,
        Func<float, float, float, Color> colorAt)
    {
        const int size = SurfaceSize;
        var heights = new float[size * size];
        System.Threading.Tasks.Parallel.For(0, size, y =>
        {
            for (int x = 0; x < size; x++)
                heights[y * size + x] = heightAt((x + 0.5f) / size, (y + 0.5f) / size);
        });

        float slope = size / (2f * meters);
        Texture2D normal = Paint(path + "Normal.png", size, size, true, (u, v) =>
        {
            int x = (int)(u * size), y = (int)(v * size);
            float dx = heights[y * size + (x + 1) % size] - heights[y * size + (x + size - 1) % size];
            float dy = heights[(y + 1) % size * size + x] - heights[(y + size - 1) % size * size + x];
            Vector3 n = new Vector3(-dx * slope, -dy * slope, 1f).normalized;
            return new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
        }, false);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path + "Normal.png");
        importer.textureType = TextureImporterType.NormalMap;
        importer.SaveAndReimport();

        Texture2D color = Paint(path + ".png", size, size, linear,
            (u, v) => colorAt(u, v, heights[(int)(v * size) * size + (int)(u * size)]), !linear);
        return new ArenaSurface(color, normal);
    }

    /// <summary>spacing마다 반복되는 선 위에서 1.</summary>
    private static float Line(float position, float spacing, float halfWidth)
    {
        float distance = Mathf.Abs(Mathf.Repeat(position + spacing * 0.5f, spacing) - spacing * 0.5f);
        return Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(halfWidth * 0.5f, halfWidth, distance));
    }

    private static float Screw(float u, float v, out float below)
    {
        float x = (Mathf.Repeat(u * 4f, 1f) - 0.125f) / 4f * PanelMeters;
        float y = (Mathf.Repeat(v * 2f, 1f) - 0.85f) / 2f * PanelMeters;
        below = Mathf.Abs(x) < 0.02f && y < 0f ? (1f - Mathf.Abs(x) / 0.02f) * Mathf.Clamp01(1f + y / 0.7f) : 0f;
        return Mathf.Clamp01((0.011f - Mathf.Sqrt(x * x + y * y)) / 0.003f);
    }

    private static float TieHole(float u, float v)
    {
        float x = (Mathf.Repeat(u * 4f, 1f) - 0.5f) * 0.25f * ConcreteMeters;
        float y = (Mathf.Repeat(v * 4f, 1f) - 0.5f) * 0.25f * ConcreteMeters;
        return Mathf.Clamp01((0.017f - Mathf.Sqrt(x * x + y * y)) / 0.004f);
    }

    private static float Chip(float u, float v)
    {
        return Mathf.Clamp01((TileFbm(u + 0.21f, v + 0.63f, 11) - 0.70f) * 14f);
    }

    /// <summary>가로 0.4m, 세로 0.2m 블록을 엇갈려 쌓은 줄눈.</summary>
    private static float Mortar(float u, float v, out float tone)
    {
        float row = v * 8f, column = u * 4f + (Mathf.FloorToInt(row) % 2 == 0 ? 0f : 0.5f);
        tone = Hash(Mathf.FloorToInt(column), Mathf.FloorToInt(row), 4, 8);
        return Mathf.Max(Line(column * 0.4f, 0.4f, 0.009f), Line(row * 0.2f, 0.2f, 0.009f));
    }
}

using UnityEngine;

/// <summary>코트 바닥에 남은 신발 자국. 가운데와 골대 앞에 많다.</summary>
public static class ArenaScuffs
{
    private const int Count = 900;

    public static void Draw(Color32[] pixels, int width, int height)
    {
        var random = new System.Random(7);
        float Next(float from, float to) => from + (float)random.NextDouble() * (to - from);
        float perMeter = width / 72f;
        for (int i = 0; i < Count; i++)
        {
            float center = i % 3 == 0 ? 0f : i % 3 == 1 ? -24f : 24f;
            Vector2 p = new Vector2(center + Next(-11f, 11f) * Next(0.2f, 1f), Next(-15f, 15f) * Next(0.2f, 1f));
            float heading = Next(0f, Mathf.PI * 2f), bend = Next(-0.5f, 0.5f), length = Next(0.08f, 0.45f), strength = Next(0.03f, 0.13f);
            int halfWidth = random.Next(1, 4);
            int steps = Mathf.CeilToInt(length * perMeter * 1.5f);
            for (int s = 0; s < steps; s++)
            {
                float t = s / (float)steps;
                heading += bend / steps;
                p += new Vector2(Mathf.Cos(heading), Mathf.Sin(heading)) * (length / steps);
                float fade = strength * Mathf.Sin(t * Mathf.PI);
                int x = Mathf.RoundToInt((p.x + 36f) * perMeter), y = Mathf.RoundToInt((p.y + 18f) * perMeter);
                for (int dy = -halfWidth; dy <= halfWidth; dy++)
                    for (int dx = -halfWidth; dx <= halfWidth; dx++)
                        Darken(pixels, width, height, x + dx, y + dy, fade / (1f + dx * dx + dy * dy));
            }
        }
    }

    private static void Darken(Color32[] pixels, int width, int height, int x, int y, float amount)
    {
        if (x < 0 || y < 0 || x >= width || y >= height)
            return;
        Color color = pixels[y * width + x];
        float gloss = color.a;
        color = Color.Lerp(color, new Color(0.03f, 0.03f, 0.04f), amount);
        color.a = Mathf.Lerp(gloss, 0.35f, amount);
        pixels[y * width + x] = color;
    }
}

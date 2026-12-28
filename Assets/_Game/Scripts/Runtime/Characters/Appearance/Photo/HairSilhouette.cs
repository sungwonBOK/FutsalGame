using System;
using UnityEngine;

/// <summary>정면에서 본 머리카락 자리를 머리 뼈 기준 1cm 칸으로 나눈 그림. 얼굴 크기나 기울기와 상관없이 비교할 수 있다.</summary>
public static class HairSilhouette
{
    public const int Columns = 32, Rows = 40, CellCount = Columns * Rows;
    private const float Cell = .01f, Left = -.16f, Bottom = -.12f, Depth = .05f;
    private const int SamplesPerSide = 3;

    /// <param name="isHair">사진 위치가 머리카락인지.</param>
    /// <returns>칸마다 머리카락이 차지하는 비율(0~255). 좌우를 평균한다.</returns>
    public static byte[] Read(PhotoAlignment alignment, Func<Vector2, bool> isHair)
    {
        var filled = new float[CellCount];
        for (int row = 0; row < Rows; row++)
            for (int column = 0; column < Columns; column++)
                for (int i = 0; i < SamplesPerSide * SamplesPerSide; i++)
                {
                    float x = Left + (column + (i % SamplesPerSide + .5f) / SamplesPerSide) * Cell;
                    float y = Bottom + (row + (i / SamplesPerSide + .5f) / SamplesPerSide) * Cell;
                    if (isHair(PhotoFaceFit.ToPhoto(alignment.Invert(new Vector3(x, y, Depth)))))
                        filled[row * Columns + column] += 1f / (SamplesPerSide * SamplesPerSide);
                }

        var even = new byte[CellCount];
        for (int i = 0; i < CellCount; i++)
        {
            int opposite = i / Columns * Columns + (Columns - 1 - i % Columns);
            even[i] = (byte)Mathf.RoundToInt((filled[i] + filled[opposite]) * .5f * 255f);
        }
        return even;
    }

    /// <summary>두 그림이 겹치는 넓이를 합친 넓이로 나눈 값(0~1).</summary>
    public static float Overlap(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b)
    {
        int both = 0, either = 0;
        for (int i = 0; i < CellCount; i++)
        {
            both += Math.Min(a[i], b[i]);
            either += Math.Max(a[i], b[i]);
        }
        return either == 0 ? 1f : both / (float)either;
    }

    /// <summary>머리카락이 차지하는 넓이(칸).</summary>
    public static float Area(ReadOnlySpan<byte> silhouette)
    {
        int sum = 0;
        foreach (byte value in silhouette) sum += value;
        return sum / 255f;
    }
}

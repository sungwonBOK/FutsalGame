using System;
using UnityEngine;

/// <summary>두 좌표로 나눈 칸마다 표면의 가장 먼 값을 적어 두고, 사이를 이어 읽는 표.</summary>
public sealed class SurfaceMap
{
    private readonly int columns, rows;
    private readonly float left, right, bottom, top;
    private readonly bool wraps;
    private float[] values;

    /// <param name="wraps">가로 좌표가 각도처럼 한 바퀴 돌아 이어지는지.</param>
    public SurfaceMap(int columns, int rows, float left, float right, float bottom, float top, bool wraps)
    {
        this.columns = columns;
        this.rows = rows;
        this.left = left;
        this.right = right;
        this.bottom = bottom;
        this.top = top;
        this.wraps = wraps;
        values = new float[columns * rows];
        Array.Fill(values, float.NegativeInfinity);
    }

    public void Raise(float x, float y, float value)
    {
        int cell = Mathf.Clamp((int)((y - bottom) / (top - bottom) * rows), 0, rows - 1) * columns
            + Mathf.Clamp((int)((x - left) / (right - left) * columns), 0, columns - 1);
        values[cell] = Mathf.Max(values[cell], value);
    }

    public float Read(float x, float y)
    {
        float column = (x - left) / (right - left) * columns - .5f;
        float row = Mathf.Clamp((y - bottom) / (top - bottom) * rows - .5f, 0f, rows - 1.001f);
        if (!wraps)
            column = Mathf.Clamp(column, 0f, columns - 1.001f);
        int i = Mathf.FloorToInt(column), j = (int)row;
        float u = column - i, v = row - j;
        return Mathf.Lerp(Mathf.Lerp(At(i, j), At(i + 1, j), u), Mathf.Lerp(At(i, j + 1), At(i + 1, j + 1), u), v);
    }

    /// <summary>표면이 지나가지 않은 칸을 이웃 값으로 채운다.</summary>
    public void FillGaps()
    {
        for (int pass = 0; pass < columns; pass++)
        {
            bool missing = false;
            var next = (float[])values.Clone();
            for (int cell = 0; cell < values.Length; cell++)
            {
                if (!float.IsNegativeInfinity(values[cell]))
                    continue;
                int row = cell / columns, column = cell % columns, count = 0;
                float sum = 0f;
                for (int j = Mathf.Max(0, row - 1); j <= Mathf.Min(rows - 1, row + 1); j++)
                    for (int i = column - 1; i <= column + 1; i++)
                    {
                        if (!wraps && (i < 0 || i >= columns) || float.IsNegativeInfinity(At(i, j)))
                            continue;
                        sum += At(i, j);
                        count++;
                    }
                if (count > 0) next[cell] = sum / count;
                else missing = true;
            }
            values = next;
            if (!missing)
                return;
        }
    }

    private float At(int column, int row) => values[row * columns + (column + columns) % columns];
}

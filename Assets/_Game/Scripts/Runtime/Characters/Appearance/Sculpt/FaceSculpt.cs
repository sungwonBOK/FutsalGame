using System;
using UnityEngine;

/// <summary>조절점마다 얼마나 끌었는지 담는 값. 점 하나가 3바이트이며, 저장할 때는 움직인 점만 쓴다.</summary>
public sealed class FaceSculpt
{
    public static int MaxEncodedLength => 1 + MaskLength(FaceSculptLayout.Count) + FaceSculptLayout.Count * 3;

    /// <summary>끝까지 끈 거리(127)가 축마다 반올림되면서 늘어날 수 있는 만큼까지 허용한다.</summary>
    private const float MaxSteps = 128f;

    private readonly sbyte[] values = new sbyte[FaceSculptLayout.Count * 3];

    public bool IsNeutral => Array.TrueForAll(values, value => value == 0);

    public void CopyFrom(FaceSculpt other) => Array.Copy(other.values, values, values.Length);

    public void Clear() => Array.Clear(values, 0, values.Length);

    public bool SameAs(FaceSculpt other) => values.AsSpan().SequenceEqual(other.values);

    /// <summary>머리 뼈 기준 이동 거리(m).</summary>
    public Vector3 GetOffset(int point)
    {
        float unit = FaceSculptLayout.Limit(FaceSculptLayout.Layer(point)) / 127f;
        int i = point * 3;
        return new Vector3(values[i], values[i + 1], values[i + 2]) * unit;
    }

    public void SetOffset(int point, Vector3 offset)
    {
        float limit = FaceSculptLayout.Limit(FaceSculptLayout.Layer(point));
        offset = Vector3.ClampMagnitude(offset, limit) * (127f / limit);
        for (int axis = 0; axis < 3; axis++)
            values[point * 3 + axis] = (sbyte)Mathf.RoundToInt(offset[axis]);
    }

    /// <summary>점 개수, 움직인 점 표시(비트), 움직인 점의 값 순서로 쓴다.</summary>
    public byte[] Encode()
    {
        int count = FaceSculptLayout.Count, mask = MaskLength(count), length = 1 + mask;
        var data = new byte[MaxEncodedLength];
        data[0] = (byte)count;
        for (int point = 0; point < count; point++)
        {
            int i = point * 3;
            if (values[i] == 0 && values[i + 1] == 0 && values[i + 2] == 0)
                continue;
            data[1 + point / 8] |= (byte)(1 << (point % 8));
            for (int axis = 0; axis < 3; axis++)
                data[length++] = (byte)values[i + axis];
        }
        Array.Resize(ref data, length);
        return data;
    }

    /// <summary>다른 플레이어가 보낸 값일 수 있으므로 길이가 정확히 맞고 범위 안인 값만 받아들인다.</summary>
    public bool TryRead(ReadOnlySpan<byte> data)
    {
        Clear();
        if (data.Length == 0)
            return true;
        int count = data[0], next = 1 + MaskLength(count);
        if (count > FaceSculptLayout.Count || next > data.Length)
            return false;

        for (int point = 0; point < count; point++)
        {
            if ((data[1 + point / 8] & (1 << (point % 8))) == 0)
                continue;
            if (next + 3 > data.Length)
                return false;
            var steps = new Vector3((sbyte)data[next], (sbyte)data[next + 1], (sbyte)data[next + 2]);
            steps = Vector3.ClampMagnitude(steps, MaxSteps);
            for (int axis = 0; axis < 3; axis++)
                values[point * 3 + axis] = (sbyte)steps[axis];
            next += 3;
        }
        return next == data.Length;
    }

    public void AddTo(ref HashCode hash)
    {
        foreach (sbyte value in values) hash.Add(value);
    }

    private static int MaskLength(int count) => (count + 7) / 8;
}

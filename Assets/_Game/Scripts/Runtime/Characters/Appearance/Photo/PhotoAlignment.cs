using UnityEngine;

/// <summary>한 점 묶음을 다른 묶음에 가장 가깝게 겹치는 회전·크기·이동.</summary>
public readonly struct PhotoAlignment
{
    private readonly Quaternion rotation;
    private readonly float scale;
    private readonly Vector3 from, to;

    private PhotoAlignment(Quaternion rotation, float scale, Vector3 from, Vector3 to)
    {
        this.rotation = rotation;
        this.scale = scale;
        this.from = from;
        this.to = to;
    }

    /// <summary>원본을 대상에 겹칠 때 돌린 각도. 사진을 맞췄다면 고개를 돌린 정도다.</summary>
    public Quaternion Rotation => rotation;

    public Vector3 Apply(Vector3 point) => rotation * (point - from) * scale + to;
    public Vector3 Invert(Vector3 point) => Quaternion.Inverse(rotation) * (point - to) / scale + from;

    /// <summary>Horn의 방법. 대응점의 가중 제곱 오차가 가장 작은 회전을 4x4 행렬의 가장 큰 고유벡터로 구한다.</summary>
    public static PhotoAlignment Between(Vector3[] source, Vector3[] target, float[] weights)
    {
        Vector3 from = Vector3.zero, to = Vector3.zero;
        float total = 0f;
        for (int i = 0; i < source.Length; i++)
        {
            from += source[i] * weights[i];
            to += target[i] * weights[i];
            total += weights[i];
        }
        from /= total;
        to /= total;

        var s = new double[3, 3];
        double sourceSize = 0, targetSize = 0;
        for (int i = 0; i < source.Length; i++)
        {
            Vector3 a = source[i] - from, b = target[i] - to;
            for (int row = 0; row < 3; row++)
                for (int column = 0; column < 3; column++)
                    s[row, column] += weights[i] * (double)a[row] * b[column];
            sourceSize += weights[i] * a.sqrMagnitude;
            targetSize += weights[i] * b.sqrMagnitude;
        }

        var n = new double[4, 4]
        {
            { s[0, 0] + s[1, 1] + s[2, 2], s[1, 2] - s[2, 1], s[2, 0] - s[0, 2], s[0, 1] - s[1, 0] },
            { s[1, 2] - s[2, 1], s[0, 0] - s[1, 1] - s[2, 2], s[0, 1] + s[1, 0], s[2, 0] + s[0, 2] },
            { s[2, 0] - s[0, 2], s[0, 1] + s[1, 0], s[1, 1] - s[0, 0] - s[2, 2], s[1, 2] + s[2, 1] },
            { s[0, 1] - s[1, 0], s[2, 0] + s[0, 2], s[1, 2] + s[2, 1], s[2, 2] - s[0, 0] - s[1, 1] }
        };
        // 고유값을 모두 양수로 밀어 가장 큰 것이 반복 곱셈에서 이기게 한다.
        double shift = 2 * System.Math.Sqrt(sourceSize * targetSize);
        var q = new double[] { 1, .1, .1, .1 };
        for (int step = 0; step < 300; step++)
        {
            var next = new double[4];
            double length = 0;
            for (int row = 0; row < 4; row++)
            {
                next[row] = shift * q[row];
                for (int column = 0; column < 4; column++)
                    next[row] += n[row, column] * q[column];
                length += next[row] * next[row];
            }
            length = System.Math.Sqrt(length);
            for (int row = 0; row < 4; row++)
                q[row] = next[row] / length;
        }
        var rotation = new Quaternion((float)q[1], (float)q[2], (float)q[3], (float)q[0]);
        return new PhotoAlignment(rotation, (float)System.Math.Sqrt(targetSize / sourceSize), from, to);
    }
}

using UnityEngine;

/// <summary>얼굴의 한 곳을 잡아 끄는 동작 하나. 잡은 자리가 끈 만큼 따라오도록 주변 조절점에 이동을 나눈다.</summary>
public sealed class FaceSculptPull
{
    /// <summary>잡은 자리를 이보다 약하게 움직이는 층은 조절점이 부족한 곳이라 더 넓은 층을 쓴다.</summary>
    private const float MinCoverage = .1f;

    private readonly FaceSculpt start = new FaceSculpt();
    private readonly float[] shares = new float[FaceSculptLayout.Count];
    private readonly bool symmetric;

    /// <summary>실제로 움직이는 층. 세밀한 점이 없는 볼이나 뒤통수에서는 고른 것보다 넓을 수 있다.</summary>
    public FaceSculptLayer Layer { get; }

    /// <param name="grabbed">변형 전 얼굴에서 잡은 위치(머리 뼈 기준).</param>
    public FaceSculptPull(FaceSculpt current, Vector3 grabbed, FaceSculptLayer layer, bool symmetric)
    {
        start.CopyFrom(current);
        this.symmetric = symmetric;
        float coverage = Coverage(grabbed, layer);
        while (coverage < MinCoverage && layer > FaceSculptLayer.Large)
            coverage = Coverage(grabbed, --layer);
        Layer = layer;

        // 대칭이면 반대편에서 끈 힘도 잡은 자리에 더해지므로 그만큼 줄인다.
        var opposite = new Vector3(-grabbed.x, grabbed.y, grabbed.z);
        float overlap = 0f;
        for (int i = 0; i < shares.Length; i++)
        {
            if (FaceSculptLayout.Layer(i) != layer)
                continue;
            shares[i] = FaceSculptLayout.Weight(i, grabbed);
            if (symmetric)
                overlap += shares[i] * FaceSculptLayout.Weight(i, opposite);
        }
        float total = Mathf.Max(coverage + overlap, MinCoverage);
        for (int i = 0; i < shares.Length; i++)
            shares[i] /= total;
    }

    /// <param name="offset">잡은 순간부터 끈 전체 거리(머리 뼈 기준). 매번 처음 모양에서 다시 계산한다.</param>
    public void Apply(FaceSculpt target, Vector3 offset)
    {
        var mirrored = new Vector3(-offset.x, offset.y, offset.z);
        for (int i = 0; i < shares.Length; i++)
        {
            Vector3 change = offset * shares[i];
            if (symmetric)
                change += mirrored * shares[FaceSculptLayout.Mirror(i)];
            target.SetOffset(i, start.GetOffset(i) + change);
        }
    }

    private static float Coverage(Vector3 position, FaceSculptLayer layer)
    {
        float sum = 0f;
        for (int i = 0; i < FaceSculptLayout.Count; i++)
        {
            if (FaceSculptLayout.Layer(i) != layer)
                continue;
            float weight = FaceSculptLayout.Weight(i, position);
            sum += weight * weight;
        }
        return sum;
    }
}

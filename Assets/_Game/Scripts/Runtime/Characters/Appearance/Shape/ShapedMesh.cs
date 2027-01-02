using System;
using UnityEngine;

/// <summary>
/// 한 캐릭터가 가진 메시 하나. 조절값으로 바뀐 모양과 손으로 빚은 모양을 차례로 입히고 법선을 다시 잇는다.
/// 모양이 바뀌지 않는 메시는 원본을 그대로 쓴다.
/// </summary>
public sealed class ShapedMesh : IDisposable
{
    private readonly SkinnedMeshRenderer renderer;
    private readonly AppearanceMorphs.Follower follower;
    private readonly FaceSculptSurface surface;
    private readonly Vector3[] rest, restNormals, moved, normals, joined;
    private readonly int[] triangles;
    private Mesh copy;

    public Mesh Source { get; }
    public AppearanceMorphs.Follower Follower => follower;
    /// <summary>손으로 빚는 얼굴을 따르는지.</summary>
    public bool Sculpts => surface != null;
    /// <summary>원본 정점과 마지막으로 보여준 정점(메시 좌표).</summary>
    public Vector3[] Rest => rest;
    public Vector3[] Moved => moved;

    /// <param name="follower">조절값을 따르지 않는 메시는 null.</param>
    /// <param name="surface">손으로 빚는 얼굴을 따르지 않는 메시는 null.</param>
    public ShapedMesh(SkinnedMeshRenderer renderer, AppearanceMorphs.Follower follower, FaceSculptSurface surface)
    {
        this.renderer = renderer;
        this.follower = follower;
        this.surface = surface;
        Source = renderer.sharedMesh;
        rest = Source.vertices;
        restNormals = Source.normals;
        moved = (Vector3[])rest.Clone();
        normals = new Vector3[rest.Length];
        triangles = Source.triangles;
        joined = new Vector3[follower != null ? follower.WeldCount : 0];
        if (follower != null && follower.VertexCount != rest.Length)
            throw new InvalidOperationException(renderer.name + " 메시와 변형 자료의 정점 수가 다릅니다. Build Assets를 다시 실행하세요.");
    }

    /// <param name="shift">기준점의 이동. 모양을 바꾸는 조절값이 모두 0이면 null.</param>
    public void Show(Vector3[] shift, FaceSculpt sculpt)
    {
        bool sculpted = surface != null && !sculpt.IsNeutral;
        if (follower == null || (shift == null && !sculpted))
        {
            Array.Copy(rest, moved, rest.Length);
            renderer.sharedMesh = Source;
            return;
        }

        if (shift != null) follower.Move(shift, rest, moved);
        else Array.Copy(rest, moved, rest.Length);
        if (sculpted)
            surface.Deform(sculpt, moved);
        Smooth();

        if (copy == null)
        {
            copy = UnityEngine.Object.Instantiate(Source);
            copy.hideFlags = HideFlags.HideAndDontSave;
            copy.MarkDynamic();
        }
        copy.vertices = moved;
        copy.normals = normals;
        renderer.sharedMesh = copy;
    }

    /// <summary>같은 자리에서 갈라진 정점들이 같은 법선을 갖게 삼각형의 법선을 넓이만큼 모은다.</summary>
    private void Smooth()
    {
        Array.Clear(joined, 0, joined.Length);
        int[] weld = follower.Weld;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
            Vector3 face = Vector3.Cross(moved[b] - moved[a], moved[c] - moved[a]);
            joined[weld[a]] += face;
            joined[weld[b]] += face;
            joined[weld[c]] += face;
        }
        for (int i = 0; i < normals.Length; i++)
        {
            Vector3 sum = joined[weld[i]];
            // 작은 삼각형은 합이 아주 작다. Vector3.normalized는 그런 값을 0으로 만들므로 직접 나눈다.
            float length = Mathf.Sqrt(sum.sqrMagnitude);
            normals[i] = length > 1e-12f ? sum / length : restNormals[i];
        }
    }

    public void Dispose()
    {
        if (copy == null)
            return;
        if (Application.isPlaying) UnityEngine.Object.Destroy(copy);
        else UnityEngine.Object.DestroyImmediate(copy);
        copy = null;
    }
}

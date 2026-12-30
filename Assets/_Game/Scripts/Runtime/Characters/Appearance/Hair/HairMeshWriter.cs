using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>완성된 털 메시와, 정점마다 얼굴 변형을 따라갈 피부 자리.</summary>
public sealed class HairMeshData
{
    public Mesh Mesh;
    /// <summary>정점이 뿌리내린 피부 위치(머리 뼈 기준). 얼굴을 빚으면 이 자리와 함께 움직인다.</summary>
    public Vector3[] Anchors;
    public int[] SkinVertices;
}

/// <summary>
/// 가닥을 카드(납작한 띠)나 관으로 바꿔 한 메시에 모은다. 탄젠트에는 가닥 방향을,
/// UV의 정수 자리에는 가닥마다 다른 색(u)과 안쪽일수록 어두운 정도(v)를 담는다.
/// </summary>
public sealed class HairMeshWriter
{
    private const int TextureColumns = 8;
    private const int Shades = 8, Depths = 4;

    private readonly List<Vector3> vertices = new List<Vector3>(), normals = new List<Vector3>(), anchors = new List<Vector3>();
    private readonly List<Vector4> tangents = new List<Vector4>();
    private readonly List<Vector2> uv = new List<Vector2>();
    private readonly List<int> triangles = new List<int>(), skinVertices = new List<int>();

    /// <param name="layer">0 두피 쪽 ~ 1 바깥쪽.</param>
    /// <param name="centre">법선이 부드럽게 퍼져 나가는 중심. 없으면 머리 중심이다.</param>
    /// <param name="solid">가닥 끝까지 쓰지 않고 자를 위치(0~1). 뭉툭한 끝을 만든다.</param>
    public void Card(List<Vector3> path, float width, HairRoot root, float layer, System.Random random,
        Vector3? centre = null, float solid = .985f)
    {
        Vector3 middle = centre ?? HairScalp.Centre;
        // 안쪽은 촘촘한 칸, 바깥쪽은 성긴 칸을 써서 겉이 부드럽게 흩어진다.
        int column = Mathf.Clamp(1 + (int)(layer * 4.2f + (float)random.NextDouble() * 2.4f), 1, TextureColumns - 1);
        int depth = Mathf.Clamp((int)(layer * Depths), 0, Depths - 1), shade = random.Next(Shades);
        bool mirrored = random.Next(2) == 0;
        float left = (column + .02f) / TextureColumns + shade, right = (column + .98f) / TextureColumns + shade;
        if (mirrored) (left, right) = (right, left);
        var loose = new Vector3((float)random.NextDouble() - .5f, (float)random.NextDouble() - .5f, (float)random.NextDouble() - .5f);
        Vector3 before = Vector3.zero;
        int first = vertices.Count;
        for (int i = 0; i < path.Count; i++)
        {
            Vector3 along = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
            Vector3 away = (path[i] - middle).normalized;
            Vector3 side = Vector3.Cross(along, away + loose * .9f).normalized;
            if (side.sqrMagnitude < .5f) side = Vector3.Cross(along, loose).normalized;
            if (Vector3.Dot(side, before) < 0f) side = -side;
            before = side;
            Vector3 face = Vector3.Cross(side, along);
            if (Vector3.Dot(face, away) < 0f) face = -face;
            Vector3 normal = (away * .62f + face * .38f).normalized;
            float share = i / (path.Count - 1f), half = width * .5f * Mathf.Lerp(1f, .72f, share);
            Vertex(path[i] - side * half, normal, along, new Vector2(left, share * solid + .005f + depth), root);
            Vertex(path[i] + side * half, normal, along, new Vector2(right, share * solid + .005f + depth), root);
            if (i == 0)
                continue;
            int at = first + i * 2;
            Quad(at - 2, at - 1, at, at + 1);
        }
    }

    public void Tube(List<Vector3> path, float radius, HairStrandKind kind, HairRoot root, int shade)
    {
        const int sides = 6;
        int first = vertices.Count;
        for (int i = 0; i < path.Count; i++)
        {
            Vector3 along = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
            Vector3 a = Vector3.Cross(along, Mathf.Abs(along.x) < .9f ? Vector3.right : Vector3.up).normalized, b = Vector3.Cross(along, a);
            float share = i / (path.Count - 1f), taper = Mathf.Min(1f, (1f - share) * 7f + .25f);
            for (int k = 0; k <= sides; k++)
            {
                float turn = k * Mathf.PI * 2f / sides;
                // 땋은 결은 마디마다 부풀고, 꼬은 결은 나선으로 부푼다.
                float bump = kind == HairStrandKind.Braid ? 1f + .20f * Mathf.Cos(i * Mathf.PI) * Mathf.Cos(turn * 2f) + .10f * Mathf.Cos(i * Mathf.PI)
                    : kind == HairStrandKind.Twist ? 1f + .24f * Mathf.Cos(turn * 2f + i * 1.1f)
                    : 1f + .09f * Mathf.Sin(i * 2.4f + shade);
                Vector3 outward = a * Mathf.Cos(turn) + b * Mathf.Sin(turn);
                Vector3 lean = kind == HairStrandKind.Loc ? along : (along + (Mathf.Repeat(i, 2f) < 1f ? 1f : -1f) * .7f * Vector3.Cross(along, outward)).normalized;
                Vertex(path[i] + outward * (radius * taper * bump), outward, lean,
                    new Vector2((k / (float)sides * .92f + .04f) / TextureColumns + shade, share * .97f + .01f + Depths - 1), root);
                if (i == 0 || k == 0)
                    continue;
                int at = first + i * (sides + 1) + k;
                Quad(at - sides - 2, at - sides - 1, at - 1, at);
            }
        }
    }

    /// <summary>두피를 offset만큼 띄운 불투명한 껍질.</summary>
    public void Shell(List<HairRoot> corners, List<int> indices, Func<HairRoot, Vector3> offset, Func<Vector3, Vector3> comb, Func<HairRoot, float> density)
    {
        int first = vertices.Count;
        foreach (HairRoot corner in corners)
        {
            Vector3 along = Vector3.ProjectOnPlane(comb(corner.Position), corner.Normal).normalized;
            Vector3 position = corner.Position + offset(corner);
            // 셰이더가 v의 정수 자리 4를 보고 껍질로 그리며, 소수 자리는 털이 덮은 정도다. 경계로 갈수록 성기다.
            float cover = Mathf.InverseLerp(.50f, .82f, corner.Place.x) * density(corner);
            Vertex(position, corner.Normal, along, new Vector2(.5f / TextureColumns, Depths + .01f + .98f * cover), corner);
        }
        foreach (int index in indices)
            triangles.Add(first + index);
    }

    public HairMeshData Finish(string name)
    {
        var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
        if (vertices.Count > 65000)
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetTangents(tangents);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return new HairMeshData { Mesh = mesh, Anchors = anchors.ToArray(), SkinVertices = skinVertices.ToArray() };
    }

    private void Vertex(Vector3 position, Vector3 normal, Vector3 along, Vector2 texture, in HairRoot root)
    {
        vertices.Add(position);
        normals.Add(normal);
        tangents.Add(new Vector4(along.x, along.y, along.z, 1f));
        uv.Add(texture);
        anchors.Add(root.Position);
        skinVertices.Add(root.SkinVertex);
    }

    private void Quad(int a, int b, int c, int d)
    {
        triangles.Add(a);
        triangles.Add(b);
        triangles.Add(c);
        triangles.Add(b);
        triangles.Add(d);
        triangles.Add(c);
    }
}

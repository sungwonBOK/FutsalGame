using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>털 한 가닥이 나는 자리. 위치와 법선은 머리 뼈 기준이다.</summary>
public struct HairRoot
{
    public Vector3 Position, Normal;
    /// <summary>머리: 경계까지 거리, 옆머리 높이, 이마선에서의 거리, 정수리에서의 거리. 수염: 전체, 콧수염, 턱, 턱끝.</summary>
    public Vector4 Place;
    /// <summary>이 자리의 피부 정점. 수염이 턱 뼈를 따라가게 하는 데 쓴다.</summary>
    public int SkinVertex;
}

/// <summary>모델의 피부에서 털이 날 자리와, 가닥이 뚫고 들어가면 안 되는 표면을 읽어 둔다.</summary>
public sealed class HairScalp
{
    public static readonly Vector3 Centre = new Vector3(0f, .065f, .012f);
    private const float NeckTop = 0f, NeckBottom = -.34f, NeckZ = -.02f, ShoulderReach = .27f;
    // 셔츠 깃과 어깨 위로 지나가게 두는 여유.
    private const float ShirtTop = -.085f, ShirtThickness = .013f;

    private readonly struct Triangle
    {
        public readonly int A, B, C;
        public readonly float Area;

        public Triangle(int a, int b, int c, float area)
        {
            A = a;
            B = b;
            C = c;
            Area = area;
        }
    }

    private readonly Vector3[] vertices, normals;
    private readonly Vector4[] scalpPlaces, beardPlaces;
    private readonly List<Triangle> scalp = new List<Triangle>(), beard = new List<Triangle>();
    private readonly SurfaceMap skull = new SurfaceMap(96, 64, -Mathf.PI, Mathf.PI, -Mathf.PI / 2f, Mathf.PI / 2f, wraps: true);
    private readonly SurfaceMap neck = new SurfaceMap(72, 48, -Mathf.PI, Mathf.PI, NeckBottom, .03f, wraps: true);
    private readonly SurfaceMap shoulders = new SurfaceMap(72, 56, -ShoulderReach, ShoulderReach, -.24f, .20f, wraps: false);

    /// <param name="shirt">피부가 가려진 어깨 대신 머리카락을 받쳐 줄 셔츠 메시(피부와 같은 좌표). 없으면 null.</param>
    public HairScalp(Mesh skin, string[] parts, Matrix4x4 toHead, AppearanceAssets assets, Mesh shirt)
    {
        vertices = Array.ConvertAll(skin.vertices, vertex => toHead.MultiplyPoint3x4(vertex));
        normals = Array.ConvertAll(skin.normals, normal => toHead.MultiplyVector(normal).normalized);
        Vector2[] uv = skin.uv;
        scalpPlaces = new Vector4[vertices.Length];
        beardPlaces = new Vector4[vertices.Length];
        for (int part = 0; part < parts.Length; part++)
        {
            bool face = parts[part] == "Face";
            int[] indices = skin.GetTriangles(part);
            if (face)
                foreach (int index in indices)
                {
                    scalpPlaces[index] = assets.scalpMap.GetPixelBilinear(uv[index].x, uv[index].y);
                    beardPlaces[index] = assets.beardMap.GetPixelBilinear(uv[index].x, uv[index].y);
                }
            for (int i = 0; i < indices.Length; i += 3)
            {
                int a = indices[i], b = indices[i + 1], c = indices[i + 2];
                float area = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]).magnitude * .5f;
                var triangle = new Triangle(a, b, c, area);
                // 어깨 아래의 몸과 귀에는 머리가 나지 않는다.
                bool upper = vertices[a].y > -.05f;
                if (upper && Mathf.Max(scalpPlaces[a].x, scalpPlaces[b].x, scalpPlaces[c].x) > .5f && !IsEar(a, b, c))
                    scalp.Add(triangle);
                if (face && Mathf.Max(beardPlaces[a].x, beardPlaces[b].x, beardPlaces[c].x) > .1f)
                    beard.Add(triangle);
                Cover(vertices[a], vertices[b], vertices[c]);
            }
        }
        if (shirt != null)
        {
            Vector3[] cloth = Array.ConvertAll(shirt.vertices, vertex => toHead.MultiplyPoint3x4(vertex));
            int[] indices = shirt.triangles;
            for (int i = 0; i < indices.Length; i += 3)
                Cover(cloth[indices[i]], cloth[indices[i + 1]], cloth[indices[i + 2]]);
        }
        skull.FillGaps();
        neck.FillGaps();
        shoulders.FillGaps();
    }

    private bool IsEar(int a, int b, int c)
    {
        Vector3 p = (vertices[a] + vertices[b] + vertices[c]) / 3f;
        return Mathf.Abs(p.x) > .0725f && p.y < .056f && p.z < .025f && p.z > -.03f;
    }

    /// <summary>표면에서 clearance보다 가까우면 밖으로 밀어낸다. 밀었으면 true와 밀어낸 방향을 준다.</summary>
    public bool PushOut(ref Vector3 position, float clearance, out Vector3 outward)
    {
        if (position.y > NeckTop)
        {
            Vector3 from = position - Centre;
            float distance = from.magnitude, room = skull.Read(Around(from), Mathf.Asin(from.y / distance)) + clearance;
            outward = from / distance;
            if (distance >= room)
                return false;
            position = Centre + outward * room;
            return true;
        }

        // 목과 몸통은 옆으로, 어깨는 위로 밀어낸다. 더 조금 움직이는 쪽이 실제로 닿은 면이다.
        var flat = new Vector3(position.x, 0f, position.z - NeckZ);
        float radius = Mathf.Max(flat.magnitude, .0001f);
        float sideways = neck.Read(Around(flat), position.y) + clearance - radius;
        float upward = shoulders.Read(position.x, position.z) + clearance - position.y;
        outward = sideways < upward ? flat / radius : Vector3.up;
        if (sideways <= 0f || upward <= 0f)
            return false;
        position += outward * Mathf.Min(sideways, upward);
        return true;
    }

    /// <summary>머리 표면에서 떠 있는 높이. 목 아래에서는 0이다.</summary>
    public float HeightAbove(Vector3 position)
    {
        if (position.y <= NeckTop)
            return 0f;
        Vector3 from = position - Centre;
        return from.magnitude - skull.Read(Around(from), Mathf.Asin(from.y / from.magnitude));
    }

    private static float Around(Vector3 from) => Mathf.Atan2(from.x, from.z);

    /// <summary>삼각형 위를 촘촘히 찍어 방향별로 가장 먼 표면을 적는다.</summary>
    private void Cover(Vector3 a, Vector3 b, Vector3 c)
    {
        if (a.y < NeckBottom || Mathf.Abs(a.x) > ShoulderReach)
            return;
        int steps = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max((a - b).magnitude, (b - c).magnitude, (c - a).magnitude) / .004f), 1, 12);
        for (int i = 0; i <= steps; i++)
            for (int j = 0; j <= steps - i; j++)
            {
                Vector3 p = a + (b - a) * ((float)i / steps) + (c - a) * ((float)j / steps);
                Vector3 from = p - Centre;
                // 같은 방향으로 더 멀리 있는 어깨가 목의 표면을 가리지 않게 머리만 적는다.
                if (p.y > NeckTop - .02f)
                    skull.Raise(Around(from), Mathf.Asin(from.y / from.magnitude), from.magnitude);
                float shirt = Mathf.SmoothStep(0f, ShirtThickness, Mathf.InverseLerp(ShirtTop + .03f, ShirtTop, p.y));
                var flat = new Vector3(p.x, 0f, p.z - NeckZ);
                neck.Raise(Around(flat), p.y, flat.magnitude + shirt);
                if (p.y < NeckTop)
                    shoulders.Raise(p.x, p.z, p.y + shirt);
            }
    }

    /// <summary>서로 spacing만큼 떨어진 자리를 고르게 흩어 뽑는다. 같은 seed면 항상 같은 자리다.</summary>
    /// <param name="spacing">자리마다의 간격. 0 이하면 털이 나지 않는다.</param>
    public List<HairRoot> Scatter(bool onBeard, float smallest, Func<HairRoot, float> spacing, int seed)
    {
        List<Triangle> from = onBeard ? beard : scalp;
        Vector4[] places = onBeard ? beardPlaces : scalpPlaces;
        var random = new System.Random(seed);
        var found = new List<HairRoot>();
        var cells = new Dictionary<Vector3Int, List<int>>();
        float largestCell = smallest * 2f;
        foreach (Triangle triangle in from)
        {
            float expected = triangle.Area / (smallest * smallest) * 3.2f;
            int tries = (int)expected + (random.NextDouble() < expected - (int)expected ? 1 : 0);
            for (int i = 0; i < tries; i++)
            {
                float u = (float)random.NextDouble(), v = (float)random.NextDouble();
                if (u + v > 1f) { u = 1f - u; v = 1f - v; }
                float w = 1f - u - v;
                var root = new HairRoot
                {
                    Position = vertices[triangle.A] * w + vertices[triangle.B] * u + vertices[triangle.C] * v,
                    Normal = (normals[triangle.A] * w + normals[triangle.B] * u + normals[triangle.C] * v).normalized,
                    Place = places[triangle.A] * w + places[triangle.B] * u + places[triangle.C] * v,
                    SkinVertex = triangle.A
                };
                float gap = spacing(root);
                if (gap <= 0f || Crowded(root.Position, gap))
                    continue;
                Vector3Int cell = CellOf(root.Position);
                if (!cells.TryGetValue(cell, out List<int> inCell))
                    cells[cell] = inCell = new List<int>();
                inCell.Add(found.Count);
                found.Add(root);
            }
        }
        return found;

        Vector3Int CellOf(Vector3 p) => Vector3Int.FloorToInt(p / largestCell);

        bool Crowded(Vector3 p, float gap)
        {
            gap = Mathf.Min(gap, largestCell);
            Vector3Int cell = CellOf(p);
            for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                    for (int z = -1; z <= 1; z++)
                        if (cells.TryGetValue(cell + new Vector3Int(x, y, z), out List<int> near))
                            foreach (int other in near)
                                if ((found[other].Position - p).sqrMagnitude < gap * gap)
                                    return true;
            return false;
        }
    }

    /// <summary>두피를 덮는 삼각형을 그대로 돌려준다. 가닥 사이로 두피가 비치지 않게 속을 채우는 데 쓴다.</summary>
    public void Shell(List<HairRoot> corners, List<int> triangles)
    {
        var index = new Dictionary<int, int>();
        foreach (Triangle triangle in scalp)
        {
            triangles.Add(Corner(triangle.A));
            triangles.Add(Corner(triangle.B));
            triangles.Add(Corner(triangle.C));
        }

        int Corner(int vertex)
        {
            if (!index.TryGetValue(vertex, out int corner))
            {
                index[vertex] = corner = corners.Count;
                corners.Add(new HairRoot { Position = vertices[vertex], Normal = normals[vertex], Place = scalpPlaces[vertex], SkinVertex = vertex });
            }
            return corner;
        }
    }
}

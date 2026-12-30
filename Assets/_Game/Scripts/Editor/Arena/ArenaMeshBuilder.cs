using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>사각형과 상자를 모아 재질별 서브메시를 가진 메시 하나로 만든다. UV는 미터 단위다.</summary>
public sealed class ArenaMeshBuilder
{
    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<Vector3> normals = new List<Vector3>();
    private readonly List<Vector2> uvs = new List<Vector2>();
    private readonly List<List<int>> triangles = new List<List<int>>();
    private readonly List<Material> materials = new List<Material>();

    public Material[] Materials => materials.ToArray();

    /// <summary>origin에서 두 변으로 펼친 사각형. facing 쪽을 앞면으로 한다.</summary>
    public void Quad(Material material, Vector3 origin, Vector3 right, Vector3 up, Vector3 facing)
    {
        Quad(material, origin, right, up, facing, new Rect(0f, 0f, right.magnitude, up.magnitude));
    }

    public void Quad(Material material, Vector3 origin, Vector3 right, Vector3 up, Vector3 facing, Rect uv)
    {
        int first = vertices.Count;
        vertices.AddRange(new[] { origin, origin + right, origin + right + up, origin + up });
        uvs.AddRange(new[]
        {
            new Vector2(uv.xMin, uv.yMin), new Vector2(uv.xMax, uv.yMin),
            new Vector2(uv.xMax, uv.yMax), new Vector2(uv.xMin, uv.yMax)
        });
        Vector3 cross = Vector3.Cross(right, up);
        bool forward = Vector3.Dot(cross, facing) > 0f;
        Vector3 normal = (forward ? cross : -cross).normalized;
        for (int i = 0; i < 4; i++)
            normals.Add(normal);

        List<int> target = TrianglesOf(material);
        target.AddRange(forward
            ? new[] { first, first + 1, first + 2, first, first + 2, first + 3 }
            : new[] { first, first + 2, first + 1, first, first + 3, first + 2 });
    }

    public void Box(Material material, Vector3 min, Vector3 max)
    {
        Vector3 size = max - min;
        Vector3 x = Vector3.right * size.x, y = Vector3.up * size.y, z = Vector3.forward * size.z;
        Quad(material, min, x, y, Vector3.back);
        Quad(material, min + z, x, y, Vector3.forward);
        Quad(material, min, z, y, Vector3.left);
        Quad(material, min + x, z, y, Vector3.right);
        Quad(material, min + y, x, z, Vector3.up);
        Quad(material, min, x, z, Vector3.down);
    }

    /// <summary>바닥 위에 납작하게 놓인 원호 띠. 각도는 +X에서 +Z 방향으로 잰다.</summary>
    public void FlatArc(Material material, Vector3 center, float radius, float width, float fromDegrees, float toDegrees)
    {
        int steps = Mathf.Max(6, Mathf.CeilToInt(Mathf.Abs(toDegrees - fromDegrees) / 4f));
        for (int i = 0; i < steps; i++)
        {
            Vector3 a = Direction(Mathf.Lerp(fromDegrees, toDegrees, i / (float)steps));
            Vector3 b = Direction(Mathf.Lerp(fromDegrees, toDegrees, (i + 1) / (float)steps));
            float inner = radius - width * 0.5f, outer = radius + width * 0.5f;
            Vertices(material, center + a * inner, center + a * outer, center + b * outer, center + b * inner);
        }
    }

    public Mesh Build(string name, bool lightmapped)
    {
        var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.subMeshCount = triangles.Count;
        for (int i = 0; i < triangles.Count; i++)
            mesh.SetTriangles(triangles[i], i);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        if (lightmapped)
            Unwrapping.GenerateSecondaryUVSet(mesh);
        return mesh;
    }

    private void Vertices(Material material, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        int first = vertices.Count;
        foreach (Vector3 p in new[] { a, b, c, d })
        {
            vertices.Add(p);
            normals.Add(Vector3.up);
            uvs.Add(new Vector2(p.x, p.z));
        }
        bool upward = Vector3.Cross(b - a, c - a).y > 0f;
        TrianglesOf(material).AddRange(upward
            ? new[] { first, first + 1, first + 2, first, first + 2, first + 3 }
            : new[] { first, first + 2, first + 1, first, first + 3, first + 2 });
    }

    private List<int> TrianglesOf(Material material)
    {
        int index = materials.IndexOf(material);
        if (index < 0)
        {
            index = materials.Count;
            materials.Add(material);
            triangles.Add(new List<int>());
        }
        return triangles[index];
    }

    private static Vector3 Direction(float degrees)
    {
        float radians = degrees * Mathf.Deg2Rad;
        return new Vector3(Mathf.Cos(radians), 0f, Mathf.Sin(radians));
    }
}

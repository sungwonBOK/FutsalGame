using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>몸에 꼭 맞게 만들어진 셔츠의 몸통을 가슴에서 곧게 떨어지는 천처럼 부풀린다.</summary>
public static class ShirtDrape
{
    private const int Columns = 72, Rows = 48;
    private const float Ease = .009f;      // 어디서나 몸에서 뜨는 여유
    private const float Narrowing = .996f; // 한 칸 내려갈 때마다 줄어드는 비율

    public static Mesh Drape(SkinnedMeshRenderer shirt)
    {
        Mesh mesh = UnityEngine.Object.Instantiate(shirt.sharedMesh);
        mesh.name = "Shirt";
        int chest = Array.FindIndex(shirt.bones, bone => bone.name == "chestLower");
        Matrix4x4 toChest = mesh.bindposes[chest], fromChest = toChest.inverse;
        Vector3[] points = Array.ConvertAll(mesh.vertices, vertex => toChest.MultiplyPoint3x4(vertex));
        float[] torso = TorsoShare(mesh, shirt.bones);

        float low = float.MaxValue, high = float.MinValue, depth = 0f, total = 0f;
        for (int i = 0; i < points.Length; i++)
        {
            if (torso[i] < .5f)
                continue;
            low = Mathf.Min(low, points[i].y);
            high = Mathf.Max(high, points[i].y);
            depth += points[i].z * torso[i];
            total += torso[i];
        }
        depth /= total;

        var body = new SurfaceMap(Columns, Rows, -Mathf.PI, Mathf.PI, low, high, wraps: true);
        for (int i = 0; i < points.Length; i++)
            if (torso[i] > .5f)
                body.Raise(Around(points[i], depth), points[i].y, Radius(points[i], depth));
        body.FillGaps();
        SurfaceMap cloth = Hang(body, low, high);

        for (int i = 0; i < points.Length; i++)
        {
            float radius = Radius(points[i], depth), around = Around(points[i], depth);
            // 목둘레와 어깨는 몸에 걸쳐 있으므로 그대로 두고, 팔이 스치는 옆구리는 덜 부풀린다.
            float share = torso[i] * Mathf.InverseLerp(high - .06f, high - .20f, points[i].y);
            float side = Mathf.Lerp(1f, .55f, Mathf.Abs(Mathf.Sin(around)));
            float room = Mathf.Max(radius, Mathf.Lerp(radius, cloth.Read(around, points[i].y), side)) + Ease;
            float grown = Mathf.Lerp(radius, room, share) / Mathf.Max(radius, .001f);
            points[i] = new Vector3(points[i].x * grown, points[i].y, depth + (points[i].z - depth) * grown);
        }
        LoosenSleeves(points, torso, mesh, shirt.bones, toChest);
        mesh.vertices = Array.ConvertAll(points, point => fromChest.MultiplyPoint3x4(point));
        SmoothNormals(mesh);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>팔 근육에 붙은 소매를 어깨에서 팔꿈치 쪽으로 갈수록 넉넉한 통으로 펴 준다.</summary>
    private static void LoosenSleeves(Vector3[] points, float[] torso, Mesh mesh, Transform[] bones, Matrix4x4 toChest)
    {
        foreach (string side in new[] { "l", "r" })
        {
            Vector3 shoulder = Joint(side + "ShldrBend"), axis = (Joint(side + "ForearmBend") - shoulder);
            float arm = axis.magnitude;
            axis /= arm;
            var reach = new List<float>();
            for (int i = 0; i < points.Length; i++)
                if (InSleeve(i, out float along, out Vector3 outward) && along > .25f && along < .5f)
                    reach.Add(outward.magnitude);
            reach.Sort();
            float tube = reach[reach.Count * 3 / 4];
            for (int i = 0; i < points.Length; i++)
            {
                if (!InSleeve(i, out float along, out Vector3 outward))
                    continue;
                float radius = outward.magnitude, share = (1f - torso[i]) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.05f, .40f, along));
                float loose = Mathf.Max(radius, Mathf.Lerp(radius, tube, .75f)) + .004f + .012f * Mathf.InverseLerp(.2f, .75f, along);
                points[i] += outward * (Mathf.Lerp(radius, loose, share) / Mathf.Max(radius, .001f) - 1f);
            }

            bool InSleeve(int i, out float along, out Vector3 outward)
            {
                Vector3 from = points[i] - shoulder;
                along = Vector3.Dot(from, axis) / arm;
                outward = from - axis * (along * arm);
                return torso[i] < .98f && from.x * shoulder.x > -.0001f && along > .02f;
            }
        }

        Vector3 Joint(string name) =>
            toChest.MultiplyPoint3x4(mesh.bindposes[Array.FindIndex(bones, bone => bone.name == name)].inverse.GetColumn(3));
    }

    private static float Around(Vector3 point, float depth) => Mathf.Atan2(point.x, point.z - depth);
    private static float Radius(Vector3 point, float depth) => new Vector2(point.x, point.z - depth).magnitude;

    private static float[] TorsoShare(Mesh mesh, Transform[] bones)
    {
        bool[] onTorso = Array.ConvertAll(bones, bone => bone.name.StartsWith("abdomen") || bone.name.StartsWith("chest") ||
            bone.name.EndsWith("Pectoral") || bone.name == "hip" || bone.name == "pelvis");
        return Array.ConvertAll(mesh.boneWeights, weight =>
            (onTorso[weight.boneIndex0] ? weight.weight0 : 0f) + (onTorso[weight.boneIndex1] ? weight.weight1 : 0f) +
            (onTorso[weight.boneIndex2] ? weight.weight2 : 0f) + (onTorso[weight.boneIndex3] ? weight.weight3 : 0f));
    }

    /// <summary>가로로는 튀어나온 곳끼리 팽팽하게 잇고, 세로로는 위에서 곧게 늘어뜨린 뒤 부드럽게 한다.</summary>
    private static SurfaceMap Hang(SurfaceMap body, float low, float high)
    {
        var radius = new float[Rows, Columns];
        for (int row = Rows - 1; row >= 0; row--)
            for (int column = 0; column < Columns; column++)
            {
                float widest = 0f;
                for (int step = -13; step <= 13; step++)
                    for (int other = 1; other <= 13; other++)
                    {
                        // 양옆 두 점을 잇는 직선이 이 방향에서 지나는 거리.
                        if (step >= 0) continue;
                        float a = -step * 2f * Mathf.PI / Columns, b = other * 2f * Mathf.PI / Columns;
                        float left = At(row, column + step), right = At(row, column + other);
                        widest = Mathf.Max(widest, left * right * Mathf.Sin(a + b) / (left * Mathf.Sin(a) + right * Mathf.Sin(b)));
                    }
                radius[row, column] = Mathf.Max(widest, At(row, column));
                if (row < Rows - 1)
                    radius[row, column] = Mathf.Max(radius[row, column], radius[row + 1, column] * Narrowing);
            }
        for (int pass = 0; pass < 14; pass++)
        {
            var next = (float[,])radius.Clone();
            for (int row = 0; row < Rows; row++)
                for (int column = 0; column < Columns; column++)
                    next[row, column] = .4f * radius[row, column] +
                        .15f * (radius[row, (column + 1) % Columns] + radius[row, (column + Columns - 1) % Columns] +
                            radius[Mathf.Min(row + 1, Rows - 1), column] + radius[Mathf.Max(row - 1, 0), column]);
            radius = next;
        }
        var cloth = new SurfaceMap(Columns, Rows, -Mathf.PI, Mathf.PI, low, high, wraps: true);
        for (int row = 0; row < Rows; row++)
            for (int column = 0; column < Columns; column++)
                cloth.Raise(AngleOf(column), HeightOf(row), radius[row, column]);
        return cloth;

        float AngleOf(int column) => ((column + .5f) / Columns * 2f - 1f) * Mathf.PI;
        float HeightOf(int row) => Mathf.Lerp(low, high, (row + .5f) / Rows);
        float At(int row, int column) => body.Read(AngleOf(column), HeightOf(row));
    }

    /// <summary>UV 이음매에서 갈라진 정점들도 한 면처럼 보이게 같은 자리의 법선을 합친다.</summary>
    private static void SmoothNormals(Mesh mesh)
    {
        mesh.RecalculateNormals();
        Vector3[] vertices = mesh.vertices, normals = mesh.normals;
        var sums = new Dictionary<Vector3, Vector3>();
        for (int i = 0; i < vertices.Length; i++)
        {
            sums.TryGetValue(vertices[i], out Vector3 sum);
            sums[vertices[i]] = sum + normals[i];
        }
        mesh.normals = Array.ConvertAll(vertices, vertex => sums[vertex].normalized);
    }
}

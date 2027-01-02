using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 메시 하나가 조절점을 따라 어떻게 움직이는지 미리 계산한 표. 같은 메시를 쓰는 모든 캐릭터가 함께 쓴다.
/// 피부는 정점마다 움직이고, 눈알과 치아는 모양이 찌그러지지 않게 통째로 움직인다.
/// </summary>
public sealed class FaceSculptSurface
{
    // 모델의 눈알과 입 위치(머리 뼈 기준). 모델을 바꾸면 조절점과 함께 다시 잰다.
    private static readonly Vector3 EyeCentre = new Vector3(.0275f, .0623f, .0816f);
    private static readonly Vector3 EyeFront = new Vector3(.0275f, .0623f, .0950f);
    private static readonly Vector3 Mouth = new Vector3(0f, -.011f, .103f);
    private const float EyeRadius = .0134f;
    private const float LidGap = .0006f;
    // 셔츠 목선 아래는 움직이지 않는다.
    private const float NeckStart = -.115f, NeckEnd = -.07f;

    private static readonly HashSet<string> EyeParts = new HashSet<string> { "Eyes" };

    private enum Motion : byte { Skin, RightEye, LeftEye, Teeth }

    private struct Pull
    {
        public int Point;
        public float Weight, AlongA, AlongB;
    }

    private static readonly Dictionary<Mesh, FaceSculptSurface> Cache = new Dictionary<Mesh, FaceSculptSurface>();

    private readonly Vector3[] restVertices, restNormals;
    private readonly Matrix4x4 toHead, fromHead;
    private readonly int[] moved;
    private readonly Motion[] motions;
    private readonly Vector3[] headPositions, tangentsA, tangentsB;
    private readonly int[] firstPull;
    private readonly Pull[] pulls;
    private readonly bool followsRoots;
    private readonly int[] roots;
    private readonly List<Pull> rightEye, leftEye, teeth;

    public Mesh Source { get; }
    /// <summary>마우스로 잡을 수 있는 삼각형(원본 메시의 정점 번호).</summary>
    public int[] Triangles { get; }

    /// <param name="parts">서브메시마다의 재질 이름.</param>
    /// <param name="toHead">메시 좌표를 머리 기준 좌표로 옮기는 행렬.</param>
    public static FaceSculptSurface For(Mesh mesh, string[] parts, Matrix4x4 toHead)
    {
        if (!Cache.TryGetValue(mesh, out FaceSculptSurface surface))
            Cache[mesh] = surface = new FaceSculptSurface(mesh, parts, toHead, null, null);
        return surface;
    }

    /// <summary>머리카락이나 수염 메시. 정점마다 뿌리내린 피부 자리(머리 기준)를 따라 가닥째 움직인다.</summary>
    /// <param name="skinVertices">정점마다 뿌리내린 피부 정점의 번호.</param>
    public static FaceSculptSurface ForHair(Mesh mesh, Vector3[] anchors, Matrix4x4 toHead, int[] skinVertices) =>
        new FaceSculptSurface(mesh, null, toHead, anchors, skinVertices);

    private FaceSculptSurface(Mesh mesh, string[] parts, Matrix4x4 toHead, Vector3[] anchors, int[] skinVertices)
    {
        roots = skinVertices;
        Source = mesh;
        restVertices = mesh.vertices;
        restNormals = mesh.normals;
        bool isHair = anchors != null;
        this.toHead = toHead;
        fromHead = toHead.inverse;
        followsRoots = isHair;

        var partMotion = new Motion[restVertices.Length];
        var reachable = new bool[restVertices.Length];
        var triangles = new List<int>();
        for (int part = 0; part < mesh.subMeshCount; part++)
        {
            string name = parts != null && part < parts.Length ? parts[part] : "";
            int[] indices = mesh.GetTriangles(part);
            foreach (int index in indices)
            {
                reachable[index] = true;
                if (EyeParts.Contains(name))
                    partMotion[index] = toHead.MultiplyPoint3x4(restVertices[index]).x > 0f ? Motion.RightEye : Motion.LeftEye;
                else if (name == "Teeth")
                    partMotion[index] = Motion.Teeth;
            }
            for (int i = 0; i < indices.Length; i += 3)
            {
                if (toHead.MultiplyPoint3x4(restVertices[indices[i]]).y < NeckEnd)
                    continue;
                triangles.Add(indices[i]);
                triangles.Add(indices[i + 1]);
                triangles.Add(indices[i + 2]);
            }
        }
        Triangles = triangles.ToArray();

        var vertices = new List<int>();
        var kinds = new List<Motion>();
        var positions = new List<Vector3>();
        var along = new List<(Vector3 a, Vector3 b)>();
        var starts = new List<int>();
        var all = new List<Pull>();
        for (int i = 0; i < restVertices.Length; i++)
        {
            Vector3 position = toHead.MultiplyPoint3x4(restVertices[i]);
            float neck = isHair ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(NeckStart, NeckEnd, position.y));
            if (!reachable[i] || neck <= 0f || (!isHair && Mathf.Abs(position.x) > .2f))
                continue;

            Vector3 normal = toHead.MultiplyVector(restNormals[i]).normalized;
            Vector3 a = Vector3.Cross(normal, Mathf.Abs(normal.y) < .9f ? Vector3.up : Vector3.right).normalized;
            Vector3 b = Vector3.Cross(normal, a);
            vertices.Add(i);
            kinds.Add(partMotion[i]);
            positions.Add(position);
            along.Add((a, b));
            starts.Add(all.Count);
            if (partMotion[i] == Motion.Skin)
                all.AddRange(PullsAt(isHair ? anchors[i] : position, neck, a, b, true));
        }
        starts.Add(all.Count);
        moved = vertices.ToArray();
        motions = kinds.ToArray();
        headPositions = positions.ToArray();
        tangentsA = along.ConvertAll(pair => pair.a).ToArray();
        tangentsB = along.ConvertAll(pair => pair.b).ToArray();
        firstPull = starts.ToArray();
        pulls = all.ToArray();
        // 세밀한 층은 눈꺼풀과 입술만 다듬고 눈알과 치아는 움직이지 않는다.
        rightEye = PullsAt(EyeFront, 1f, Vector3.zero, Vector3.zero, false);
        leftEye = PullsAt(Flip(EyeFront), 1f, Vector3.zero, Vector3.zero, false);
        teeth = PullsAt(Mouth, 1f, Vector3.zero, Vector3.zero, false);
    }

    /// <summary>변형 전 메시에서의 위치를 머리 뼈 기준으로 돌려준다. 눈알을 잡으면 눈 전체를 옮길 수 있는 앞면을 준다.</summary>
    public Vector3 RestPoint(int a, int b, int c, Vector3 barycentric, out bool onEye)
    {
        Vector3 point = toHead.MultiplyPoint3x4(restVertices[a] * barycentric.x + restVertices[b] * barycentric.y +
                                                restVertices[c] * barycentric.z);
        Vector3 eye = point.x > 0f ? EyeCentre : Flip(EyeCentre);
        onEye = (point - eye).magnitude < EyeRadius * 1.03f;
        return onEye ? (point.x > 0f ? EyeFront : Flip(EyeFront)) : point;
    }

    /// <summary>조절값으로 이미 옮겨 둔 정점(메시 좌표)을 빚은 만큼 더 옮긴다. 법선은 부르는 쪽이 다시 잇는다.</summary>
    public void Deform(FaceSculpt sculpt, Vector3[] vertices)
    {
        var offsets = new Vector3[FaceSculptLayout.Count];
        for (int i = 0; i < offsets.Length; i++)
            offsets[i] = sculpt.GetOffset(i);
        Vector3 right = Sum(rightEye, offsets), left = Sum(leftEye, offsets), mouth = Sum(teeth, offsets);
        Vector3 rightCentre = EyeCentre + right, leftCentre = Flip(EyeCentre) + left;
        for (int i = 0; i < moved.Length; i++)
        {
            Vector3 rest = headPositions[i];
            int vertex = moved[i];
            Vector3 move = motions[i] == Motion.Teeth ? mouth : motions[i] == Motion.RightEye ? right : motions[i] == Motion.LeftEye ? left : Vector3.zero;
            if (motions[i] == Motion.Skin)
            {
                for (int p = firstPull[i]; p < firstPull[i + 1]; p++)
                    move += offsets[pulls[p].Point] * pulls[p].Weight;
                Vector3 kept = rest.x > 0f
                    ? KeepOutsideEye(rest, rest + move, EyeCentre, rightCentre)
                    : KeepOutsideEye(rest, rest + move, Flip(EyeCentre), leftCentre);
                move = kept - rest;
            }
            vertices[vertex] += fromHead.MultiplyVector(move);
        }
    }

    /// <summary>원본 메시의 복사본에 변형된 정점과 법선을 쓴다. 머리카락과 수염에 쓴다.</summary>
    /// <param name="rootShift">피부 정점마다 조절값으로 움직인 거리(머리 기준). 없으면 null.</param>
    public void Deform(FaceSculpt sculpt, Mesh target, Vector3[] rootShift)
    {
        var offsets = new Vector3[FaceSculptLayout.Count];
        for (int i = 0; i < offsets.Length; i++)
            offsets[i] = sculpt.GetOffset(i);
        Vector3 right = Sum(rightEye, offsets), left = Sum(leftEye, offsets), mouth = Sum(teeth, offsets);
        Vector3 rightCentre = EyeCentre + right, leftCentre = Flip(EyeCentre) + left;

        var vertices = (Vector3[])restVertices.Clone();
        var normals = (Vector3[])restNormals.Clone();
        for (int i = 0; i < moved.Length; i++)
        {
            Vector3 rest = headPositions[i];
            int vertex = moved[i];
            if (motions[i] != Motion.Skin)
            {
                Vector3 shift = motions[i] == Motion.Teeth ? mouth : motions[i] == Motion.RightEye ? right : left;
                vertices[vertex] = fromHead.MultiplyPoint3x4(rest + shift);
                continue;
            }

            Vector3 move = Vector3.zero, a = tangentsA[i], b = tangentsB[i];
            for (int p = firstPull[i]; p < firstPull[i + 1]; p++)
            {
                Vector3 offset = offsets[pulls[p].Point];
                move += offset * pulls[p].Weight;
                a += offset * pulls[p].AlongA;
                b += offset * pulls[p].AlongB;
            }
            Vector3 position = rest + move;
            if (rootShift != null && roots != null)
                position += rootShift[roots[vertex]];
            if (!followsRoots)
                position = rest.x > 0f
                    ? KeepOutsideEye(rest, position, EyeCentre, rightCentre)
                    : KeepOutsideEye(rest, position, Flip(EyeCentre), leftCentre);
            vertices[vertex] = fromHead.MultiplyPoint3x4(position);
            normals[vertex] = fromHead.MultiplyVector(Vector3.Cross(a, b)).normalized;
        }
        target.vertices = vertices;
        target.normals = normals;
    }

    /// <summary>눈꺼풀을 밀어도 눈알이 살을 뚫고 나오지 않게 눈알 표면 밖에 머물게 한다.</summary>
    private static Vector3 KeepOutsideEye(Vector3 rest, Vector3 position, Vector3 restCentre, Vector3 centre)
    {
        float restDistance = (rest - restCentre).magnitude;
        if (restDistance > EyeRadius + .012f || restDistance < EyeRadius * .9f)
            return position;
        Vector3 away = position - centre;
        float closest = Mathf.Min(restDistance, EyeRadius + LidGap), distance = away.magnitude;
        return distance < closest && distance > 1e-5f ? centre + away * (closest / distance) : position;
    }

    private static List<Pull> PullsAt(Vector3 position, float strength, Vector3 a, Vector3 b, bool fine)
    {
        var found = new List<Pull>();
        for (int point = 0; point < FaceSculptLayout.Count; point++)
        {
            if (!fine && FaceSculptLayout.Layer(point) == FaceSculptLayer.Fine)
                continue;
            float weight = FaceSculptLayout.Weight(point, position) * strength;
            if (weight < 1e-4f)
                continue;
            Vector3 gradient = FaceSculptLayout.WeightGradient(point, position) * strength;
            found.Add(new Pull
            {
                Point = point, Weight = weight, AlongA = Vector3.Dot(gradient, a), AlongB = Vector3.Dot(gradient, b)
            });
        }
        return found;
    }

    private static Vector3 Sum(List<Pull> from, Vector3[] offsets)
    {
        Vector3 sum = Vector3.zero;
        foreach (Pull pull in from)
            sum += offsets[pull.Point] * pull.Weight;
        return sum;
    }

    private static Vector3 Flip(Vector3 value) => new Vector3(-value.x, value.y, value.z);
}

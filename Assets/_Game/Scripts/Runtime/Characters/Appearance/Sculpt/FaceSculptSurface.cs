using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 메시 하나가 조절점을 따라 어떻게 움직이는지 미리 계산한 표. 같은 메시를 쓰는 모든 캐릭터가 함께 쓴다.
/// 피부는 정점마다 움직이고, 눈알과 치아는 모양이 찌그러지지 않게 통째로 움직인다.
/// </summary>
public sealed class FaceSculptSurface
{
    // 모델의 눈알과 입 위치(머리 뼈 기준). 모델을 바꾸면 조절점과 함께 다시 잰다.
    private static readonly Vector3 EyeCentre = new Vector3(.0307f, .0625f, .0793f);
    private static readonly Vector3 EyeFront = new Vector3(.0307f, .0625f, .0951f);
    private static readonly Vector3 Mouth = new Vector3(0f, -.003f, .112f);
    private const float EyeRadius = .0158f;
    private const float LidGap = .0006f;
    // 셔츠 목선 아래는 움직이지 않는다.
    private const float NeckStart = -.115f, NeckEnd = -.07f;
    private static readonly Vector3 SkullCentre = new Vector3(0f, .065f, .02f);
    private static readonly Vector3 SkullRadii = new Vector3(.08f, .108f, .108f);

    private static readonly HashSet<string> EyeParts = new HashSet<string> { "Pupils", "Sclera", "EyeMoisture", "EyeSocket" };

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
    private readonly List<Pull> rightEye, leftEye, teeth;

    public Mesh Source { get; }
    /// <summary>마우스로 잡을 수 있는 삼각형(원본 메시의 정점 번호).</summary>
    public int[] Triangles { get; }

    /// <param name="parts">서브메시마다의 재질 이름. null이면 전부 피부처럼 움직인다.</param>
    /// <param name="head">메시 뼈 중 머리의 번호. 뼈가 없는 머리카락은 -1.</param>
    public static FaceSculptSurface For(Mesh mesh, string[] parts, int head)
    {
        if (!Cache.TryGetValue(mesh, out FaceSculptSurface surface))
            Cache[mesh] = surface = new FaceSculptSurface(mesh, parts, head);
        return surface;
    }

    private FaceSculptSurface(Mesh mesh, string[] parts, int head)
    {
        Source = mesh;
        restVertices = mesh.vertices;
        restNormals = mesh.normals;
        bool isHair = head < 0;
        toHead = isHair ? Matrix4x4.identity : mesh.bindposes[head];
        fromHead = toHead.inverse;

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
            if (!reachable[i] || neck <= 0f || Mathf.Abs(position.x) > .2f)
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
                all.AddRange(PullsAt(isHair ? OntoSkull(position) : position, neck, a, b, true));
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

    /// <summary>원본 메시의 복사본에 변형된 정점과 법선을 쓴다.</summary>
    public void Deform(FaceSculpt sculpt, Mesh target)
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

    /// <summary>두피에서 떨어진 머리카락도 그 아래 두피와 함께 움직이도록 두피 가까이로 옮겨 계산한다.</summary>
    private static Vector3 OntoSkull(Vector3 position)
    {
        Vector3 from = position - SkullCentre;
        float size = new Vector3(from.x / SkullRadii.x, from.y / SkullRadii.y, from.z / SkullRadii.z).magnitude;
        return size > 1f ? SkullCentre + from / size : position;
    }

    private static Vector3 Flip(Vector3 value) => new Vector3(-value.x, value.y, value.z);
}

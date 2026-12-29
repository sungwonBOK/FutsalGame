using System.Collections.Generic;
using UnityEngine;

/// <summary>얼굴을 끌 때 함께 움직이는 넓이. 넓은 층으로 비율을 잡고 좁은 층으로 세부를 다듬는다.</summary>
public enum FaceSculptLayer : byte { Large, Medium, Fine }

/// <summary>
/// 얼굴 표면에 흩어 놓은 조절점. 위치는 머리 뼈 기준(m)이고, 저장·네트워크 데이터가 이 순서를 쓰므로
/// 점을 옮기거나 지우지 않고 맨 뒤에만 추가한다. 가까운 표면은 거리에 따라 부드럽게 따라 움직인다.
/// </summary>
public static class FaceSculptLayout
{
    private static readonly float[] Radii = { .075f, .036f, .0175f };
    private static readonly float[] Limits = { .030f, .015f, .0065f };

    // 오른쪽 절반과 가운데 점(0.1mm 단위). 왼쪽은 좌우 대칭으로 만든다.
    private static readonly Vector3[] LargePoints =
    {
        P(0, -503, 1097), P(0, 310, 1282), P(0, 1206, 1049), P(615, -169, 478), P(586, 411, 783),
        P(0, 1659, 468), P(0, 726, -802), P(731, 1056, -122), P(531, 133, -364), P(0, 1577, -402),
        P(588, 1179, 579), P(718, 443, 136), P(0, 19, -615), P(477, 1549, 126), P(448, 1068, -648),
        P(357, -73, 973), P(264, -570, 511), P(372, 835, 1010)
    };

    private static readonly Vector3[] MediumPoints =
    {
        P(0, -503, 1097), P(0, 310, 1282), P(0, 674, 1084), P(0, -82, 1135), P(502, 300, 904),
        P(388, -301, 842), P(333, 854, 1035), P(841, 487, -68), P(0, 1659, 468), P(671, 1199, 344),
        P(602, -165, 136), P(656, 637, 460), P(0, 1355, 952), P(148, -648, 572), P(448, 1250, 792),
        P(659, 160, 485), P(753, 900, 65), P(439, 1530, 430), P(459, -408, 450), P(557, 905, 712),
        P(754, 151, 25), P(218, 1523, 702), P(332, 0, 1009), P(0, 1021, 1106), P(206, 410, 1023),
        P(566, -122, 633), P(697, 385, 241), P(486, 621, 877), P(186, -544, 848), P(256, 1142, 1018),
        P(636, 398, 658), P(192, -284, 1052), P(683, 898, 355), P(707, 648, 163), P(132, 154, 1093),
        P(658, -89, 381), P(538, 1330, 562), P(490, 50, 812), P(228, 643, 916)
    };

    private static readonly Vector3[] FinePoints =
    {
        P(0, 310, 1282), P(180, 600, 924), P(502, 614, 862), P(309, 687, 967), P(304, 530, 961),
        P(287, 0, 1050), P(0, 52, 1194), P(0, -100, 1158), P(186, 233, 1076), P(0, 674, 1084),
        P(146, 893, 1120), P(316, 892, 1042), P(466, 847, 913), P(283, -340, 971), P(86, -331, 1130),
        P(100, 464, 1098), P(549, 884, 735), P(201, -175, 1091), P(347, -171, 958), P(166, 729, 1072),
        P(157, -12, 1170), P(536, 451, 843), P(89, 197, 1204), P(239, 376, 1022), P(0, 855, 1125),
        P(212, -107, 954), P(545, 748, 796), P(60, 300, 1089), P(428, 466, 931), P(106, -185, 1192),
        P(449, 715, 943), P(340, 113, 997), P(146, 110, 1116), P(85, 592, 1034), P(168, 486, 992),
        P(0, 467, 1178), P(145, -69, 1053), P(81, 365, 1204), P(185, -293, 1060), P(0, -244, 1175),
        P(405, 592, 936), P(384, 799, 1000), P(274, 780, 1059)
    };

    private static readonly List<Vector3> Positions = new List<Vector3>();
    private static readonly List<FaceSculptLayer> Layers = new List<FaceSculptLayer>();
    private static readonly List<int> Mirrors = new List<int>();

    public static int Count => Positions.Count;
    public static Vector3 Position(int point) => Positions[point];
    public static FaceSculptLayer Layer(int point) => Layers[point];
    /// <summary>좌우 반대편 점. 가운데 점은 자기 자신이다.</summary>
    public static int Mirror(int point) => Mirrors[point];
    public static float Radius(FaceSculptLayer layer) => Radii[(int)layer];
    /// <summary>점 하나가 움직일 수 있는 거리. 표면이 접히지 않는 범위로 정했다.</summary>
    public static float Limit(FaceSculptLayer layer) => Limits[(int)layer];

    static FaceSculptLayout()
    {
        Add(LargePoints, FaceSculptLayer.Large);
        Add(MediumPoints, FaceSculptLayer.Medium);
        Add(FinePoints, FaceSculptLayer.Fine);
    }

    /// <summary>점이 position의 표면을 끌고 가는 비율(0~1).</summary>
    public static float Weight(int point, Vector3 position)
    {
        float radius = Radius(Layers[point]);
        float near = 1f - (position - Positions[point]).sqrMagnitude / (radius * radius);
        return near > 0f ? near * near * near : 0f;
    }

    /// <summary>Weight가 위치에 따라 변하는 기울기. 변형된 표면의 법선을 구하는 데 쓴다.</summary>
    public static Vector3 WeightGradient(int point, Vector3 position)
    {
        float radius = Radius(Layers[point]);
        Vector3 offset = position - Positions[point];
        float near = 1f - offset.sqrMagnitude / (radius * radius);
        return near > 0f ? offset * (-6f * near * near / (radius * radius)) : Vector3.zero;
    }

    private static void Add(Vector3[] half, FaceSculptLayer layer)
    {
        foreach (Vector3 point in half)
        {
            int index = Positions.Count;
            Positions.Add(point);
            Layers.Add(layer);
            Mirrors.Add(point.x == 0f ? index : index + 1);
            if (point.x == 0f)
                continue;
            Positions.Add(new Vector3(-point.x, point.y, point.z));
            Layers.Add(layer);
            Mirrors.Add(index);
        }
    }

    private static Vector3 P(int x, int y, int z) => new Vector3(x, y, z) * 1e-4f;
}

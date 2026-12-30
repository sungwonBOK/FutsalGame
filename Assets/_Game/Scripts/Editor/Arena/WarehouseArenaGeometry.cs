using UnityEngine;
using Layout = WarehouseArenaLayout;

/// <summary>창고 경기장의 보이는 형태. 충돌체는 만들지 않는다.</summary>
public static class WarehouseArenaGeometry
{
    private const float Thin = 0.012f;

    public static ArenaMeshBuilder Court(WarehouseArenaMaterials m)
    {
        var b = new ArenaMeshBuilder();
        b.Quad(m.Court, new Vector3(-36f, 0f, -18f), Vector3.right * 72f, Vector3.forward * 36f, Vector3.up, new Rect(0f, 0f, 1f, 1f));
        b.Quad(m.BoardShell, new Vector3(-36f, Layout.ApronY, -18f), Vector3.right * 72f, Vector3.down * Layout.ApronY, Vector3.back);
        b.Quad(m.BoardShell, new Vector3(-36f, Layout.ApronY, 18f), Vector3.right * 72f, Vector3.down * Layout.ApronY, Vector3.forward);
        b.Quad(m.BoardShell, new Vector3(-36f, Layout.ApronY, -18f), Vector3.forward * 36f, Vector3.down * Layout.ApronY, Vector3.left);
        b.Quad(m.BoardShell, new Vector3(36f, Layout.ApronY, -18f), Vector3.forward * 36f, Vector3.down * Layout.ApronY, Vector3.right);
        return b;
    }

    public static ArenaMeshBuilder Markings(WarehouseArenaMaterials m)
    {
        var b = new ArenaMeshBuilder();
        const float w = Layout.LineWidth, x = Layout.GoalLine, z = Layout.TouchLine, r = Layout.PenaltyRadius;
        Line(b, m, -x - w / 2, -z - w / 2, x + w / 2, -z + w / 2);
        Line(b, m, -x - w / 2, z - w / 2, x + w / 2, z + w / 2);
        foreach (float lineX in new[] { -x, 0f, x })
            Line(b, m, lineX - w / 2, -z + w / 2, lineX + w / 2, z - w / 2);

        Vector3 up = Vector3.up * Thin;
        b.FlatArc(m.Line, up, Layout.CenterRadius, w, 0f, 360f);
        foreach (float side in new[] { -1f, 1f })
        {
            float goal = side * x, post = Layout.GoalHalfWidth, front = goal - side * r;
            float toField = side < 0f ? 0f : 180f;
            b.FlatArc(m.Line, new Vector3(goal, Thin, post), r, w, toField, 90f);
            b.FlatArc(m.Line, new Vector3(goal, Thin, -post), r, w, side < 0f ? 0f : -180f, -90f);
            Line(b, m, front - w / 2, -post, front + w / 2, post);
            Spot(b, m, goal - side * 6f);
            Spot(b, m, goal - side * 10f);
            b.FlatArc(m.Line, new Vector3(goal, Thin, z), 0.6f, w, side < 0f ? -90f : -180f, side < 0f ? 0f : -90f);
            b.FlatArc(m.Line, new Vector3(goal, Thin, -z), 0.6f, w, side < 0f ? 0f : 90f, side < 0f ? 90f : 180f);
        }
        return b;
    }

    public static ArenaMeshBuilder Shell(WarehouseArenaMaterials m)
    {
        var b = new ArenaMeshBuilder();
        const float x = Layout.HallX, z = Layout.HallZ, floor = Layout.ApronY;
        b.Quad(m.Apron, new Vector3(-x, floor, -z), Vector3.right * 2f * x, Vector3.forward * 2f * z, Vector3.up);

        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 inward = Vector3.back * side;
            var origin = new Vector3(-x, 0f, side * z);
            Band(b, m.Dado, origin, x, floor, 1.3f, inward);
            Band(b, m.Wall, origin, x, 1.3f, 6.2f, inward);
            Band(b, m.Window, origin, x, 6.2f, 8.7f, inward);
            Band(b, m.Wall, origin, x, 8.7f, 10.2f, inward);

            float rise = Layout.RidgeY - Layout.EaveY;
            b.Quad(m.Roof, new Vector3(-x, Layout.EaveY, side * z), Vector3.right * 2f * x,
                new Vector3(0f, rise, -side * z), Vector3.down);

            float end = side * x;
            b.Quad(side < 0f ? m.MuralWest : m.MuralEast, new Vector3(end, floor, side * z),
                Vector3.back * side * 2f * z, Vector3.up * 11.6f, Vector3.left * side, new Rect(0f, 0f, 1f, 1f));
        }
        return b;
    }

    /// <summary>창틀, 천창 틀, 천장 조명 하우징처럼 가는 부재.</summary>
    public static ArenaMeshBuilder Frames(WarehouseArenaMaterials m)
    {
        var b = new ArenaMeshBuilder();
        foreach (float side in new[] { -1f, 1f })
        {
            float wall = side * Layout.HallZ, front = wall - side * 0.12f;
            float near = Mathf.Min(wall, front), far = Mathf.Max(wall, front);
            foreach (float y in new[] { 6.2f, 7.45f, 8.7f })
                b.Box(m.Steel, new Vector3(-Layout.HallX, y - 0.05f, near), new Vector3(Layout.HallX, y + 0.05f, far));
            for (float x = -42f; x <= 42f; x += 2f)
                b.Box(m.Steel, new Vector3(x - 0.035f, 6.2f, near), new Vector3(x + 0.035f, 8.7f, far));
        }
        return b;
    }

    /// <summary>스스로 빛나는 천창과 선형 조명.</summary>
    public static ArenaMeshBuilder Lights(WarehouseArenaMaterials m)
    {
        var b = new ArenaMeshBuilder();
        for (int i = 0; i < Layout.TrussX.Length - 1; i++)
        {
            float center = (Layout.TrussX[i] + Layout.TrussX[i + 1]) * 0.5f;
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 low = RoofPoint(center - 1.6f, side * 17f), high = RoofPoint(center - 1.6f, side * 5f);
                b.Quad(m.Skylight, low, Vector3.right * 3.2f, high - low, Vector3.down);
            }
        }
        foreach (float x in Layout.TrussX)
            b.Box(m.LightStrip, new Vector3(x - 0.09f, 8.78f, -16f), new Vector3(x + 0.09f, 8.86f, 16f));
        return b;
    }

    public static ArenaMeshBuilder Fence(WarehouseArenaMaterials m)
    {
        var b = new ArenaMeshBuilder();
        const float x = Layout.FenceX, z = Layout.FenceZ, top = Layout.BoardHeight, depth = 0.32f;
        // 광고 문구가 모서리에서 끊기지 않게, 네 판의 가로 좌표를 시계 방향으로 이어 한 바퀴에 정수 번 반복한다.
        const float around = 4f * (x + z);
        float dots = around * ArenaTexturePainter.LedRows / top;
        float fit = Mathf.Round(dots / ArenaTexturePainter.LedColumns) * ArenaTexturePainter.LedColumns / dots;
        Rect Strip(float start, float length) => new Rect(start * fit, 0f, length * fit, top);
        foreach (float side in new[] { -1f, 1f })
        {
            float start = side > 0f ? 0f : around * 0.5f;
            Vector3 inZ = Vector3.back * side, inX = Vector3.left * side;
            b.Quad(m.LedSide, new Vector3(side * -x, 0f, side * z), Vector3.right * side * 2f * x, Vector3.up * top, inZ, Strip(start, 2f * x));
            b.Quad(m.BoardShell, new Vector3(-x, top, side * z), Vector3.right * 2f * x, Vector3.forward * side * depth, Vector3.up);
            b.Quad(m.BoardShell, new Vector3(-x, Layout.ApronY, side * (z + depth)), Vector3.right * 2f * x, Vector3.up * (top - Layout.ApronY), -inZ);

            Material led = side < 0f ? m.LedWest : m.LedEast;
            b.Quad(led, new Vector3(side * x, 0f, side * z), Vector3.back * side * 2f * z, Vector3.up * top, inX, Strip(start + 2f * x, 2f * z));
            b.Quad(m.BoardShell, new Vector3(side * x, top, -z - depth), Vector3.forward * 2f * (z + depth), Vector3.right * side * depth, Vector3.up);
            b.Quad(m.BoardShell, new Vector3(side * (x + depth), Layout.ApronY, -z - depth), Vector3.forward * 2f * (z + depth), Vector3.up * (top - Layout.ApronY), -inX);

            float glassZ = side * (z + depth * 0.5f), glassX = side * (x + depth * 0.5f);
            Rail(b, m, new Vector3(-x, 0f, glassZ), Vector3.right, 2f * x);
            Rail(b, m, new Vector3(glassX, 0f, -z), Vector3.forward, 2f * z);
        }
        return b;
    }

    public static ArenaMeshBuilder Glass(WarehouseArenaMaterials m)
    {
        var b = new ArenaMeshBuilder();
        const float x = Layout.FenceX, z = Layout.FenceZ, half = 0.16f;
        Vector3 up = Vector3.up * (Layout.GlassTop - Layout.BoardHeight);
        foreach (float side in new[] { -1f, 1f })
        {
            b.Quad(m.Glass, new Vector3(-x, Layout.BoardHeight, side * (z + half)), Vector3.right * 2f * x, up, Vector3.back * side);
            b.Quad(m.Glass, new Vector3(side * (x + half), Layout.BoardHeight, -z), Vector3.forward * 2f * z, up, Vector3.left * side);
        }
        return b;
    }

    /// <summary>양쪽 관중석. 북쪽은 가운데 셔터 앞을 비운다.</summary>
    public static ArenaMeshBuilder Stands(WarehouseArenaMaterials m, float side)
    {
        var b = new ArenaMeshBuilder();
        float[,] blocks = side < 0f
            ? new[,] { { -34f, -13.5f }, { -11.5f, 11.5f }, { 13.5f, 34f } }
            : new[,] { { -34f, -11f }, { 11f, 34f } };
        for (int block = 0; block < blocks.GetLength(0); block++)
        {
            float from = blocks[block, 0], to = blocks[block, 1];
            for (int row = 0; row < 4; row++)
            {
                float front = 19.6f + row * 1.1f, height = Layout.FirstSeatRow + row * 0.45f;
                Box(b, m.StandConcrete, side, from, to, Layout.ApronY, height, front, 24.2f);
                for (float x = from + 0.45f; x < to - 0.3f; x += 0.62f)
                    Seat(b, SeatMaterial(m, x, row), side, x, height, front + 0.45f);
            }
        }
        return b;
    }

    /// <summary>천창에서 비스듬히 내려오는 옅은 빛줄기.</summary>
    public static ArenaMeshBuilder Shafts(WarehouseArenaMaterials m)
    {
        var b = new ArenaMeshBuilder();
        for (int i = 0; i < Layout.TrussX.Length - 1; i++)
        {
            float center = (Layout.TrussX[i] + Layout.TrussX[i + 1]) * 0.5f;
            foreach (float z in new[] { -11f, 11f })
            {
                Vector3 top = RoofPoint(center, z);
                Vector3 fall = Vector3.up * -(top.y - 0.2f) + new Vector3(2.4f, 0f, 3f);
                Shaft(b, m, top, fall, Vector3.right * 3.4f);
                Shaft(b, m, top, fall, Vector3.forward * 9f);
            }
        }
        return b;
    }

    private static Material SeatMaterial(WarehouseArenaMaterials m, float x, int row)
    {
        if (Mathf.Repeat(x + row * 0.62f, 7.44f) < 1.3f)
            return m.SeatIvory;
        return x < 0f ? m.SeatBlue : m.SeatRed;
    }

    private static void Seat(ArenaMeshBuilder b, Material material, float side, float x, float y, float z)
    {
        Box(b, material, side, x - 0.24f, x + 0.24f, y + 0.36f, y + 0.42f, z - 0.2f, z + 0.22f);
        Box(b, material, side, x - 0.24f, x + 0.24f, y + 0.42f, y + 0.82f, z + 0.18f, z + 0.24f);
        Box(b, material, side, x - 0.05f, x + 0.05f, y, y + 0.36f, z - 0.02f, z + 0.12f);
    }

    /// <summary>z는 코트 중앙에서 바깥으로 잰 거리다.</summary>
    private static void Box(ArenaMeshBuilder b, Material material, float side, float x0, float x1, float y0, float y1, float z0, float z1)
    {
        b.Box(material, new Vector3(x0, y0, Mathf.Min(side * z0, side * z1)), new Vector3(x1, y1, Mathf.Max(side * z0, side * z1)));
    }

    private static void Rail(ArenaMeshBuilder b, WarehouseArenaMaterials m, Vector3 start, Vector3 along, float length)
    {
        Vector3 across = new Vector3(along.z, 0f, along.x);
        Vector3 end = start + along * length, half = across * 0.035f;
        b.Box(m.GlassFrame, start - half + Vector3.up * (Layout.GlassTop - 0.03f), end + half + Vector3.up * (Layout.GlassTop + 0.04f));
        int posts = Mathf.RoundToInt(length / 5f);
        for (int i = 0; i <= posts; i++)
        {
            Vector3 p = Vector3.Lerp(start, end, i / (float)posts), r = (across + along) * 0.035f;
            b.Box(m.GlassFrame, p - r + Vector3.up * Layout.BoardHeight, p + r + Vector3.up * Layout.GlassTop);
        }
    }

    private static void Shaft(ArenaMeshBuilder b, WarehouseArenaMaterials m, Vector3 top, Vector3 fall, Vector3 width)
    {
        b.Quad(m.Shaft, top + fall - width * 0.5f, width, -fall, Vector3.Cross(width, fall), new Rect(0f, 0f, 1f, 1f));
    }

    private static void Band(ArenaMeshBuilder b, Material material, Vector3 origin, float halfLength, float from, float to, Vector3 facing)
    {
        b.Quad(material, new Vector3(origin.x, from, origin.z), Vector3.right * 2f * halfLength, Vector3.up * (to - from), facing);
    }

    private static void Line(ArenaMeshBuilder b, WarehouseArenaMaterials m, float x0, float z0, float x1, float z1)
    {
        b.Quad(m.Line, new Vector3(x0, Thin, z0), Vector3.right * (x1 - x0), Vector3.forward * (z1 - z0), Vector3.up);
    }

    private static void Spot(ArenaMeshBuilder b, WarehouseArenaMaterials m, float x)
    {
        b.FlatArc(m.Line, new Vector3(x, Thin, 0f), 0.06f, 0.12f, 0f, 360f);
    }

    private static Vector3 RoofPoint(float x, float z)
    {
        float t = 1f - Mathf.Abs(z) / Layout.HallZ;
        return new Vector3(x, Mathf.Lerp(Layout.EaveY, Layout.RidgeY, t) - 0.05f, z);
    }
}

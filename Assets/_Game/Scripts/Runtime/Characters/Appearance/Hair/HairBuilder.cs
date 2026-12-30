using System.Collections.Generic;
using UnityEngine;

/// <summary>고른 머리 모양에 더하는 사용자의 조절값(-1~1).</summary>
public readonly struct HairTweaks
{
    public readonly float Length, Volume, Curl, Receding;

    public HairTweaks(float length, float volume, float curl, float receding)
    {
        Length = length;
        Volume = volume;
        Curl = curl;
        Receding = receding;
    }
}

/// <summary>설계값대로 두피에서 가닥을 길러 머리카락 메시를 만든다. 좌표는 머리 뼈 기준이다.</summary>
public sealed class HairBuilder
{
    private const float ShortestCard = .0035f;
    /// <summary>가닥이 나기 시작하는 두피 농도. 그보다 옅은 경계는 두피에 칠한 잔털만 보인다.</summary>
    private const float Hairline = .56f;

    private readonly HairScalp scalp;
    private readonly HairRecipe recipe;
    private readonly HairMeshWriter writer = new HairMeshWriter();
    private readonly System.Random random = new System.Random(17);
    private readonly Vector3 knot;
    private readonly float lengthScale, volume, curl, receding;
    private bool fallsBeside;
    private readonly List<List<Vector3>> guides = new List<List<Vector3>>();

    private HairBuilder(HairScalp scalp, HairRecipe recipe, HairTweaks tweaks)
    {
        this.scalp = scalp;
        this.recipe = recipe;
        knot = recipe.Knot;
        if (recipe.Gathered)
        {
            // 설계값은 방향만 정하고, 묶은 자리는 언제나 두피 바로 위에 놓는다.
            knot = HairScalp.Centre + (knot - HairScalp.Centre).normalized * .02f;
            scalp.PushOut(ref knot, .008f, out _);
        }
        lengthScale = Mathf.Pow(1.75f, tweaks.Length);
        volume = recipe.Volume * Mathf.Pow(2f, tweaks.Volume);
        curl = tweaks.Curl > 0f ? Mathf.Lerp(recipe.Curl, Mathf.Max(recipe.Curl * 1.6f, .007f), tweaks.Curl) : recipe.Curl * (1f + tweaks.Curl);
        receding = RecedingOf(recipe, tweaks.Receding);
    }

    /// <summary>이마선이 뒤로 물러난 정도(0~1). 두피에 칠하는 쪽과 가닥을 기르는 쪽이 같은 값을 쓴다.</summary>
    public static float RecedingOf(HairRecipe recipe, float tweak) =>
        recipe.Bald ? 0f : Mathf.Clamp01(recipe.Receding + Mathf.Max(0f, tweak) * .6f);

    public static HairMeshData Build(HairScalp scalp, HairRecipe recipe, HairTweaks tweaks)
    {
        var builder = new HairBuilder(scalp, recipe, tweaks);
        builder.Grow();
        return builder.writer.Finish("Hair " + recipe.Name);
    }

    private void Grow()
    {
        if (recipe.Core > 0f)
            AddCore();
        bool card = recipe.Kind == HairStrandKind.Card;
        if (card && recipe.Clump > 0f)
            foreach (HairRoot root in scalp.Scatter(false, .014f, place => LengthAt(place) > ShortestCard ? .014f : 0f, 3))
                guides.Add(Path(root, LengthAt(root), .5f));

        List<HairRoot> roots = scalp.Scatter(false, recipe.Spacing * .72f, SpacingAt, 5);
        foreach (HairRoot root in roots)
        {
            float length = LengthAt(root);
            if (IsPainted(length))
                continue;
            length *= Random(card ? .78f : .9f, 1.08f);
            float layer = (float)random.NextDouble();
            List<Vector3> path = Path(root, length, layer);
            if (path.Count < 2)
                continue;
            if (!card)
            {
                writer.Tube(path, recipe.Thickness, recipe.Kind, root, random.Next(8));
                continue;
            }
            ClumpOnto(path);
            if (curl > 0f)
                Curl(path, length);
            float fine = Mathf.Lerp(.72f, 1f, Mathf.InverseLerp(.52f, .85f, root.Place.x));
            // 길이보다 넓은 카드는 털이 아니라 비늘처럼 보인다.
            writer.Card(path, Mathf.Min(recipe.Width * fine * Random(.95f, 1.35f), length * .55f + .0008f), root, layer, random);
        }
        if (recipe.Gathered)
            AddTail();
    }

    // ---- 자리마다의 길이와 간격 ----

    /// <summary>윗머리면 1, 옆·뒤면 0.</summary>
    private static float Topness(in HairRoot root) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.80f, 1f, root.Place.y));

    private float LengthAt(HairRoot root)
    {
        float cover = root.Place.x;
        if (cover < Hairline || root.Place.z < receding || root.Place.w < recipe.BaldCrown)
            return 0f;
        // 짧은 머리는 목덜미 아래 잔털까지 기르지 않는다.
        if (root.Position.y < -.03f && recipe.Back < .03f)
            return 0f;
        float front = Mathf.SmoothStep(0f, 1f, recipe.Top > recipe.Front * 2f ? Mathf.InverseLerp(.050f, .062f, root.Position.z) : Mathf.InverseLerp(.02f, .085f, root.Position.z));
        float back = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.0f, -.05f, root.Position.z));
        float top = Topness(root);
        float length = Mathf.Lerp(Mathf.Lerp(recipe.Side, recipe.Back, back), Mathf.Lerp(recipe.Top, recipe.Front, front), top);
        if (recipe.Ridge > 0f)
            length = Mathf.Lerp(length, recipe.Side, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(recipe.Ridge * .75f, recipe.Ridge * 1.15f, Mathf.Abs(root.Position.x))));
        if (recipe.FadeTo > 0f)
            length *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(recipe.FadeFrom, recipe.FadeTo, root.Place.y));
        // 경계의 잔머리는 짧다. 앞머리가 이마로 내려오는 모양에서는 줄이지 않는다.
        float edge = Mathf.InverseLerp(Hairline, .8f, cover);
        return length * lengthScale * Mathf.Lerp(recipe.Front > .06f && top > .5f ? .85f : .55f, 1f, edge);
    }

    /// <summary>윗머리가 긴 페이드에서 짧은 옆머리는 두피에 칠한 색이 대신한다. 카드로 세우면 점처럼 흩어져 보인다.</summary>
    private bool IsPainted(float length) =>
        recipe.FadeTo > 0f && recipe.Kind == HairStrandKind.Card && recipe.Top > .015f && length < .0115f;

    private float SpacingAt(HairRoot root)
    {
        if (LengthAt(root) < ShortestCard)
            return 0f;
        if (recipe.Kind != HairStrandKind.Card)
            return recipe.Spacing;
        return recipe.Spacing * Mathf.Lerp(.72f, 1f, Mathf.InverseLerp(.5f, .8f, root.Place.x));
    }

    // ---- 가닥 한 줄 ----

    private bool IsGathered(float top) => recipe.Gathered && (top > .02f || recipe.Side > .2f);

    private Vector3 CombAt(Vector3 position, float top)
    {
        Vector3 down = position - new Vector3(0f, .165f, -.044f);
        if (IsGathered(top))
            return knot - position;
        Vector3 styled;
        switch (recipe.Comb)
        {
            case HairComb.Forward: styled = new Vector3(position.x * 1.5f, -.02f, .12f); break;
            case HairComb.Back: styled = new Vector3(position.x * .4f, -.04f, -.12f); break;
            case HairComb.Side:
            case HairComb.Middle:
                // 가르마 바로 위의 가닥도 어느 한쪽으로 눕게 한다.
                float side = position.x - recipe.PartX;
                side = (side < 0f ? -1f : 1f) * Mathf.Max(Mathf.Abs(side), .012f);
                styled = new Vector3(Mathf.Clamp(side * 40f, -1f, 1f) * .12f, -.075f, recipe.Comb == HairComb.Side ? .015f : .0f);
                break;
            case HairComb.Up: styled = position - HairScalp.Centre; break;
            default: styled = down; break;
        }
        // 앞머리를 내리지 않은 긴 머리는 얼굴 앞으로 떨어지지 않고 옆으로 흘러내린다.
        if (fallsBeside && position.z > .03f)
            styled += new Vector3((position.x < recipe.PartX ? -1f : 1f) * .55f * Mathf.InverseLerp(.085f, .055f, Mathf.Abs(position.x)), 0f, 0f);
        Vector3 natural = new Vector3(position.x * .3f, -.12f, -.02f);
        return Vector3.Lerp(recipe.CombSides ? styled : natural, styled, top).normalized;
    }

    private List<Vector3> Path(HairRoot root, float length, float layer)
    {
        var path = new List<Vector3>();
        if (length < ShortestCard)
            return path;
        bool tube = recipe.Kind != HairStrandKind.Card;
        int steps = tube ? Mathf.Clamp(Mathf.CeilToInt(length / (recipe.Kind == HairStrandKind.Loc ? .0095f : .0052f)), 3, 46)
            : curl > 0f ? Mathf.Clamp(Mathf.CeilToInt(length / Mathf.Max(.0022f, recipe.CurlPitch * .14f)), 4, 44)
            : Mathf.Clamp(Mathf.CeilToInt(length / .0135f), 2, 13);
        float step = length / steps, top = Topness(root);
        float front = Mathf.InverseLerp(.03f, .085f, root.Position.z) * top;
        Vector3 messy = new Vector3(Random(-1f, 1f), Random(-1f, 1f), Random(-1f, 1f)) * recipe.Mess;
        float lift = Mathf.Clamp01(Mathf.Lerp(recipe.Lift * .45f, recipe.Lift + recipe.FrontLift * front, recipe.CombSides ? 1f : top));
        Vector3 position = root.Position - root.Normal * .0015f;
        fallsBeside = recipe.Front * lengthScale > .10f && recipe.Comb != HairComb.Forward && recipe.Comb != HairComb.Back;
        Vector3 comb = Along(CombAt(position, top), root.Normal);
        // 윗머리는 옆으로 벌어지지 않고 위로 선다.
        Vector3 rise = (root.Normal + Vector3.up * (recipe.FlatTop > 0f ? 4f : 1.5f * top)).normalized;
        Vector3 direction = (rise * lift + comb * (1.02f - lift) + messy).normalized;
        float clearance = .0012f + layer * volume * Mathf.Lerp(.45f, 1f, top) + (tube ? recipe.Thickness * .8f : 0f);
        bool gathered = IsGathered(top);
        path.Add(position);
        for (int i = 1; i <= steps; i++)
        {
            Vector3 away = (position - HairScalp.Centre).normalized;
            Vector3 pull = recipe.Comb == HairComb.Up && !recipe.Gathered && top > .3f
                ? (recipe.FlatTop > 0f ? Vector3.up : root.Normal)
                : Along(CombAt(position, top), away);
            float share = step / .02f;
            direction = (direction + pull * (recipe.CombPull * share) + Vector3.down * (recipe.Gravity * share) + messy * (.12f * share)).normalized;
            // 빗어 내린 머리는 볼륨만큼만 떠 있고 다시 머리로 붙는다.
            if (recipe.Comb != HairComb.Up && !gathered)
                direction = (direction - away * (.55f * share * Mathf.InverseLerp(volume, volume * 2.5f + .012f, scalp.HeightAbove(position)))).normalized;
            // 가르마 양쪽으로 넘긴 머리는 옆머리에 닿으면 귀 쪽으로 눕는다.
            if (recipe.Comb == HairComb.Side || recipe.Comb == HairComb.Middle)
                direction = (direction + Vector3.down * (.9f * share * Mathf.InverseLerp(.045f, .075f, Mathf.Abs(position.x)))).normalized;
            position += direction * step;
            // 앞머리를 내리지 않은 긴 머리는 눈과 뺨을 가로지르지 않고 얼굴 옆 윤곽을 따라 내려간다.
            if (fallsBeside && position.z > .035f)
            {
                float beside = .068f * Mathf.InverseLerp(.118f, .080f, position.y);
                position.x = (root.Position.x < recipe.PartX ? -1f : 1f) * Mathf.Max(Mathf.Abs(position.x), beside);
            }

            if (scalp.PushOut(ref position, clearance * Mathf.Min(1f, i * step / .012f), out Vector3 outward))
            {
                float inward = Vector3.Dot(direction, outward);
                if (inward < 0f)
                    direction = (direction - outward * inward).normalized;
            }
            if (recipe.FlatTop > 0f && position.y > recipe.FlatTop)
                position.y = recipe.FlatTop - layer * .002f;
            path.Add(position);
            if (gathered && (position - knot).sqrMagnitude < .022f * .022f)
            {
                path.Add(knot);
                break;
            }
        }
        return path;
    }

    /// <summary>가장 가까운 안내 가닥으로 끝을 모아 자연스러운 뭉치를 만든다.</summary>
    private void ClumpOnto(List<Vector3> path)
    {
        List<Vector3> nearest = null;
        float best = .03f * .03f;
        foreach (List<Vector3> guide in guides)
        {
            if (Mathf.Abs(guide[0].y - path[0].y) > .03f)
                continue;
            // 가르마 건너편으로 넘어가는 가닥과 뭉치면 얼굴 한가운데로 떨어진다.
            if (fallsBeside && guide[0].x < recipe.PartX != path[0].x < recipe.PartX)
                continue;
            float distance = (guide[0] - path[0]).sqrMagnitude;
            if (distance >= best)
                continue;
            best = distance;
            nearest = guide;
        }
        if (nearest == null)
            return;
        float amount = recipe.Clump * Random(.45f, .92f);
        for (int i = 1; i < path.Count; i++)
        {
            float along = i / (path.Count - 1f), at = along * (nearest.Count - 1);
            int first = Mathf.Min((int)at, nearest.Count - 2);
            Vector3 target = Vector3.Lerp(nearest[first], nearest[first + 1], at - first);
            path[i] = Vector3.Lerp(path[i], target, amount * along * along);
        }
    }

    private void Curl(List<Vector3> path, float length)
    {
        // 긴 가닥은 마디가 성기므로, 한 바퀴를 마디 여섯 개 넘게 돌게 해 각진 고리로 보이지 않게 한다.
        float phase = Random(0f, 6.28f), pitch = recipe.CurlPitch * Random(.85f, 1.2f), size = curl * Random(.7f, 1.2f);
        float step = length / (path.Count - 1);
        for (int i = path.Count - 1; i > 0; i--)
        {
            Vector3 along = (path[i] - path[i - 1]).normalized;
            Vector3 a = Vector3.Cross(along, Mathf.Abs(along.y) < .9f ? Vector3.up : Vector3.right).normalized, b = Vector3.Cross(along, a);
            float turn = phase + i * step / Mathf.Max(pitch, step * 6.5f) * 6.28f, radius = size * Mathf.Min(1f, i * step / .015f);
            path[i] += (a * Mathf.Cos(turn) + b * Mathf.Sin(turn)) * radius;
        }
    }

    // ---- 속 채우기와 묶은 자리 ----

    private void AddCore()
    {
        var corners = new List<HairRoot>();
        var triangles = new List<int>();
        scalp.Shell(corners, triangles);
        float height = recipe.Core * Mathf.Lerp(1f, lengthScale, .7f);
        writer.Shell(corners, triangles, root =>
        {
            float length = LengthAt(root);
            float edge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.56f, .95f, root.Place.x));
            if (length <= ShortestCard || edge <= 0f)
                return root.Normal * -.004f;
            if (recipe.FlatTop > 0f && Topness(root) > .5f)
                return Vector3.up * (Mathf.Max(0f, recipe.FlatTop - .010f - root.Position.y) * edge);
            return root.Normal * (Mathf.Min(height * edge, length * .28f) - .0015f * (1f - edge));
        }, position => CombAt(position, 1f), root => IsPainted(LengthAt(root)) ? 0f : 1f);
    }

    private void AddTail()
    {
        var root = new HairRoot { Position = knot, Normal = (knot - HairScalp.Centre).normalized, Place = Vector4.one };
        Vector3 outward = root.Normal, side = Vector3.Cross(Vector3.up, outward).normalized, up = Vector3.Cross(outward, side);
        if (recipe.BunSize > 0f)
        {
            Vector3 centre = knot + outward * (recipe.BunSize * .62f);
            for (int i = 0; i < 230; i++)
            {
                // 공 표면을 비스듬히 감는 짧은 호를 겹쳐 말아 올린 결을 만든다.
                Vector3 axis = (outward + new Vector3(Random(-1f, 1f), Random(-1f, 1f), Random(-1f, 1f)) * .55f).normalized;
                Vector3 a = Vector3.Cross(axis, side).normalized, b = Vector3.Cross(axis, a);
                float start = Random(0f, 6.28f), latitude = Random(-.95f, .95f), radius = recipe.BunSize * Random(.86f, 1.04f);
                var path = new List<Vector3>();
                for (int k = 0; k < 7; k++)
                {
                    float turn = start + k * .32f, lean = Mathf.Clamp(latitude + (k - 3) * .05f, -.98f, .98f), ring = Mathf.Sqrt(1f - lean * lean);
                    path.Add(centre + (a * (Mathf.Cos(turn) * ring) + b * (Mathf.Sin(turn) * ring) + axis * lean) * radius);
                }
                writer.Card(path, .011f, root, .55f + .45f * Random(0f, 1f), random, centre, .75f);
            }
        }
        if (recipe.TailLength <= 0f)
            return;
        bool tube = recipe.Kind != HairStrandKind.Card;
        int count = tube ? 34 : 260;
        for (int i = 0; i < count; i++)
        {
            float around = Random(0f, 6.28f), ring = Mathf.Sqrt(Random(0f, 1f));
            Vector3 spread = side * (Mathf.Cos(around) * ring) + up * (Mathf.Sin(around) * ring);
            Vector3 position = knot + spread * .010f;
            Vector3 direction = (outward * .9f + spread * .30f + Vector3.up * .25f).normalized;
            float length = recipe.TailLength * lengthScale * Random(.72f, 1.05f);
            int steps = tube ? 18 : 12;
            var path = new List<Vector3> { position };
            for (int k = 0; k < steps; k++)
            {
                direction = (direction + Vector3.down * .42f).normalized;
                position += direction * (length / steps);
                // 아래로 갈수록 다시 모인다.
                scalp.PushOut(ref position, .010f + .012f * ring, out _);
                path.Add(position);
            }
            if (curl > 0f && !tube)
                Curl(path, length);
            if (tube) writer.Tube(path, recipe.Thickness, recipe.Kind, root, random.Next(8));
            else writer.Card(path, .012f, root, ring, random);
        }
    }

    private float Random(float from, float to) => from + (to - from) * (float)random.NextDouble();

    private static Vector3 Along(Vector3 direction, Vector3 normal) => Vector3.ProjectOnPlane(direction, normal).normalized;
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// 조절값 하나가 모델의 모양을 어떻게 바꾸는지 적은 자료. 바뀌는 양은 모델을 만든 바탕 점(기준점)들의 이동으로 적혀 있고,
/// 피부·옷·눈·속눈썹은 각자 가까운 기준점을 따라 움직인다. Tools/Futsal/Appearance/Build Assets가 만든다.
/// </summary>
public sealed class AppearanceMorphs
{
    /// <summary>파일 머리말. 형식이 바뀌면 글자를 바꾼다.</summary>
    public const string Magic = "FBR1";
    /// <summary>얼굴형을 고르면 조절값 0에서 이만큼 준다.</summary>
    private const float ShapeHalf = .5f;

    /// <summary>메시 하나가 기준점을 따라가는 표.</summary>
    public sealed class Follower
    {
        /// <summary>같은 자리의 정점끼리 같은 번호. 법선을 이어 붙이는 데 쓴다.</summary>
        public int[] Weld;
        public int WeldCount;
        internal int[] Start, Point;
        internal float[] Share;
        internal Vector3 AxisX, AxisY, AxisZ;
        /// <summary>모양 변화마다 이 메시가 따라 움직이는지.</summary>
        internal bool[] Follows;

        public int VertexCount => Weld.Length;

        /// <summary>기준점의 이동을 이 메시의 정점 이동으로 바꿔 rest에 더한다.</summary>
        public void Move(Vector3[] shift, Vector3[] rest, Vector3[] moved)
        {
            for (int i = 0; i < moved.Length; i++)
            {
                Vector3 sum = Vector3.zero;
                for (int k = Start[i]; k < Start[i + 1]; k++)
                    sum += shift[Point[k]] * Share[k];
                moved[i] = rest[i] + AxisX * sum.x + AxisY * sum.y + AxisZ * sum.z;
            }
        }
    }

    private enum Kind : byte { SliderUp, SliderDown, Choice }

    private struct Morph
    {
        public Kind Kind;
        public int Item, Option;
        public int[] Points;
        public Vector3[] Moves;
    }

    private static readonly Dictionary<TextAsset, AppearanceMorphs> Loaded = new Dictionary<TextAsset, AppearanceMorphs>();

    private readonly Dictionary<string, Follower> followers = new Dictionary<string, Follower>();
    private readonly List<Morph> morphs = new List<Morph>();

    public int PointCount { get; private set; }
    /// <summary>자료에 있지만 게임이 모르는 이름. 조절 항목을 잘못 적었을 때 찾는 데 쓴다.</summary>
    public IReadOnlyList<string> UnknownNames => unknown;
    private readonly List<string> unknown = new List<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() => Loaded.Clear();

    public static AppearanceMorphs From(TextAsset asset)
    {
        if (!Loaded.TryGetValue(asset, out AppearanceMorphs morphs))
            Loaded[asset] = morphs = new AppearanceMorphs(asset.bytes);
        return morphs;
    }

    public AppearanceMorphs(byte[] data)
    {
        using var reader = new BinaryReader(new MemoryStream(data));
        if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != Magic)
            throw new InvalidDataException("외형 변형 자료의 형식이 다릅니다. Build Assets를 다시 실행하세요.");
        int meshes = reader.ReadInt32();
        for (int m = 0; m < meshes; m++)
        {
            string name = reader.ReadString();
            int count = reader.ReadInt32();
            var follower = new Follower
            {
                AxisX = ReadVector(reader), AxisY = ReadVector(reader), AxisZ = ReadVector(reader),
                Weld = ReadInts(reader, count), Start = ReadInts(reader, count + 1)
            };
            int entries = follower.Start[count];
            follower.Point = ReadInts(reader, entries);
            follower.Share = ReadFloats(reader, entries);
            foreach (int id in follower.Weld)
                follower.WeldCount = Math.Max(follower.WeldCount, id + 1);
            followers[name] = follower;
        }
        PointCount = reader.ReadInt32();
        int morphCount = reader.ReadInt32();
        for (int m = 0; m < morphCount; m++)
        {
            string name = reader.ReadString();
            int count = reader.ReadInt32();
            int[] points = ReadInts(reader, count);
            float[] values = ReadFloats(reader, count * 3);
            var moves = new Vector3[count];
            for (int i = 0; i < count; i++)
                moves[i] = new Vector3(values[i * 3], values[i * 3 + 1], values[i * 3 + 2]);
            if (!TryName(name, out Morph morph))
            {
                unknown.Add(name);
                continue;
            }
            morph.Points = points;
            morph.Moves = moves;
            morphs.Add(morph);
        }

        var used = new bool[PointCount];
        foreach (Follower follower in followers.Values)
        {
            Array.Clear(used, 0, used.Length);
            foreach (int point in follower.Point)
                used[point] = true;
            follower.Follows = new bool[morphs.Count];
            for (int m = 0; m < morphs.Count; m++)
                follower.Follows[m] = Array.Exists(morphs[m].Points, point => used[point]);
        }
    }

    /// <summary>모양 변화의 개수. Weights가 채우는 배열의 길이다.</summary>
    public int MorphCount => morphs.Count;

    /// <summary>이 외형에서 모양 변화마다 적용할 양(0 이상)을 채운다.</summary>
    public void Weights(CharacterAppearance appearance, float[] weights)
    {
        float shape = Mathf.Clamp01(ShapeHalf + ShapeHalf * appearance.GetSlider(AppearanceSlider.FaceShapeAmount));
        for (int m = 0; m < morphs.Count; m++)
        {
            Morph morph = morphs[m];
            float amount;
            if (morph.Kind == Kind.Choice)
                amount = appearance.GetChoice((AppearanceChoice)morph.Item) != morph.Option ? 0f
                    : morph.Item == (int)AppearanceChoice.FaceShape ? shape : 1f;
            else
            {
                float value = appearance.GetSlider((AppearanceSlider)morph.Item);
                amount = morph.Kind == Kind.SliderUp ? value : -value;
            }
            weights[m] = Mathf.Max(0f, amount);
        }
    }

    /// <summary>두 외형 사이에 이 메시를 움직이는 변화가 달라졌는지.</summary>
    public static bool Differs(Follower follower, float[] before, float[] after)
    {
        for (int m = 0; m < before.Length; m++)
            if (follower.Follows[m] && before[m] != after[m])
                return true;
        return false;
    }

    /// <summary>기준점마다 움직인 거리(모델을 만든 좌표, m)를 shift에 채운다.</summary>
    public void Blend(float[] weights, Vector3[] shift)
    {
        Array.Clear(shift, 0, shift.Length);
        for (int m = 0; m < morphs.Count; m++)
        {
            float amount = weights[m];
            if (amount <= 0f)
                continue;
            Morph morph = morphs[m];
            for (int i = 0; i < morph.Points.Length; i++)
                shift[morph.Points[i]] += morph.Moves[i] * amount;
        }
    }

    /// <summary>이름은 "S:조절이름+", "S:조절이름-", "C:고르기이름:번호" 셋 중 하나다.</summary>
    private static bool TryName(string name, out Morph morph)
    {
        morph = default;
        string[] parts = name.Split(':');
        if (parts.Length == 2 && parts[0] == "S" && parts[1].Length > 1 &&
            Enum.TryParse(parts[1].Substring(0, parts[1].Length - 1), out AppearanceSlider slider))
        {
            morph.Kind = parts[1].EndsWith("+") ? Kind.SliderUp : Kind.SliderDown;
            morph.Item = (int)slider;
            return parts[1].EndsWith("+") || parts[1].EndsWith("-");
        }
        if (parts.Length == 3 && parts[0] == "C" && Enum.TryParse(parts[1], out AppearanceChoice choice) &&
            int.TryParse(parts[2], out int option))
        {
            morph.Kind = Kind.Choice;
            morph.Item = (int)choice;
            morph.Option = option;
            return true;
        }
        return false;
    }

    public bool TryGetFollower(string meshName, out Follower follower) => followers.TryGetValue(meshName, out follower);

    /// <summary>이 외형에서 기준점마다 움직인 거리를 shift에 채운다.</summary>
    public void Blend(CharacterAppearance appearance, Vector3[] shift)
    {
        var weights = new float[morphs.Count];
        Weights(appearance, weights);
        Blend(weights, shift);
    }

    private static Vector3 ReadVector(BinaryReader reader) => new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());

    private static int[] ReadInts(BinaryReader reader, int count)
    {
        var values = new int[count];
        Buffer.BlockCopy(reader.ReadBytes(count * 4), 0, values, 0, count * 4);
        return values;
    }

    private static float[] ReadFloats(BinaryReader reader, int count)
    {
        var values = new float[count];
        Buffer.BlockCopy(reader.ReadBytes(count * 4), 0, values, 0, count * 4);
        return values;
    }
}

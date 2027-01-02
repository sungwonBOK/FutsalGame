using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>만든 털 메시를 같은 모양을 쓰는 캐릭터끼리 나눠 쓴다. 쓰는 캐릭터가 없는 메시는 몇 개만 남기고 지운다.</summary>
public static class HairMeshPool
{
    /// <summary>같은 메시를 만드는 값. 조절값은 눈에 보이는 단계로 나눠 비슷한 값끼리 메시를 함께 쓴다.</summary>
    public readonly struct Key : IEquatable<Key>
    {
        private const float Steps = 10f;
        public readonly Mesh Skin;
        public readonly bool Beard;
        public readonly int Style;
        private readonly sbyte length, volume, curl, receding;

        public Key(Mesh skin, bool beard, int style, HairTweaks tweaks)
        {
            Skin = skin;
            Beard = beard;
            Style = style;
            length = Step(tweaks.Length);
            volume = Step(tweaks.Volume);
            curl = Step(tweaks.Curl);
            receding = Step(tweaks.Receding);
        }

        public HairTweaks Tweaks => new HairTweaks(length / Steps, volume / Steps, curl / Steps, receding / Steps);
        private static sbyte Step(float value) => (sbyte)Mathf.RoundToInt(value * Steps);

        public bool Equals(Key other) => Skin == other.Skin && Beard == other.Beard && Style == other.Style &&
            length == other.length && volume == other.volume && curl == other.curl && receding == other.receding;
        public override bool Equals(object other) => other is Key key && Equals(key);
        public override int GetHashCode() => HashCode.Combine(Skin, Beard, Style, length, volume, curl, receding);
    }

    public sealed class Entry
    {
        internal Key Key;
        internal int Users;
        internal long LastUsed;
        public FaceSculptSurface Surface { get; internal set; }
    }

    private const int SpareMeshes = 80;
    private static readonly Dictionary<Key, Entry> Entries = new Dictionary<Key, Entry>();
    private static readonly Dictionary<Mesh, HairScalp> Scalps = new Dictionary<Mesh, HairScalp>();
    private static long clock;

    /// <summary>에디터에서 플레이를 다시 시작해도 사라진 메시를 붙들고 있지 않게 한다.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        Entries.Clear();
        Scalps.Clear();
    }

    /// <param name="toHead">피부 메시 좌표를 머리 기준 좌표로 옮기는 행렬.</param>
    /// <param name="shirt">긴 머리가 뚫고 들어가면 안 되는 셔츠. 없으면 null.</param>
    public static Entry Acquire(Key key, string[] parts, Matrix4x4 toHead, AppearanceAssets assets, Mesh shirt)
    {
        if (!Entries.TryGetValue(key, out Entry entry) || entry.Surface.Source == null)
        {
            if (!Scalps.TryGetValue(key.Skin, out HairScalp scalp))
                Scalps[key.Skin] = scalp = new HairScalp(key.Skin, parts, toHead, assets, shirt);
            HairMeshData data = key.Beard
                ? BeardStyles.Build(scalp, BeardStyles.All[key.Style], key.Tweaks.Length)
                : HairBuilder.Build(scalp, HairStyles.All[key.Style], key.Tweaks);
            if (key.Beard)
                AttachToSkin(data, key.Skin, toHead);
            Entries[key] = entry = new Entry
            {
                Key = key,
                Surface = FaceSculptSurface.ForHair(data.Mesh, data.Anchors, key.Beard ? toHead : Matrix4x4.identity, data.SkinVertices)
            };
        }
        entry.Users++;
        entry.LastUsed = ++clock;
        return entry;
    }

    public static void Release(Entry entry)
    {
        entry.Users--;
        entry.LastUsed = ++clock;
        while (true)
        {
            Entry oldest = null;
            int spare = 0;
            foreach (Entry each in Entries.Values)
            {
                if (each.Users > 0)
                    continue;
                spare++;
                if (oldest == null || each.LastUsed < oldest.LastUsed)
                    oldest = each;
            }
            if (spare <= SpareMeshes)
                return;
            Entries.Remove(oldest.Key);
            if (Application.isPlaying) UnityEngine.Object.Destroy(oldest.Surface.Source);
            else UnityEngine.Object.DestroyImmediate(oldest.Surface.Source);
        }
    }

    /// <summary>수염이 턱과 볼의 뼈를 따라 움직이도록, 뿌리내린 피부의 뼈 가중치를 물려받게 한다.</summary>
    private static void AttachToSkin(HairMeshData data, Mesh skin, Matrix4x4 toHead)
    {
        Matrix4x4 fromHead = toHead.inverse;
        data.Mesh.vertices = Array.ConvertAll(data.Mesh.vertices, vertex => fromHead.MultiplyPoint3x4(vertex));
        data.Mesh.normals = Array.ConvertAll(data.Mesh.normals, normal => fromHead.MultiplyVector(normal).normalized);
        data.Mesh.tangents = Array.ConvertAll(data.Mesh.tangents, tangent =>
        {
            Vector3 along = fromHead.MultiplyVector(tangent).normalized;
            return new Vector4(along.x, along.y, along.z, 1f);
        });
        BoneWeight[] weights = skin.boneWeights;
        data.Mesh.boneWeights = Array.ConvertAll(data.SkinVertices, vertex => weights[vertex]);
        data.Mesh.bindposes = skin.bindposes;
        data.Mesh.RecalculateBounds();
    }
}

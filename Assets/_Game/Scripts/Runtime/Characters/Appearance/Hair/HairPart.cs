using System;
using UnityEngine;

/// <summary>한 캐릭터에 붙은 머리카락이나 수염. 나눠 쓰는 메시를 빌려 와 이 얼굴에 맞게 변형해 보여준다.</summary>
public sealed class HairPart : IDisposable
{
    private readonly FaceSculptMesh sculpted = new FaceSculptMesh();
    private readonly Action<Mesh> assign;
    private HairMeshPool.Entry entry;

    public Renderer Renderer { get; }

    private HairPart(Renderer renderer, Action<Mesh> assign, Material material)
    {
        Renderer = renderer;
        this.assign = assign;
        renderer.sharedMaterial = material;
        renderer.enabled = false;
    }

    /// <summary>머리 뼈에 통째로 붙는 머리카락.</summary>
    /// <param name="head">머리 기준 좌표를 나타내는 트랜스폼.</param>
    public static HairPart OnHead(Transform head, int layer, Material material)
    {
        var item = new GameObject("Hair") { layer = layer };
        item.transform.SetParent(head, false);
        var filter = item.AddComponent<MeshFilter>();
        return new HairPart(item.AddComponent<MeshRenderer>(), mesh => filter.sharedMesh = mesh, material);
    }

    /// <summary>턱과 볼의 뼈를 피부와 똑같이 따라가는 수염.</summary>
    public static HairPart OnSkin(SkinnedMeshRenderer skin, Material material)
    {
        var item = new GameObject("Beard") { layer = skin.gameObject.layer };
        item.transform.SetParent(skin.transform, false);
        var renderer = item.AddComponent<SkinnedMeshRenderer>();
        renderer.bones = skin.bones;
        renderer.rootBone = skin.rootBone;
        renderer.localBounds = skin.localBounds;
        renderer.quality = skin.quality;
        renderer.forceMatrixRecalculationPerRender = skin.forceMatrixRecalculationPerRender;
        return new HairPart(renderer, mesh => renderer.sharedMesh = mesh, material);
    }

    /// <param name="next">방금 빌린 메시. null이면 숨긴다.</param>
    /// <param name="stamp">조절값으로 바뀐 모양의 지문.</param>
    /// <param name="rootShift">피부 정점마다 조절값으로 움직인 거리(머리 기준). 움직이지 않았으면 null.</param>
    public void Show(HairMeshPool.Entry next, FaceSculpt sculpt, int stamp, Vector3[] rootShift)
    {
        HairMeshPool.Entry before = entry;
        entry = next;
        Renderer.enabled = next != null;
        assign(next != null ? sculpted.Show(next.Surface, sculpt, stamp, rootShift) : null);
        if (before != null)
            HairMeshPool.Release(before);
    }

    public void Dispose()
    {
        if (entry != null)
            HairMeshPool.Release(entry);
        entry = null;
        sculpted.Dispose();
    }
}

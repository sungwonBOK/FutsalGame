using System;
using UnityEngine;

/// <summary>한 캐릭터가 가진 변형된 메시. 얼굴을 빚지 않은 캐릭터는 원본 메시를 그대로 쓴다.</summary>
public sealed class FaceSculptMesh : IDisposable
{
    private readonly FaceSculpt shown = new FaceSculpt();
    private Mesh copy;
    private FaceSculptSurface copied;

    private int shownStamp;

    /// <summary>이 얼굴에 맞는 메시를 돌려준다. 바뀐 것이 없으면 다시 계산하지 않는다.</summary>
    /// <param name="stamp">조절값으로 바뀐 모양의 지문.</param>
    /// <param name="rootShift">피부 정점마다 조절값으로 움직인 거리(머리 기준). 움직이지 않았으면 null.</param>
    public Mesh Show(FaceSculptSurface surface, FaceSculpt sculpt, int stamp, Vector3[] rootShift)
    {
        if (copy == null && sculpt.IsNeutral && rootShift == null)
            return surface.Source;
        if (copy != null && copied == surface && shown.SameAs(sculpt) && shownStamp == stamp)
            return copy;
        shownStamp = stamp;

        if (copied != surface)
        {
            Dispose();
            copy = UnityEngine.Object.Instantiate(surface.Source);
            copy.hideFlags = HideFlags.HideAndDontSave;
            copy.MarkDynamic();
            copied = surface;
        }
        shown.CopyFrom(sculpt);
        surface.Deform(sculpt, copy, rootShift);
        return copy;
    }

    public void Dispose()
    {
        if (copy == null)
            return;
        if (Application.isPlaying) UnityEngine.Object.Destroy(copy);
        else UnityEngine.Object.DestroyImmediate(copy);
        copy = null;
        copied = null;
    }
}

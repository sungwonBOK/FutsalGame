using System;
using UnityEngine;

/// <summary>한 캐릭터가 가진 변형된 메시. 얼굴을 빚지 않은 캐릭터는 원본 메시를 그대로 쓴다.</summary>
public sealed class FaceSculptMesh : IDisposable
{
    private readonly FaceSculpt shown = new FaceSculpt();
    private Mesh copy;
    private FaceSculptSurface copied;

    /// <summary>이 얼굴에 맞는 메시를 돌려준다. 바뀐 것이 없으면 다시 계산하지 않는다.</summary>
    public Mesh Show(FaceSculptSurface surface, FaceSculpt sculpt)
    {
        if (copy == null ? sculpt.IsNeutral : copied == surface && shown.SameAs(sculpt))
            return copy == null ? surface.Source : copy;

        if (copied != surface)
        {
            Dispose();
            copy = UnityEngine.Object.Instantiate(surface.Source);
            copy.hideFlags = HideFlags.HideAndDontSave;
            copy.MarkDynamic();
            copied = surface;
        }
        shown.CopyFrom(sculpt);
        surface.Deform(sculpt, copy);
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

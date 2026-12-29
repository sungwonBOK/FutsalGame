using UnityEngine;

/// <summary>미리보기에서 얼굴을 잡아 끄는 동작을 편집 기록에 남긴다. 한 번 끈 것은 되돌리기 한 번에 돌아간다.</summary>
internal sealed class FaceSculptTool
{
    private readonly AppearancePreviewStage stage;
    private readonly AppearanceEditSession session;
    private FaceSculptPull pull;
    private FaceGrab grab;
    private object gesture;

    public bool Enabled { get; set; }
    public FaceSculptLayer Layer { get; set; } = FaceSculptLayer.Large;
    public bool Symmetric { get; set; } = true;

    public FaceSculptTool(AppearancePreviewStage stage, AppearanceEditSession session)
    {
        this.stage = stage;
        this.session = session;
    }

    public bool TryGrab(Vector2 point)
    {
        if (!Enabled || !stage.TryGrabFace(point, out grab))
            return false;
        // 눈동자를 잡으면 눈꺼풀까지 눈 전체가 움직여야 하므로 가장 좁은 층은 쓰지 않는다.
        FaceSculptLayer layer = grab.OnEye && Layer == FaceSculptLayer.Fine ? FaceSculptLayer.Medium : Layer;
        pull = new FaceSculptPull(session.Current.Sculpt, grab.Rest, layer, Symmetric);
        gesture = new object();
        return true;
    }

    public void PullTo(Vector2 point)
    {
        if (pull == null)
            return;
        Vector3 offset = stage.HeadOffset(grab.World, point);
        session.Edit(gesture, appearance => pull.Apply(appearance.Sculpt, offset));
    }

    public void Release() => pull = null;
}

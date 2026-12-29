using System;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 미리보기 위의 마우스를 두 동작으로 나눈다. 왼쪽 단추로 얼굴을 잡으면 당기고, 빈 곳이나 오른쪽 단추로 끌면 돌린다.
/// 위치는 미리보기의 왼쪽 아래를 (0,0), 오른쪽 위를 (1,1)로 본다.
/// </summary>
public sealed class AppearancePreviewInput : MonoBehaviour, IInitializePotentialDragHandler, IPointerDownHandler,
    IPointerUpHandler, IDragHandler, IScrollHandler, IPointerMoveHandler, IPointerExitHandler
{
    /// <summary>얼굴을 잡았으면 true를 돌려준다.</summary>
    public Func<Vector2, bool> Grabbed;
    public Action<Vector2> Pulled;
    public Action Released;
    public Action<Vector2> Turned;
    public Action<float> Scrolled;
    /// <summary>마우스가 벗어나면 null.</summary>
    public Action<Vector2?> Hovered;

    private bool pulling;

    public void OnInitializePotentialDrag(PointerEventData data) => data.useDragThreshold = false;

    public void OnPointerDown(PointerEventData data)
    {
        if (data.button == PointerEventData.InputButton.Left)
            pulling = Grabbed != null && Grabbed(Locate(data));
    }

    public void OnDrag(PointerEventData data)
    {
        Hovered?.Invoke(Locate(data));
        if (pulling && data.button == PointerEventData.InputButton.Left)
            Pulled?.Invoke(Locate(data));
        else if (!pulling)
            Turned?.Invoke(data.delta);
    }

    public void OnPointerUp(PointerEventData data)
    {
        if (!pulling || data.button != PointerEventData.InputButton.Left)
            return;
        pulling = false;
        Released?.Invoke();
    }

    public void OnScroll(PointerEventData data) => Scrolled?.Invoke(data.scrollDelta.y);
    public void OnPointerMove(PointerEventData data) => Hovered?.Invoke(Locate(data));
    public void OnPointerExit(PointerEventData data) => Hovered?.Invoke(null);

    private Vector2 Locate(PointerEventData data)
    {
        var rect = (RectTransform)transform;
        Camera camera = data.pressEventCamera != null ? data.pressEventCamera : data.enterEventCamera;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, data.position, camera, out Vector2 local);
        return new Vector2((local.x - rect.rect.x) / rect.rect.width, (local.y - rect.rect.y) / rect.rect.height);
    }
}

using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal sealed class PregameScrollSelection : MonoBehaviour, ISelectHandler
{
    private ScrollRect scroll;
    private readonly Vector3[] corners = new Vector3[4];

    public void Initialize(ScrollRect owner)
    {
        scroll = owner;
    }

    public void OnSelect(BaseEventData eventData)
    {
        float range = scroll.content.rect.height - scroll.viewport.rect.height;
        if (range <= 0)
            return;

        ((RectTransform)transform).GetWorldCorners(corners);
        float bottom = scroll.viewport.InverseTransformPoint(corners[0]).y;
        float top = scroll.viewport.InverseTransformPoint(corners[1]).y;
        Rect viewport = scroll.viewport.rect;
        float adjustment = top > viewport.yMax ? top - viewport.yMax : Mathf.Min(0, bottom - viewport.yMin);
        if (adjustment != 0)
        {
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition + adjustment / range);
        }
    }
}

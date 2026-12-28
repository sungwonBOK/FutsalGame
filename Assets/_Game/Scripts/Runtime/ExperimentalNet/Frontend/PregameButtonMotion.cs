using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>마우스를 올리거나 키보드·패드로 고른 버튼을 살짝 키우고, 누르면 줄인다.</summary>
internal sealed class PregameButtonMotion : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
{
    private const float Speed = 16f;

    private Selectable control;
    private bool hovered;
    private bool selected;
    private bool pressed;

    private void Awake()
    {
        control = GetComponent<Selectable>();

        // 왼쪽 위 기준으로 배치된 버튼이 제자리에서 커지도록 중심을 옮긴다.
        var rect = (RectTransform)transform;
        Vector2 center = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition += Vector2.Scale(rect.sizeDelta, center - rect.pivot);
        rect.pivot = center;
    }

    private void OnDisable()
    {
        hovered = selected = pressed = false;
        transform.localScale = Vector3.one;
    }

    private void Update()
    {
        float target = !control.IsInteractable() ? 1f : pressed ? 0.98f : hovered || selected ? 1.025f : 1f;
        float scale = Mathf.Lerp(transform.localScale.x, target, 1f - Mathf.Exp(-Speed * Time.unscaledDeltaTime));
        transform.localScale = new Vector3(scale, scale, 1f);
    }

    public void OnPointerEnter(PointerEventData eventData) => hovered = true;
    public void OnPointerExit(PointerEventData eventData) => hovered = pressed = false;
    public void OnPointerDown(PointerEventData eventData) => pressed = true;
    public void OnPointerUp(PointerEventData eventData) => pressed = false;
    public void OnSelect(BaseEventData eventData) => selected = true;
    public void OnDeselect(BaseEventData eventData) => selected = false;
}

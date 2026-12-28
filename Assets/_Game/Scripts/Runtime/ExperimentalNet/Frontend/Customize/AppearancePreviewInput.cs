using System;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>미리보기를 끌어서 돌리고 휠로 확대하는 입력만 전달한다.</summary>
public sealed class AppearancePreviewInput : MonoBehaviour, IDragHandler, IScrollHandler
{
    public Action<float> Dragged;
    public Action<float> Scrolled;

    public void OnDrag(PointerEventData data) => Dragged?.Invoke(data.delta.x);
    public void OnScroll(PointerEventData data) => Scrolled?.Invoke(data.scrollDelta.y);
}

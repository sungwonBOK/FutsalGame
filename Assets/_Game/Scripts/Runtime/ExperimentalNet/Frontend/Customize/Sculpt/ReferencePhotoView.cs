using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>참고 사진을 칸에 맞춰 보여주고, 끌어서 옮기거나 휠로 확대하게 한다.</summary>
internal sealed class ReferencePhotoView : MonoBehaviour, IDragHandler, IScrollHandler
{
    private const float MaxZoom = 8f;

    private ReferencePhoto photo;
    private RawImage image;
    private float zoom = 1f;

    public static ReferencePhotoView Create(RectTransform frame, ReferencePhoto photo)
    {
        frame.gameObject.AddComponent<RectMask2D>();
        Image hit = PregameControls.Solid(frame, PregameControls.Surface);
        hit.raycastTarget = true;
        var view = frame.gameObject.AddComponent<ReferencePhotoView>();
        view.photo = photo;
        RectTransform picture = PregameControls.Rect(frame, "Photo", 0, 0, 0, 0);
        picture.anchorMin = picture.anchorMax = picture.pivot = new Vector2(.5f, .5f);
        view.image = picture.gameObject.AddComponent<RawImage>();
        view.image.raycastTarget = false;
        view.Show();
        return view;
    }

    /// <summary>사진이 바뀌거나 돌아간 뒤 칸에 꽉 차지 않게 전체를 다시 맞춘다.</summary>
    public void Show()
    {
        image.enabled = photo.Texture != null;
        if (photo.Texture == null)
            return;

        zoom = 1f;
        image.texture = photo.Texture;
        Vector2 frame = ((RectTransform)transform).rect.size;
        var size = new Vector2(photo.Texture.width, photo.Texture.height);
        bool sideways = photo.QuarterTurns % 2 == 1;
        float scale = Mathf.Min(frame.x / (sideways ? size.y : size.x), frame.y / (sideways ? size.x : size.y));
        image.rectTransform.sizeDelta = size * scale;
        image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -90f * photo.QuarterTurns);
        image.rectTransform.localScale = Vector3.one;
        image.rectTransform.anchoredPosition = Vector2.zero;
    }

    public void OnDrag(PointerEventData data) =>
        image.rectTransform.anchoredPosition += data.delta / image.canvas.scaleFactor;

    public void OnScroll(PointerEventData data)
    {
        float next = Mathf.Clamp(zoom * Mathf.Pow(1.12f, data.scrollDelta.y), 1f, MaxZoom);
        image.rectTransform.anchoredPosition *= next / zoom;
        image.rectTransform.localScale = Vector3.one * next;
        zoom = next;
    }
}

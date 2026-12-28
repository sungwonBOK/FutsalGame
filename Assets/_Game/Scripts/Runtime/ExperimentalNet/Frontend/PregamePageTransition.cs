using UnityEngine;

/// <summary>새 페이지를 짧게 밀어 올리며 나타낸다. 입력은 막지 않아 빠르게 넘길 수 있다.</summary>
internal sealed class PregamePageTransition : MonoBehaviour
{
    private const float Duration = 0.18f;
    private const float Distance = 26f;

    private CanvasGroup group;
    private RectTransform rect;
    private float elapsed;

    private void Awake()
    {
        rect = (RectTransform)transform;
        group = gameObject.AddComponent<CanvasGroup>();
        Apply(0f);
    }

    private void Update()
    {
        // 페이지를 만든 프레임이 길어도 움직임이 건너뛰지 않게 한 프레임 진행량을 제한한다.
        elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.04f);
        float progress = Mathf.Clamp01(elapsed / Duration);
        Apply(progress);
        if (progress >= 1f)
            enabled = false;
    }

    private void Apply(float progress)
    {
        float eased = 1f - (1f - progress) * (1f - progress);
        group.alpha = eased;
        rect.anchoredPosition = new Vector2(0f, (eased - 1f) * Distance);
    }
}

using UnityEngine;
using UnityEngine.UI;

/// <summary>붓 크기를 보여주는 얇은 원.</summary>
[RequireComponent(typeof(CanvasRenderer))]
internal sealed class BrushRing : MaskableGraphic
{
    private const int Segments = 48;
    private const float Thickness = 2f;

    protected override void OnPopulateMesh(VertexHelper helper)
    {
        helper.Clear();
        float radius = rectTransform.rect.width * .5f;
        Color32 tint = new Color(1f, 1f, 1f, .65f) * color;
        for (int i = 0; i <= Segments; i++)
        {
            float angle = i * 2f * Mathf.PI / Segments;
            var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            helper.AddVert(direction * radius, tint, Vector2.zero);
            helper.AddVert(direction * (radius - Thickness), tint, Vector2.zero);
            if (i == Segments)
                break;
            int first = i * 2;
            helper.AddTriangle(first, first + 2, first + 1);
            helper.AddTriangle(first + 1, first + 2, first + 3);
        }
    }
}

using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
internal sealed class PregameShape : MaskableGraphic
{
    public float Slant { get; set; }
    public Color LowerColor { get; set; } = Color.white;
    public Color BorderColor { get; set; }
    public float BorderWidth { get; set; }

    protected override void OnPopulateMesh(VertexHelper vertices)
    {
        vertices.Clear();
        Rect bounds = GetPixelAdjustedRect();
        if (BorderWidth > 0)
        {
            AddQuad(vertices, bounds, BorderColor, BorderColor);
            bounds.xMin += BorderWidth;
            bounds.yMin += BorderWidth;
            bounds.xMax -= BorderWidth;
            bounds.yMax -= BorderWidth;
        }

        AddQuad(vertices, bounds, color, LowerColor);
    }

    private void AddQuad(VertexHelper vertices, Rect bounds, Color top, Color bottom)
    {
        int start = vertices.currentVertCount;
        float offset = Mathf.Min(Mathf.Abs(Slant), bounds.width * 0.45f);
        float upperOffset = Slant > 0f ? offset : 0f;
        float lowerOffset = Slant < 0f ? offset : 0f;

        vertices.AddVert(new Vector3(bounds.xMin + lowerOffset, bounds.yMin), bottom, Vector2.zero);
        vertices.AddVert(new Vector3(bounds.xMin + upperOffset, bounds.yMax), top, Vector2.up);
        vertices.AddVert(new Vector3(bounds.xMax - lowerOffset, bounds.yMax), top, Vector2.one);
        vertices.AddVert(new Vector3(bounds.xMax - upperOffset, bounds.yMin), bottom, Vector2.right);
        vertices.AddTriangle(start, start + 1, start + 2);
        vertices.AddTriangle(start + 2, start + 3, start);
    }
}

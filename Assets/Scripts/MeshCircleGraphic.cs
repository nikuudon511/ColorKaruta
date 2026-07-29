using UnityEngine;
using UnityEngine.UI;

public sealed class MeshCircleGraphic : MaskableGraphic
{
    private const int CircleSegments = 192;
    private const int DotSegments = 32;
    private const int SmileSegments = 18;

    private Color32 fillColor = Color.white;
    private Color32 outlineColor = new Color32(8, 10, 14, 255);
    private Color32 faceColor = new Color32(56, 58, 64, 190);
    private bool showFace = true;

    public Color32 FillColor
    {
        get => fillColor;
        set
        {
            fillColor = value;
            SetVerticesDirty();
        }
    }

    public Color32 FaceColor
    {
        get => faceColor;
        set
        {
            faceColor = value;
            SetVerticesDirty();
        }
    }

    public bool ShowFace
    {
        get => showFace;
        set
        {
            showFace = value;
            SetVerticesDirty();
        }
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();

        Rect rect = rectTransform.rect;
        Vector2 center = rect.center;
        float radius = Mathf.Min(rect.width, rect.height) * 0.5f;
        if (radius <= 0f)
        {
            return;
        }

        float outerRadius = radius * 0.98f;
        float outlineRadius = radius * 0.88f;
        float fillRadius = radius * 0.78f;
        var transparentOutline = outlineColor;
        transparentOutline.a = 0;

        AddCircleFill(vh, center, fillRadius, fillColor, CircleSegments);
        AddRing(vh, center, fillRadius, outlineRadius, fillColor, outlineColor, CircleSegments);
        AddRing(vh, center, outlineRadius, outerRadius, outlineColor, transparentOutline, CircleSegments);

        if (!showFace)
        {
            return;
        }

        float eyeRadius = radius * 0.055f;
        AddCircleFill(vh, center + new Vector2(-radius * 0.19f, radius * 0.1f), eyeRadius, faceColor, DotSegments);
        AddCircleFill(vh, center + new Vector2(radius * 0.19f, radius * 0.1f), eyeRadius, faceColor, DotSegments);

        for (int i = 0; i < 7; i++)
        {
            float t = i / 6f;
            float angle = Mathf.Lerp(205f, 335f, t) * Mathf.Deg2Rad;
            var point = center + new Vector2(Mathf.Cos(angle) * radius * 0.23f, Mathf.Sin(angle) * radius * 0.16f - radius * 0.02f);
            AddCircleFill(vh, point, radius * 0.035f, faceColor, SmileSegments);
        }
    }

    private static void AddCircleFill(VertexHelper vh, Vector2 center, float radius, Color32 color, int segments)
    {
        int centerIndex = vh.currentVertCount;
        AddVertex(vh, center, color);

        for (int i = 0; i < segments; i++)
        {
            float angle = Mathf.PI * 2f * i / segments;
            AddVertex(vh, center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, color);
        }

        for (int i = 0; i < segments; i++)
        {
            int next = i == segments - 1 ? 1 : i + 2;
            vh.AddTriangle(centerIndex, centerIndex + next, centerIndex + i + 1);
        }
    }

    private static void AddRing(VertexHelper vh, Vector2 center, float innerRadius, float outerRadius, Color32 innerColor, Color32 outerColor, int segments)
    {
        int startIndex = vh.currentVertCount;
        for (int i = 0; i < segments; i++)
        {
            float angle = Mathf.PI * 2f * i / segments;
            var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            AddVertex(vh, center + direction * innerRadius, innerColor);
            AddVertex(vh, center + direction * outerRadius, outerColor);
        }

        for (int i = 0; i < segments; i++)
        {
            int currentInner = startIndex + i * 2;
            int currentOuter = currentInner + 1;
            int nextInner = startIndex + ((i + 1) % segments) * 2;
            int nextOuter = nextInner + 1;
            vh.AddTriangle(currentInner, nextOuter, currentOuter);
            vh.AddTriangle(currentInner, nextInner, nextOuter);
        }
    }

    private static void AddVertex(VertexHelper vh, Vector2 position, Color32 color)
    {
        var vertex = UIVertex.simpleVert;
        vertex.position = position;
        vertex.color = color;
        vh.AddVert(vertex);
    }
}

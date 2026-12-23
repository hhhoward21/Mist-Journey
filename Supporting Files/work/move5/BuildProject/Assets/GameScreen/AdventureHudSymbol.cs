using UnityEngine;
using UnityEngine.UI;

// Small vector graphics stay sharp at every Canvas scale.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class AdventureHudSymbol : MaskableGraphic
{
    public enum Shape { Grid, Close }

    public Shape shape;
    private VertexHelper mesh;
    private Rect rect;

    protected override void OnPopulateMesh(VertexHelper vertices)
    {
        vertices.Clear();
        mesh = vertices;
        rect = GetPixelAdjustedRect();
        switch (shape)
        {
            case Shape.Grid:
                for (int i = 0; i <= 8; ++i)
                {
                    float p = i / 8f;
                    float w = i == 4 ? .0085f : .0053f;
                    Stroke(new Vector2(p, 0), new Vector2(p, 1), w);
                    Stroke(new Vector2(0, p), new Vector2(1, p), w);
                }
                Ring(.5f, .5f, .027f, .006f);
                break;
            case Shape.Close:
                Path(.065f, .22f,.22f, .78f,.78f);
                Path(.065f, .22f,.78f, .78f,.22f);
                break;
        }
        mesh = null;
    }

    private Vector2 Point(Vector2 p) => new Vector2(rect.xMin + p.x * rect.width, rect.yMin + p.y * rect.height);

    private void Stroke(Vector2 a, Vector2 b, float width)
    {
        Vector2 start = Point(a), end = Point(b), d = (end - start).normalized;
        Vector2 normal = new Vector2(-d.y, d.x) * (width * Mathf.Min(rect.width, rect.height) * .5f);
        int index = mesh.currentVertCount;
        mesh.AddVert(start + normal, color, Vector2.zero);
        mesh.AddVert(end + normal, color, Vector2.zero);
        mesh.AddVert(end - normal, color, Vector2.zero);
        mesh.AddVert(start - normal, color, Vector2.zero);
        mesh.AddTriangle(index, index + 1, index + 2);
        mesh.AddTriangle(index, index + 2, index + 3);
    }

    private void Path(float width, params float[] points)
    {
        for (int i = 2; i < points.Length; i += 2)
            Stroke(new Vector2(points[i-2], points[i-1]), new Vector2(points[i], points[i+1]), width);
    }

    private void Ring(float x, float y, float radius, float width)
    {
        Vector2 center = new Vector2(x,y), previous = center + Vector2.right * radius;
        for (int i = 1; i <= 40; i++)
        {
            float a = i * Mathf.PI / 20;
            Vector2 next = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
            Stroke(previous, next, width);
            previous = next;
        }
    }
}

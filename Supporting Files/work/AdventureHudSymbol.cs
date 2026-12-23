using UnityEngine;
using UnityEngine.UI;

// Small vector graphics stay sharp at every Canvas scale.
public sealed class AdventureHudSymbol : MaskableGraphic
{
    public enum Shape { Compass, Bag, Grid, Player, Close }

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
            case Shape.Compass:
                Ring(0.5f, 0.5f, .405f, .028f);
                Ring(0.5f, 0.5f, .34f, .012f);
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4;
                    Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    Stroke(Vector2.one * .5f + d * .29f, Vector2.one * .5f + d * .385f, .019f);
                }
                Fill(.72f, .78f, .535f, .445f, .445f, .52f);
                Stroke(new Vector2(.445f,.52f), new Vector2(.28f,.22f), .022f);
                Stroke(new Vector2(.28f,.22f), new Vector2(.535f,.445f), .022f);
                break;
            case Shape.Bag:
                Path(.032f, .22f,.65f, .28f,.76f, .72f,.76f, .78f,.65f, .82f,.26f,
                     .75f,.19f, .25f,.19f, .18f,.26f, .22f,.65f);
                Path(.034f, .36f,.76f, .39f,.87f, .44f,.91f, .56f,.91f, .61f,.87f, .64f,.76f);
                Path(.024f, .22f,.65f, .34f,.56f, .66f,.56f, .78f,.65f);
                Path(.025f, .32f,.31f, .33f,.47f, .67f,.47f, .68f,.31f, .32f,.31f);
                Path(.028f, .46f,.57f, .46f,.50f, .54f,.50f, .54f,.57f);
                break;
            case Shape.Grid:
                for (int i = 0; i <= 8; ++i)
                {
                    float p = i / 8f;
                    float w = i == 4 ? .005f : .002f;
                    Stroke(new Vector2(p, 0), new Vector2(p, 1), w);
                    Stroke(new Vector2(0, p), new Vector2(1, p), w);
                }
                Ring(.5f, .5f, .027f, .006f);
                break;
            case Shape.Player:
                Fill(.5f, .98f, .68f, .18f, .5f, .34f);
                Fill(.5f, .98f, .5f, .34f, .32f, .18f);
                break;
            case Shape.Close:
                Path(.065f, .22f,.22f, .78f,.78f);
                Path(.065f, .22f,.78f, .78f,.22f);
                break;
        }
        mesh = null;
    }

    private Vector2 Point(Vector2 p) => new Vector2(rect.xMin + p.x * rect.width, rect.yMin + p.y * rect.height);

    private void Fill(float ax, float ay, float bx, float by, float cx, float cy)
    {
        int index = mesh.currentVertCount;
        mesh.AddVert(Point(new Vector2(ax, ay)), color, Vector2.zero);
        mesh.AddVert(Point(new Vector2(bx, by)), color, Vector2.zero);
        mesh.AddVert(Point(new Vector2(cx, cy)), color, Vector2.zero);
        mesh.AddTriangle(index, index + 1, index + 2);
    }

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

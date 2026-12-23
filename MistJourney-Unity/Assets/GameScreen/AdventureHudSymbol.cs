using UnityEngine;
using UnityEngine.UI;

// Small vector graphics stay sharp at every Canvas scale.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class AdventureHudSymbol : MaskableGraphic
{
    public enum Shape { Disc, Close, Gear, Shard, Vignette }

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
            case Shape.Shard:
                mesh.AddVert(Point(new Vector2(.5f,1)), Color.white, Vector2.zero);
                mesh.AddVert(Point(new Vector2(.16f,.52f)), color, Vector2.zero);
                mesh.AddVert(Point(new Vector2(.5f,0)), color * new Color(.4f,.5f,.6f), Vector2.zero);
                mesh.AddVert(Point(new Vector2(.84f,.52f)), color, Vector2.zero);
                mesh.AddVert(Point(new Vector2(.5f,.42f)), Color.Lerp(color, Color.white, .55f), Vector2.zero);
                for (int i=0; i<4; i++) mesh.AddTriangle(i, (i+1)%4, 4);
                break;
            case Shape.Gear:
                // Eight teeth around a circular opening.
                for (int i = 0; i <= 48; i++)
                {
                    float angle = (i - 1.5f) * Mathf.PI / 24;
                    Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    float radius = i % 6 == 1 || i % 6 == 2 ? .48f : .36f;
                    mesh.AddVert(rect.center + direction * (rect.width * .16f), color, Vector2.zero);
                    mesh.AddVert(rect.center + direction * (rect.width * radius), color, Vector2.zero);
                    if (i == 0) continue;
                    int j = 2 * i;
                    mesh.AddTriangle(j - 2, j, j + 1);
                    mesh.AddTriangle(j - 2, j + 1, j - 1);
                }
                break;
            case Shape.Disc:
                mesh.AddVert(rect.center, color, Vector2.zero);
                for (int i = 0; i <= 64; ++i)
                {
                    float a = i * Mathf.PI / 32;
                    mesh.AddVert(rect.center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (.5f * rect.width),
                        color, Vector2.zero);
                    if (i != 0) mesh.AddTriangle(0, i + 1, i);
                }
                break;
            case Shape.Vignette:
                // A transparent centre keeps facial features clear inside the warm brass rim.
                for (int j = 0; j <= 64; j++)
                {
                    float theta = j * Mathf.PI / 32;
                    var v = new Vector2(Mathf.Cos(theta), Mathf.Sin(theta)) * (.5f * rect.width);
                    mesh.AddVert(rect.center + v * .54f, Color.clear, Vector2.zero);
                    mesh.AddVert(rect.center + v * .95f, new Color32(3, 17, 21, 103), Vector2.zero);
                    mesh.AddVert(rect.center + v, new Color32(255, 209, 114, 137), Vector2.zero);
                    if (j == 0) continue;
                    for (int band = 0; band < 2; band++)
                    {
                        int k = (j-1)*3 + band;
                        mesh.AddTriangle(k, k+3, k+4);
                        mesh.AddTriangle(k, k+4, k+1);
                    }
                }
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
}

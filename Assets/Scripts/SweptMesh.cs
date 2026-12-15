using UnityEngine;

namespace PolarRun
{
    internal static class SweptMesh
    {
        public static Mesh Plate(Vector2 size, float depth, float radius, float bevel)
        {
            const int quarter = 5;
            const int count = quarter * 4;
            var vertices = new Vector3[count * 4 + 2];
            var indices = new int[count * 24];
            float[] z = { -depth / 2f, -depth / 2f + bevel, depth / 2f - bevel, depth / 2f };
            for (int ring = 0; ring < 4; ring++)
            {
                float inset = ring == 0 || ring == 3 ? bevel : 0f;
                for (int i = 0; i < count; i++)
                {
                    int corner = i / quarter;
                    float angle = (corner + (i % quarter) / (float)(quarter - 1)) * Mathf.PI / 2f;
                    Vector2 center = new Vector2(corner == 0 || corner == 3 ? 1 : -1,
                        corner < 2 ? 1 : -1);
                    Vector2 pointOnEdge = Vector2.Scale(center, size / 2f - Vector2.one * radius) +
                        (radius - inset) * new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    vertices[ring * count + i] = new Vector3(pointOnEdge.x, pointOnEdge.y, z[ring]);
                }
            }

            vertices[count * 4] = new Vector3(0, 0, z[0]);
            vertices[count * 4 + 1] = new Vector3(0, 0, z[3]);
            int index = 0;
            for (int i = 0; i < count; i++)
            {
                int next = (i + 1) % count;
                Triangle(indices, ref index, count * 4, next, i);
                for (int ring = 0; ring < 3; ring++)
                {
                    int first = ring * count;
                    Triangle(indices, ref index, first + i, first + next, first + count + i);
                    Triangle(indices, ref index, first + next, first + count + next, first + count + i);
                }
                Triangle(indices, ref index, count * 4 + 1, count * 3 + i, count * 3 + next);
            }
            return Make("Rounded bevel", vertices, indices);
        }

        public static Mesh Tube(Vector3[] path, float radius, int sides = 10)
        {
            var vertices = new Vector3[path.Length * sides];
            var indices = new int[(path.Length - 1) * sides * 6];
            int index = 0;
            for (int ring = 0; ring < path.Length; ring++)
            {
                Vector3 tangent = (path[Mathf.Min(path.Length - 1, ring + 1)] - path[Mathf.Max(0, ring - 1)]).normalized;
                // All cabin sweeps lie near the transverse plane.
                Vector3 across = Vector3.Cross(tangent, Vector3.forward).normalized;
                Vector3 normal = Vector3.Cross(tangent, across);
                for (int side = 0; side < sides; side++)
                {
                    float angle = side * Mathf.PI * 2f / sides;
                    int first = ring * sides;
                    vertices[first + side] = path[ring] + radius * (across * Mathf.Cos(angle) + normal * Mathf.Sin(angle));
                    if (ring == path.Length - 1)
                        continue;
                    int next = (side + 1) % sides;
                    Triangle(indices, ref index, first + side, first + next, first + sides + side);
                    Triangle(indices, ref index, first + next, first + sides + next, first + sides + side);
                }
            }
            return Make("Swept tube", vertices, indices);
        }

        private static Mesh Make(string name, Vector3[] vertices, int[] indices)
        {
            var mesh = new Mesh { name = name, vertices = vertices, triangles = indices };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void Triangle(int[] indices, ref int index, int a, int b, int c)
        {
            indices[index++] = a;
            indices[index++] = b;
            indices[index++] = c;
        }
    }
}

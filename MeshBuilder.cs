using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ZombieSurvival
{
    public class Mesh
    {
        public VertexBuffer VB;
        public IndexBuffer IB;
        public int Triangles;
        public Texture2D Texture;

        public void Draw(GraphicsDevice gd)
        {
            gd.SetVertexBuffer(VB);
            gd.Indices = IB;
            gd.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, Triangles);
        }
    }

    /// <summary>
    /// Collects boxes / cylinders into one vertex buffer.
    /// tile &gt; 0  : UVs are world-space (texture repeats every 'tile' metres, no stretching).
    /// tile &lt;= 0 : every face gets the whole 0..1 texture (good for crates).
    /// </summary>
    public class MeshBuilder
    {
        readonly List<VertexPositionNormalTexture> v = new List<VertexPositionNormalTexture>();
        readonly List<short> idx = new List<short>();

        public void AddBox(Vector3 mn, Vector3 mx, float tile)
        {
            Vector3[] c =
            {
                new Vector3(mn.X, mn.Y, mn.Z), new Vector3(mx.X, mn.Y, mn.Z),
                new Vector3(mx.X, mx.Y, mn.Z), new Vector3(mn.X, mx.Y, mn.Z),
                new Vector3(mn.X, mn.Y, mx.Z), new Vector3(mx.X, mn.Y, mx.Z),
                new Vector3(mx.X, mx.Y, mx.Z), new Vector3(mn.X, mx.Y, mx.Z)
            };
            Quad(c[4], c[5], c[6], c[7], Vector3.UnitZ, mn, mx, tile);   // +Z
            Quad(c[1], c[0], c[3], c[2], -Vector3.UnitZ, mn, mx, tile);  // -Z
            Quad(c[5], c[1], c[2], c[6], Vector3.UnitX, mn, mx, tile);   // +X
            Quad(c[0], c[4], c[7], c[3], -Vector3.UnitX, mn, mx, tile);  // -X
            Quad(c[3], c[7], c[6], c[2], Vector3.UnitY, mn, mx, tile);   // top
            Quad(c[0], c[1], c[5], c[4], -Vector3.UnitY, mn, mx, tile);  // bottom
        }

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Vector3 mn, Vector3 mx, float tile)
        {
            short s = (short)v.Count;
            v.Add(new VertexPositionNormalTexture(a, n, UV(a, n, mn, mx, tile)));
            v.Add(new VertexPositionNormalTexture(b, n, UV(b, n, mn, mx, tile)));
            v.Add(new VertexPositionNormalTexture(c, n, UV(c, n, mn, mx, tile)));
            v.Add(new VertexPositionNormalTexture(d, n, UV(d, n, mn, mx, tile)));
            idx.Add(s); idx.Add((short)(s + 1)); idx.Add((short)(s + 2));
            idx.Add(s); idx.Add((short)(s + 2)); idx.Add((short)(s + 3));
        }

        static Vector2 UV(Vector3 p, Vector3 n, Vector3 mn, Vector3 mx, float tile)
        {
            if (MathF.Abs(n.X) > 0.5f)
            {
                if (tile > 0f) return new Vector2(p.Z / tile, -p.Y / tile);
                return new Vector2((p.Z - mn.Z) / (mx.Z - mn.Z), 1f - (p.Y - mn.Y) / (mx.Y - mn.Y));
            }
            if (MathF.Abs(n.Z) > 0.5f)
            {
                if (tile > 0f) return new Vector2(p.X / tile, -p.Y / tile);
                return new Vector2((p.X - mn.X) / (mx.X - mn.X), 1f - (p.Y - mn.Y) / (mx.Y - mn.Y));
            }
            if (tile > 0f) return new Vector2(p.X / tile, p.Z / tile);
            return new Vector2((p.X - mn.X) / (mx.X - mn.X), (p.Z - mn.Z) / (mx.Z - mn.Z));
        }

        /// <summary>Upright cylinder (used for barrels). The texture wraps once around.</summary>
        public void AddCylinder(float cx, float cz, float r, float y0, float h, int segs)
        {
            for (int i = 0; i < segs; i++)
            {
                float a0 = i * MathF.PI * 2f / segs;
                float a1 = (i + 1) * MathF.PI * 2f / segs;
                Vector3 n0 = new Vector3(MathF.Cos(a0), 0, MathF.Sin(a0));
                Vector3 n1 = new Vector3(MathF.Cos(a1), 0, MathF.Sin(a1));
                float u0 = (float)i / segs, u1 = (float)(i + 1) / segs;
                short s = (short)v.Count;
                v.Add(new VertexPositionNormalTexture(new Vector3(cx + n0.X * r, y0, cz + n0.Z * r), n0, new Vector2(u0, 1f)));
                v.Add(new VertexPositionNormalTexture(new Vector3(cx + n0.X * r, y0 + h, cz + n0.Z * r), n0, new Vector2(u0, 0f)));
                v.Add(new VertexPositionNormalTexture(new Vector3(cx + n1.X * r, y0 + h, cz + n1.Z * r), n1, new Vector2(u1, 0f)));
                v.Add(new VertexPositionNormalTexture(new Vector3(cx + n1.X * r, y0, cz + n1.Z * r), n1, new Vector2(u1, 1f)));
                idx.Add(s); idx.Add((short)(s + 1)); idx.Add((short)(s + 2));
                idx.Add(s); idx.Add((short)(s + 2)); idx.Add((short)(s + 3));
            }

            // top cap
            short c = (short)v.Count;
            v.Add(new VertexPositionNormalTexture(new Vector3(cx, y0 + h, cz), Vector3.UnitY, new Vector2(0.5f, 0.5f)));
            for (int i = 0; i <= segs; i++)
            {
                float a = i * MathF.PI * 2f / segs;
                v.Add(new VertexPositionNormalTexture(
                    new Vector3(cx + MathF.Cos(a) * r, y0 + h, cz + MathF.Sin(a) * r),
                    Vector3.UnitY,
                    new Vector2(0.5f + 0.5f * MathF.Cos(a), 0.5f + 0.5f * MathF.Sin(a))));
            }
            for (int i = 0; i < segs; i++)
            {
                idx.Add(c); idx.Add((short)(c + 1 + i)); idx.Add((short)(c + 2 + i));
            }
        }

        public Mesh Build(GraphicsDevice gd, Texture2D tex)
        {
            if (v.Count == 0) return null;
            if (v.Count > short.MaxValue) throw new InvalidOperationException("Mesh too large for 16-bit indices.");

            var vb = new VertexBuffer(gd, typeof(VertexPositionNormalTexture), v.Count, BufferUsage.WriteOnly);
            vb.SetData(v.ToArray());
            var ib = new IndexBuffer(gd, IndexElementSize.SixteenBits, idx.Count, BufferUsage.WriteOnly);
            ib.SetData(idx.ToArray());
            return new Mesh { VB = vb, IB = ib, Triangles = idx.Count / 3, Texture = tex };
        }
    }
}

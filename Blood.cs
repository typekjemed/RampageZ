using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ZombieSurvival
{
    public partial class ZombieGame
    {
        const int MaxDecals = 240;
        readonly List<Decal> decals = new List<Decal>();

        void AddDecal(Vector3 pos, Vector3 normal, float size)
        {
            if (decals.Count >= MaxDecals) decals.RemoveAt(0);
            decals.Add(new Decal { Pos = pos, Normal = normal, Size = size, Rot = Rand(0f, MathF.PI * 2f), Variant = rng.Next(2) });
        }

        /// <summary>The face of a box that a point on its surface belongs to.</summary>
        static Vector3 BoxNormal(BoundingBox c, Vector3 p)
        {
            float dMinX = MathF.Abs(p.X - c.Min.X), dMaxX = MathF.Abs(p.X - c.Max.X);
            float dMinY = MathF.Abs(p.Y - c.Min.Y), dMaxY = MathF.Abs(p.Y - c.Max.Y);
            float dMinZ = MathF.Abs(p.Z - c.Min.Z), dMaxZ = MathF.Abs(p.Z - c.Max.Z);
            float m = MathF.Min(MathF.Min(MathF.Min(dMinX, dMaxX), MathF.Min(dMinY, dMaxY)), MathF.Min(dMinZ, dMaxZ));
            if (m == dMinX) return -Vector3.UnitX;
            if (m == dMaxX) return Vector3.UnitX;
            if (m == dMinY) return -Vector3.UnitY;
            if (m == dMaxY) return Vector3.UnitY;
            if (m == dMinZ) return -Vector3.UnitZ;
            return Vector3.UnitZ;
        }

        /// <summary>
        /// Blood where a zombie was hit: a splatter on any wall within a few metres behind it (bigger the closer the wall),
        /// plus spots on the floor in the direction of the shot.
        /// </summary>
        void SpawnBlood(Zombie z, Vector3 dir, bool head, bool kill)
        {
            Vector3 d = dir;
            if (d.LengthSquared() < 1e-6f) return;
            d.Normalize();
            Vector3 origin = new Vector3(z.Pos.X, z.Pos.Y + (head ? 1.78f : 1.25f), z.Pos.Z);

            // wall behind the zombie
            var ray = new Ray(origin, d);
            float bestD = 4.0f;
            BoundingBox hitBox = default(BoundingBox);
            bool found = false;
            foreach (BoundingBox c in solids)
            {
                float? t = ray.Intersects(c);
                if (t.HasValue && t.Value > 0.1f && t.Value < bestD) { bestD = t.Value; hitBox = c; found = true; }
            }

            if (found)
            {
                Vector3 p = origin + d * bestD;
                Vector3 n = BoxNormal(hitBox, p);
                float closeness = 1f - bestD / 4f;                 // 1 = right up against the wall
                float size = 0.5f + closeness * 0.9f;
                if (kill) size *= 1.2f;
                AddDecal(p + n * 0.012f, n, size);

                Vector3 helper = MathF.Abs(n.Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY;
                Vector3 t1 = Vector3.Normalize(Vector3.Cross(helper, n));
                Vector3 t2 = Vector3.Cross(n, t1);
                int drops = (kill ? 5 : 2) + (int)(closeness * 3f);
                float spread = 0.5f + closeness;
                for (int i = 0; i < drops; i++)
                {
                    Vector3 q = p + t1 * (Rand(-0.7f, 0.7f) * spread) + t2 * (Rand(-0.7f, 0.7f) * spread) + n * 0.012f;
                    AddDecal(q, n, Rand(0.15f, 0.4f));
                }
            }

            // floor
            int g = kill ? 3 : 1;
            for (int i = 0; i < g; i++)
            {
                float dist = Rand(0.1f, 1.4f);
                float gx = z.Pos.X + d.X * dist + Rand(-0.3f, 0.3f);
                float gz = z.Pos.Z + d.Z * dist + Rand(-0.3f, 0.3f);
                float gy = SurfaceHeight(gx, gz, z.Pos.Y + 0.4f) + 0.014f;
                AddDecal(new Vector3(gx, gy, gz), Vector3.UnitY, Rand(0.35f, 0.9f));
            }
            if (kill)
            {
                float py = SurfaceHeight(z.Pos.X, z.Pos.Z, z.Pos.Y + 0.4f) + 0.016f;
                AddDecal(new Vector3(z.Pos.X, py, z.Pos.Z), Vector3.UnitY, Rand(1.0f, 1.5f));
            }
        }

        void DrawDecals()
        {
            if (decals.Count == 0) return;

            GraphicsDevice.BlendState = BlendState.AlphaBlend;           // the blood textures are premultiplied
            GraphicsDevice.DepthStencilState = DepthStencilState.DepthRead;
            fx.FogEnabled = true;
            fx.LightingEnabled = true;

            foreach (Decal dc in decals)
            {
                Vector3 n = dc.Normal;
                Vector3 helper = MathF.Abs(n.Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY;
                Vector3 x = Vector3.Normalize(Vector3.Cross(helper, n));
                Vector3 y = Vector3.Cross(n, x);
                Matrix basis = new Matrix(x.X, x.Y, x.Z, 0f, y.X, y.Y, y.Z, 0f, n.X, n.Y, n.Z, 0f, 0f, 0f, 0f, 1f);
                Matrix world = Matrix.CreateScale(dc.Size, dc.Size, 0.004f) * Matrix.CreateRotationZ(dc.Rot) * basis * Matrix.CreateTranslation(dc.Pos);
                DrawCubeWorld(world, dc.Variant == 0 ? texBlood1 : texBlood2, Color.White);
            }

            GraphicsDevice.BlendState = BlendState.Opaque;
            GraphicsDevice.DepthStencilState = DepthStencilState.Default;
        }
    }
}

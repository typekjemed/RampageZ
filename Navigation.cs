using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ZombieSurvival
{
    public partial class ZombieGame
    {
        const float Cell = 0.8f;       // navigation grid cell size (metres)
        const float StepUp = 0.6f;     // how high you can step up without jumping

        int N;
        readonly bool[][] blockedL = new bool[3][];    // one grid per level: ground, upper floor, roof
        readonly float[][] distL = new float[3][];
        float flowT;
        bool flowDirty = true;
        int flowLayer;
        readonly PriorityQueue<int, float> pq = new PriorityQueue<int, float>();
        static readonly int[] DX = { 1, -1, 0, 0, 1, 1, -1, -1 };
        static readonly int[] DZ = { 0, 0, 1, -1, 1, -1, 1, -1 };

        void BuildNav()
        {
            N = (int)MathF.Round(ArenaHalf * 2f / Cell);
            for (int l = 0; l < 3; l++)
            {
                blockedL[l] = new bool[N * N];
                distL[l] = new float[N * N];
            }
            RebuildNav();
        }

        /// <summary>Which level a height belongs to (stairs split at their halfway point).</summary>
        static int LevelOf(float y)
        {
            return y < 2.45f ? 0 : (y < 7.35f ? 1 : 2);
        }

        /// <summary>Does a solid box get in the way of something standing at feetY?</summary>
        static bool Relevant(BoundingBox c, float feetY)
        {
            return c.Max.Y > feetY + 0.35f && c.Min.Y < feetY + EntityTop;
        }

        bool HasFloor(int layer, float x, float z)
        {
            if (layer == 0) return true;
            return MathF.Abs(x) <= 31.8f && MathF.Abs(z) <= 31.8f;
        }

        /// <summary>Stair footprints are a ramp (or a hole) on the two levels they connect, so they are not walkable grid cells.</summary>
        bool InStairRect(int layer, float x, float z, float inflate)
        {
            if (layer < 2 && stairs[layer].ContainsInflated(x, z, inflate)) return true;
            if (layer > 0 && stairs[layer - 1].ContainsInflated(x, z, inflate)) return true;
            return false;
        }

        /// <summary>Recomputes which grid cells are blocked (call when a door opens or a barricade falls / is repaired).</summary>
        void RebuildNav()
        {
            const float inflate = 0.55f;   // zombie radius + margin
            for (int layer = 0; layer < 3; layer++)
            {
                float fy = LayerY[layer];
                var obs = new List<BoundingBox>();
                foreach (BoundingBox s in solids)
                    if (Relevant(s, fy)) obs.Add(s);
                if (layer == 0)
                    foreach (Barricade br in barricades)
                        if (br.Count > 0) obs.Add(br.Box);

                bool[] blk = blockedL[layer];
                for (int i = 0; i < blk.Length; i++)
                {
                    Vector3 c = CellCenter(i);
                    bool hit = !HasFloor(layer, c.X, c.Z) || InStairRect(layer, c.X, c.Z, inflate);
                    if (!hit)
                    {
                        foreach (BoundingBox b in obs)
                        {
                            float dx = MathF.Max(MathF.Max(b.Min.X - c.X, 0f), c.X - b.Max.X);
                            float dz = MathF.Max(MathF.Max(b.Min.Z - c.Z, 0f), c.Z - b.Max.Z);
                            if (dx * dx + dz * dz < inflate * inflate) { hit = true; break; }
                        }
                    }
                    blk[i] = hit;
                }
                Array.Fill(distL[layer], float.MaxValue);
            }
            flowDirty = true;
        }

        int CellOf(Vector3 p)
        {
            int cx = Math.Clamp((int)((p.X + ArenaHalf) / Cell), 0, N - 1);
            int cz = Math.Clamp((int)((p.Z + ArenaHalf) / Cell), 0, N - 1);
            return cz * N + cx;
        }

        Vector3 CellCenter(int idx)
        {
            int cx = idx % N, cz = idx / N;
            return new Vector3((cx + 0.5f) * Cell - ArenaHalf, 0f, (cz + 0.5f) * Cell - ArenaHalf);
        }

        int NearestFree(int layer, int idx)
        {
            bool[] blk = blockedL[layer];
            if (!blk[idx]) return idx;
            int cx = idx % N, cz = idx / N;
            for (int r = 1; r <= 8; r++)
            {
                float bestD = float.MaxValue;
                int bi = -1;
                for (int dz = -r; dz <= r; dz++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dz)) != r) continue;
                        int nx = cx + dx, nz = cz + dz;
                        if (nx < 0 || nz < 0 || nx >= N || nz >= N) continue;
                        int ni = nz * N + nx;
                        if (blk[ni]) continue;
                        float d = dx * dx + dz * dz;
                        if (d < bestD) { bestD = d; bi = ni; }
                    }
                }
                if (bi >= 0) return bi;
            }
            return -1;
        }

        /// <summary>Dijkstra from a target cell outwards on one level; every zombie on that level then just walks "downhill".</summary>
        void ComputeFlow(int layer, Vector3 target)
        {
            bool[] blk = blockedL[layer];
            float[] dist = distL[layer];
            Array.Fill(dist, float.MaxValue);
            int src = NearestFree(layer, CellOf(target));
            if (src < 0) return;

            dist[src] = 0f;
            pq.Clear();
            pq.Enqueue(src, 0f);
            while (pq.TryDequeue(out int cell, out float d))
            {
                if (d > dist[cell]) continue;
                int cx = cell % N, cz = cell / N;
                for (int k = 0; k < 8; k++)
                {
                    int nx = cx + DX[k], nz = cz + DZ[k];
                    if (nx < 0 || nz < 0 || nx >= N || nz >= N) continue;
                    int ni = nz * N + nx;
                    if (blk[ni]) continue;
                    bool diag = k >= 4;
                    if (diag && (blk[cz * N + nx] || blk[nz * N + cx])) continue;   // no corner cutting
                    float nd = d + (diag ? 1.4142f : 1f);
                    if (nd < dist[ni]) { dist[ni] = nd; pq.Enqueue(ni, nd); }
                }
            }
        }

        Vector3 FlowDirection(Zombie z)
        {
            bool[] blk = blockedL[z.Layer];
            float[] dist = distL[z.Layer];
            int idx = CellOf(z.Pos);
            int cx = idx % N, cz = idx / N;
            bool lost = blk[idx] || dist[idx] == float.MaxValue;
            int rad = lost ? 2 : 1;
            float best = lost ? float.MaxValue : dist[idx];
            int bi = -1;
            for (int dz = -rad; dz <= rad; dz++)
            {
                for (int dx = -rad; dx <= rad; dx++)
                {
                    int nx = cx + dx, nz = cz + dz;
                    if (nx < 0 || nz < 0 || nx >= N || nz >= N) continue;
                    int ni = nz * N + nx;
                    if (blk[ni]) continue;
                    if (dist[ni] < best) { best = dist[ni]; bi = ni; }
                }
            }
            if (bi < 0) return Vector3.Zero;
            Vector3 d = CellCenter(bi) - z.Pos;
            d.Y = 0f;
            if (d.LengthSquared() < 1e-4f) return Vector3.Zero;
            d.Normalize();
            return d;
        }

        // ------------------------------------------------------------ line of sight

        static bool Clip(float p, float q, ref float t0, ref float t1)
        {
            if (MathF.Abs(p) < 1e-8f) return q >= 0f;
            float t = q / p;
            if (p < 0f) { if (t > t1) return false; if (t > t0) t0 = t; }
            else { if (t < t0) return false; if (t < t1) t1 = t; }
            return true;
        }

        static bool SegHitsRect(float ax, float az, float bx, float bz, float x0, float z0, float x1, float z1)
        {
            float dx = bx - ax, dz = bz - az, t0 = 0f, t1 = 1f;
            return Clip(-dx, ax - x0, ref t0, ref t1) && Clip(dx, x1 - ax, ref t0, ref t1) &&
                   Clip(-dz, az - z0, ref t0, ref t1) && Clip(dz, z1 - az, ref t0, ref t1);
        }

        /// <summary>True if the straight ground line a-b doesn't touch any obstacle (at a's height) grown by 'inflate'.</summary>
        bool ClearLine(Vector3 a, Vector3 b, float inflate)
        {
            float feet = a.Y;
            foreach (BoundingBox c in solids)
            {
                if (!Relevant(c, feet)) continue;
                if (SegHitsRect(a.X, a.Z, b.X, b.Z, c.Min.X - inflate, c.Min.Z - inflate, c.Max.X + inflate, c.Max.Z + inflate))
                    return false;
            }
            for (int i = 0; i < stairs.Length; i++)
            {
                Stair s = stairs[i];
                if (feet > s.Y0 + 0.5f && feet < s.Y1 - 0.5f) continue;     // standing on the ramp itself
                if (SegHitsRect(a.X, a.Z, b.X, b.Z, s.MinX - inflate, s.MinZ - inflate, s.MaxX + inflate, s.MaxZ + inflate))
                    return false;
            }
            if (feet < 1f)
            {
                foreach (Barricade br in barricades)
                {
                    if (br.Count <= 0) continue;
                    BoundingBox c = br.Box;
                    if (SegHitsRect(a.X, a.Z, b.X, b.Z, c.Min.X - inflate, c.Min.Z - inflate, c.Max.X + inflate, c.Max.Z + inflate))
                        return false;
                }
            }
            return true;
        }

        // ------------------------------------------------------------ collision + floors

        void PushOut(ref Vector3 p, float r, bool player)
        {
            PushOutY(ref p, r, player, p.Y);
        }

        /// <summary>Pushes a circle (radius r) out of walls and props at the given feet height. Barricades always block the player, zombies only while planks remain.</summary>
        void PushOutY(ref Vector3 p, float r, bool player, float feetY)
        {
            foreach (BoundingBox c in solids)
            {
                if (!Relevant(c, feetY)) continue;
                PushBox(ref p, r, c);
            }
            for (int i = 0; i < stairs.Length; i++)
            {
                Stair s = stairs[i];
                if (!s.ContainsInflated(p.X, p.Z, r * 0.5f)) continue;
                // anything that is not standing on the ramp itself can't walk into the steps
                if (feetY < s.Height(p.X, p.Z) - 0.45f)
                    PushBox(ref p, r * 0.5f, new BoundingBox(new Vector3(s.MinX, 0f, s.MinZ), new Vector3(s.MaxX, 1f, s.MaxZ)));
            }
            if (feetY < 1f)
            {
                foreach (Barricade b in barricades)
                {
                    if (player || b.Count > 0) PushBox(ref p, r, b.Box);
                }
            }
            float lim = ArenaHalf - 0.5f;
            p.X = MathHelper.Clamp(p.X, -lim, lim);
            p.Z = MathHelper.Clamp(p.Z, -lim, lim);
        }

        static void PushBox(ref Vector3 p, float r, BoundingBox c)
        {
            float cx = MathHelper.Clamp(p.X, c.Min.X, c.Max.X);
            float cz = MathHelper.Clamp(p.Z, c.Min.Z, c.Max.Z);
            float dx = p.X - cx, dz = p.Z - cz;
            float d2 = dx * dx + dz * dz;
            if (d2 >= r * r) return;

            if (d2 > 1e-6f)
            {
                float d = MathF.Sqrt(d2);
                p.X += dx / d * (r - d);
                p.Z += dz / d * (r - d);
            }
            else
            {
                // centre is inside the box: leave through the nearest face
                float l = p.X - c.Min.X, rr = c.Max.X - p.X, t = p.Z - c.Min.Z, b = c.Max.Z - p.Z;
                float m = Math.Min(Math.Min(l, rr), Math.Min(t, b));
                if (m == l) p.X = c.Min.X - r;
                else if (m == rr) p.X = c.Max.X + r;
                else if (m == t) p.Z = c.Min.Z - r;
                else p.Z = c.Max.Z + r;
            }
        }

        /// <summary>Height of the highest walkable surface at (x,z) that is not more than a step above feetY.</summary>
        float SurfaceHeight(float x, float z, float feetY)
        {
            float best = 0f;
            if (MathF.Abs(x) <= 31.8f && MathF.Abs(z) <= 31.8f)
            {
                if (F1 <= feetY + StepUp && !stairs[0].Contains(x, z)) best = MathF.Max(best, F1);
                if (F2 <= feetY + StepUp && !stairs[1].Contains(x, z)) best = MathF.Max(best, F2);
            }
            for (int i = 0; i < stairs.Length; i++)
            {
                if (!stairs[i].Contains(x, z)) continue;
                float h = stairs[i].Height(x, z);
                if (h <= feetY + StepUp) best = MathF.Max(best, h);
            }
            return best;
        }
    }
}

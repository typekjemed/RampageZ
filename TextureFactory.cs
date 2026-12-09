using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ZombieSurvival
{
    /// <summary>
    /// Generates every texture in the game from code (noise, bricks, planks, rust...).
    /// Each texture can bake a fake "bump map" lighting pass from a height function,
    /// and gets a full mip chain. No asset files are needed.
    /// </summary>
    public static class TextureFactory
    {
        public static readonly Color Sky = new Color(12, 14, 20);
        const int Big = 1 << 20;

        // ------------------------------------------------------------ noise helpers

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 1442695041;
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        static int Mod(int a, int n)
        {
            int r = a % n;
            return r < 0 ? r + n : r;
        }

        static float Smooth(float t) { return t * t * (3f - 2f * t); }

        static float VNoise(float x, float y, int px, int py, int seed)
        {
            int x0 = (int)MathF.Floor(x), y0 = (int)MathF.Floor(y);
            float fx = Smooth(x - x0), fy = Smooth(y - y0);
            int xa = Mod(x0, px), xb = Mod(x0 + 1, px);
            int ya = Mod(y0, py), yb = Mod(y0 + 1, py);
            float a = Hash(xa, ya, seed), b = Hash(xb, ya, seed);
            float c = Hash(xa, yb, seed), d = Hash(xb, yb, seed);
            return MathHelper.Lerp(MathHelper.Lerp(a, b, fx), MathHelper.Lerp(c, d, fx), fy);
        }

        /// <summary>Tileable fractal noise; u and v are in [0,1).</summary>
        static float Fbm(float u, float v, int freq, int octaves, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            int f = freq;
            for (int o = 0; o < octaves; o++)
            {
                sum += amp * VNoise(u * f, v * f, f, f, seed + o * 17);
                norm += amp;
                amp *= 0.5f;
                f *= 2;
            }
            return sum / norm;
        }

        static int C(float v) { return (int)MathHelper.Clamp(v, 0f, 255f); }
        static Color Rgb(float r, float g, float b) { return new Color(C(r), C(g), C(b)); }

        // ------------------------------------------------------------ texture creation

        static Texture2D Create(GraphicsDevice gd, int size, Func<int, int, Color> shader,
                                Func<int, int, float> height = null, float strength = 0f)
        {
            float[] h = null;
            if (height != null)
            {
                h = new float[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                        h[y * size + x] = height(x, y);
            }

            var data = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Color c = shader(x, y);
                    if (h != null)
                    {
                        int xp = (x + 1) % size, xm = (x - 1 + size) % size;
                        int yp = (y + 1) % size, ym = (y - 1 + size) % size;
                        float gx = h[y * size + xp] - h[y * size + xm];
                        float gy = h[yp * size + x] - h[ym * size + x];
                        float k = MathHelper.Clamp(1f - (gx + gy) * strength, 0.45f, 1.7f);
                        c = new Color(C(c.R * k), C(c.G * k), C(c.B * k), (int)c.A);
                    }
                    data[y * size + x] = c;
                }
            }

            int levels = 1;
            for (int s = size; s > 1; s /= 2) levels++;

            var tex = new Texture2D(gd, size, size, true, SurfaceFormat.Color);
            Color[] cur = data;
            int cs = size;
            for (int l = 0; l < levels; l++)
            {
                tex.SetData(l, null, cur, 0, cur.Length);
                if (cs == 1) break;
                int ns = cs / 2;
                var next = new Color[ns * ns];
                for (int y = 0; y < ns; y++)
                {
                    for (int x = 0; x < ns; x++)
                    {
                        Color a = cur[(2 * y) * cs + 2 * x], b = cur[(2 * y) * cs + 2 * x + 1];
                        Color c = cur[(2 * y + 1) * cs + 2 * x], d = cur[(2 * y + 1) * cs + 2 * x + 1];
                        next[y * ns + x] = new Color((a.R + b.R + c.R + d.R) / 4,
                                                     (a.G + b.G + c.G + d.G) / 4,
                                                     (a.B + b.B + c.B + d.B) / 4,
                                                     (a.A + b.A + c.A + d.A) / 4);
                    }
                }
                cur = next;
                cs = ns;
            }
            return tex;
        }

        // ------------------------------------------------------------ surfaces

        /// <summary>Stained, cracked concrete (optionally with slab seams).</summary>
        public static Texture2D Concrete(GraphicsDevice gd, float tone, bool seams)
        {
            const int S = 256;
            Func<int, int, bool> isSeam = (x, y) => seams && ((x % 128) < 2 || (y % 128) < 2);
            return Create(gd, S, (x, y) =>
            {
                float u = x / (float)S, v = y / (float)S;
                float n = Fbm(u, v, 4, 5, 1);
                float fine = Hash(x, y, 7);
                float g = 0.50f + (n - 0.5f) * 0.55f + (fine - 0.5f) * 0.14f;
                float stain = Fbm(u, v, 2, 4, 9);
                if (stain > 0.58f) g *= 1f - (stain - 0.58f) * 1.6f;
                if (MathF.Abs(Fbm(u, v, 3, 3, 21) - 0.5f) < 0.015f) g *= 0.55f;
                if (isSeam(x, y)) g *= 0.6f;
                g *= tone * 255f;
                return Rgb(g * 0.98f, g * 0.98f, g * 0.94f);
            }, (x, y) =>
            {
                float u = x / (float)S, v = y / (float)S;
                float hgt = Fbm(u, v, 8, 4, 2) * 2f + (Hash(x, y, 7) - 0.5f) * 0.9f;
                if (isSeam(x, y)) hgt -= 2.5f;
                if (MathF.Abs(Fbm(u, v, 3, 3, 21) - 0.5f) < 0.015f) hgt -= 2f;
                return hgt;
            }, 0.12f);
        }

        /// <summary>Packed dirt with grass patches and pebbles (the zombie yard).</summary>
        public static Texture2D Dirt(GraphicsDevice gd)
        {
            const int S = 256;
            return Create(gd, S, (x, y) =>
            {
                float u = x / (float)S, v = y / (float)S;
                float k = 0.55f + Fbm(u, v, 6, 5, 101) * 0.9f;
                float r = 84 * k, g = 68 * k, b = 52 * k;
                float grass = Fbm(u, v, 3, 4, 111);
                if (grass > 0.55f)
                {
                    float t = MathHelper.Clamp((grass - 0.55f) * 5f, 0f, 1f);
                    r = MathHelper.Lerp(r, 48 * k, t);
                    g = MathHelper.Lerp(g, 66 * k, t);
                    b = MathHelper.Lerp(b, 34 * k, t);
                }
                if (Hash(x, y, 121) > 0.992f) { r = 150; g = 148; b = 140; }
                return Rgb(r, g, b);
            }, (x, y) => Fbm(x / (float)S, y / (float)S, 8, 3, 131) * 2f + (Hash(x, y, 3) - 0.5f) * 1.2f, 0.12f);
        }

        /// <summary>Running-bond brick wall with colour variation, soot and deep mortar lines.</summary>
        public static Texture2D Brick(GraphicsDevice gd)
        {
            const int S = 256, BW = 32, BH = 16;
            return Create(gd, S, (x, y) =>
            {
                float u = x / (float)S, v = y / (float)S;
                int row = y / BH;
                int xo = (x + (row % 2 == 0 ? 0 : BW / 2)) % S;
                int bx = xo % BW, by = y % BH;
                float grain = Fbm(u, v, 16, 3, 5);
                float soot = 0.75f + Fbm(u, v, 2, 3, 11) * 0.5f;
                if (bx < 2 || by < 2)
                {
                    float m = (0.8f + grain * 0.3f) * soot;
                    return Rgb(160 * m, 154 * m, 142 * m);
                }
                int id = (xo / BW) * 31 + row * 17;
                float vr = Hash(id, row, 3);
                float k = (0.75f + grain * 0.5f) * (0.85f + vr * 0.3f) * soot;
                return Rgb((150 + vr * 40) * k, (68 + vr * 18) * k, (52 + vr * 14) * k);
            }, (x, y) =>
            {
                float u = x / (float)S, v = y / (float)S;
                int row = y / BH;
                int xo = (x + (row % 2 == 0 ? 0 : BW / 2)) % S;
                if ((xo % BW) < 2 || (y % BH) < 2) return 0f;
                return 3f + Fbm(u, v, 16, 3, 5) * 1.5f + (Hash(x, y, 4) - 0.5f) * 0.8f;
            }, 0.13f);
        }

        /// <summary>Painted plaster that is peeling off to bare concrete, with water streaks.</summary>
        public static Texture2D Plaster(GraphicsDevice gd)
        {
            const int S = 256;
            return Create(gd, S, (x, y) =>
            {
                float u = x / (float)S, v = y / (float)S;
                float k = 0.8f + Fbm(u, v, 6, 4, 141) * 0.4f;
                float streak = VNoise(u * 48f, v * 3f, 48, 3, 5);
                k *= 0.85f + streak * 0.25f;
                float r = 178 * k, g = 174 * k, b = 156 * k;
                float peel = Fbm(u, v, 3, 4, 151);
                if (peel > 0.62f)
                {
                    float t = MathHelper.Clamp((peel - 0.62f) * 8f, 0f, 1f);
                    float c = 120f * (0.8f + Hash(x, y, 9) * 0.3f);
                    r = MathHelper.Lerp(r, c, t); g = MathHelper.Lerp(g, c * 0.98f, t); b = MathHelper.Lerp(b, c * 0.94f, t);
                }
                if (Fbm(u, v, 2, 3, 161) > 0.6f) { r *= 0.8f; g *= 0.8f; b *= 0.78f; }
                return Rgb(r, g, b);
            }, (x, y) =>
            {
                float u = x / (float)S, v = y / (float)S;
                float h = (Fbm(u, v, 3, 4, 151) > 0.62f ? -1.5f : 0f) + (Hash(x, y, 6) - 0.5f) * 0.6f;
                return h;
            }, 0.15f);
        }

        /// <summary>Wooden crate face: frame, planks, diagonal brace and nails (one image per face).</summary>
        public static Texture2D Crate(GraphicsDevice gd)
        {
            const int S = 256, F = 26;
            return Create(gd, S, (x, y) =>
            {
                bool frame = x < F || x >= S - F || y < F || y >= S - F;
                float diag = MathF.Abs(x - y) / 1.4142f;
                bool brace = !frame && diag < 10f;
                float grainV = VNoise(x / 5f, y / 70f, Big, Big, 3);
                float grainH = VNoise(x / 70f, y / 5f, Big, Big, 4);
                float r, g, b;
                if (frame)
                {
                    float k = 0.55f + grainH * 0.55f;
                    r = 150 * k; g = 104 * k; b = 60 * k;
                    if (x == F - 1 || y == F - 1 || x == S - F || y == S - F) { r *= 0.5f; g *= 0.5f; b *= 0.5f; }
                }
                else if (brace)
                {
                    float k = 0.6f + grainV * 0.6f;
                    r = 175 * k; g = 125 * k; b = 75 * k;
                    if (diag > 8.5f) { r *= 0.55f; g *= 0.55f; b *= 0.55f; }
                }
                else
                {
                    int plank = (x - F) / 40;
                    float pv = Hash(plank, 0, 5);
                    float k = (0.5f + grainV * 0.6f) * (0.8f + pv * 0.35f);
                    r = 135 * k; g = 95 * k; b = 55 * k;
                    if (((x - F) % 40) < 2) { r *= 0.35f; g *= 0.35f; b *= 0.35f; }
                }
                int[] nailPos = { F / 2, S - F / 2 };
                foreach (int nx in nailPos)
                    foreach (int ny in nailPos)
                    {
                        float dx = x - nx, dy = y - ny;
                        if (dx * dx + dy * dy < 10f) { r = 60; g = 60; b = 66; }
                    }
                return Rgb(r, g, b);
            }, (x, y) =>
            {
                bool frame = x < F || x >= S - F || y < F || y >= S - F;
                float diag = MathF.Abs(x - y) / 1.4142f;
                float g = Hash(x, y, 5) * 0.5f;
                if (frame) return 2f + g;
                if (diag < 10f) return 2.5f + g;
                if (((x - F) % 40) < 2) return 0f;
                return 1.2f + g;
            }, 0.12f);
        }

        /// <summary>A single weathered board (used for barricades). Mapped once per face.</summary>
        public static Texture2D Plank(GraphicsDevice gd)
        {
            const int S = 256;
            return Create(gd, S, (x, y) =>
            {
                float grain = VNoise(x / 70f, y / 3f, Big, Big, 3);
                float fine = VNoise(x / 12f, y / 1.5f, Big, Big, 8);
                float k = 0.55f + grain * 0.6f + (fine - 0.5f) * 0.25f;
                float r = 150 * k, g = 108 * k, b = 64 * k;
                if (y < 8 || y >= S - 8) { r *= 0.55f; g *= 0.55f; b *= 0.55f; }
                if (x < 6 || x >= S - 6) { r *= 0.6f; g *= 0.6f; b *= 0.6f; }
                float d1 = (x - 16) * (x - 16) + (y - 128) * (y - 128);
                float d2 = (x - 240) * (x - 240) + (y - 128) * (y - 128);
                if (d1 < 80f || d2 < 80f) { r = 55; g = 55; b = 60; }
                return Rgb(r, g, b);
            }, (x, y) => VNoise(x / 70f, y / 3f, Big, Big, 3) * 1.5f + (y < 8 || y >= S - 8 ? -1.5f : 0f), 0.12f);
        }

        /// <summary>Wooden floorboards.</summary>
        public static Texture2D WoodFloor(GraphicsDevice gd)
        {
            const int S = 256, PH = 32;
            return Create(gd, S, (x, y) =>
            {
                int row = y / PH;
                int off = (int)(Hash(row, 1, 5) * 128f);
                int xo = (x + off) % S;
                int id = row * 2 + xo / 128;
                float pv = Hash(id, 0, 9);
                float grain = VNoise(xo / 90f, y / 3f, Big, Big, id);
                float k = (0.65f + pv * 0.5f) * (0.75f + grain * 0.5f);
                bool gap = (xo % 128) < 2 || (y % PH) < 2;
                if (gap) k *= 0.3f;
                return Rgb(150 * k, 105 * k, 62 * k);
            }, (x, y) =>
            {
                int row = y / PH;
                int off = (int)(Hash(row, 1, 5) * 128f);
                int xo = (x + off) % S;
                if ((xo % 128) < 2 || (y % PH) < 2) return 0f;
                return 2f + VNoise(xo / 90f, y / 3f, Big, Big, row) * 0.8f;
            }, 0.15f);
        }

        /// <summary>Steel diamond-plate flooring with scuffs and rust.</summary>
        public static Texture2D MetalPlate(GraphicsDevice gd)
        {
            const int S = 256, CS = 32;
            Func<int, int, float> lug = (x, y) =>
            {
                int cx = x / CS, cy = y / CS;
                float lx = x % CS - CS / 2f + 0.5f, ly = y % CS - CS / 2f + 0.5f;
                bool o = ((cx + cy) % 2 == 0);
                float dd = (o ? MathF.Abs(lx - ly) : MathF.Abs(lx + ly)) / 1.4142f;
                float al = (o ? MathF.Abs(lx + ly) : MathF.Abs(lx - ly)) / 1.4142f;
                return (dd < 2.4f && al < 10f) ? 3f - dd * 0.5f : 0f;
            };
            return Create(gd, S, (x, y) =>
            {
                float u = x / (float)S, v = y / (float)S;
                float k = 0.7f + Fbm(u, v, 6, 4, 171) * 0.5f;
                if (lug(x, y) > 0f) k *= 1.12f;
                float r = 118 * k, g = 124 * k, b = 130 * k;
                float rust = MathHelper.Clamp((Fbm(u, v, 4, 5, 181) - 0.58f) * 4f, 0f, 1f);
                r = MathHelper.Lerp(r, 135 * k, rust); g = MathHelper.Lerp(g, 80 * k, rust); b = MathHelper.Lerp(b, 45 * k, rust);
                if (Hash(x, y, 77) > 0.995f) { r += 40; g += 40; b += 40; }
                return Rgb(r, g, b);
            }, (x, y) => lug(x, y) + (Hash(x, y, 2) - 0.5f) * 0.3f, 0.25f);
        }

        /// <summary>Grimy ceramic tiles (optionally checkered).</summary>
        public static Texture2D Tiles(GraphicsDevice gd, Color tile, Color grout, bool checker)
        {
            const int S = 256, T = 64;
            return Create(gd, S, (x, y) =>
            {
                float u = x / (float)S, v = y / (float)S;
                int lx = x % T, ly = y % T, tx = x / T, ty = y / T;
                float dirt = 0.75f + Fbm(u, v, 4, 4, 201) * 0.5f;
                if (lx < 3 || ly < 3) return Rgb(grout.R * dirt, grout.G * dirt, grout.B * dirt);
                float k = 0.88f + Hash(tx, ty, 7) * 0.2f + (Fbm(u, v, 8, 3, 211) - 0.5f) * 0.25f;
                if (checker && ((tx + ty) % 2 == 1)) k *= 0.5f;
                k *= 0.9f + (Hash(x, y, 13) - 0.5f) * 0.08f;
                if (Fbm(u, v, 3, 3, 221) > 0.64f) k *= 0.75f;
                return Rgb(tile.R * k, tile.G * k, tile.B * k);
            }, (x, y) => (((x % T) < 3 || (y % T) < 3) ? 0f : 2f + (Hash(x, y, 3) - 0.5f) * 0.4f), 0.14f);
        }

        /// <summary>Worn office carpet.</summary>
        public static Texture2D Carpet(GraphicsDevice gd)
        {
            const int S = 128;
            return Create(gd, S, (x, y) =>
            {
                float u = x / (float)S, v = y / (float)S;
                float k = 0.65f + Hash(x, y, 5) * 0.4f + (Fbm(u, v, 4, 4, 231) - 0.5f) * 0.4f;
                if (Fbm(u, v, 3, 3, 241) > 0.66f) k *= 0.6f;
                return Rgb(66 * k, 92 * k, 100 * k);
            }, (x, y) => Hash(x, y, 5) * 1.5f, 0.1f);
        }

        // ------------------------------------------------------------ objects

        /// <summary>Corrugated, rusty shipping-container metal in the given paint colour.</summary>
        public static Texture2D Container(GraphicsDevice gd, Color paint)
        {
            const int S = 256;
            return Create(gd, S, (x, y) =>
            {
                float u = x / (float)S, v = y / (float)S;
                float ridge = 0.5f + 0.5f * MathF.Sin(x * MathF.PI * 2f / 16f);
                float shade = 0.85f + 0.15f * ridge;
                float streak = VNoise(u * 64f, v * 3f, 64, 3, 5);
                float dirt = Fbm(u, v, 8, 4, 3);
                float rust = MathHelper.Clamp((Fbm(u, v, 4, 5, 13) - 0.55f) * 4f, 0f, 1f);
                float k = shade * (0.8f + streak * 0.35f) * (0.8f + dirt * 0.4f);
                float r = MathHelper.Lerp(paint.R * k, 140 * k, rust);
                float g = MathHelper.Lerp(paint.G * k, 70 * k, rust);
                float b = MathHelper.Lerp(paint.B * k, 35 * k, rust);
                return Rgb(r, g, b);
            }, (x, y) => (0.5f + 0.5f * MathF.Sin(x * MathF.PI * 2f / 16f)) * 4f + (Hash(x, y, 8) - 0.5f) * 0.5f, 0.1f);
        }

        static float Rib(float v, float centre)
        {
            float d = MathF.Abs(v - centre);
            return d < 0.025f ? 1f - d / 0.025f : 0f;
        }

        /// <summary>Oil drum: ribbed, painted, rusty.</summary>
        public static Texture2D Barrel(GraphicsDevice gd, Color paint)
        {
            const int S = 256;
            return Create(gd, S, (x, y) =>
            {
                float u = x / (float)S, v = y / (float)S;
                float k = 0.8f + Fbm(u, v, 8, 4, 2) * 0.4f;
                float rib = MathF.Max(Rib(v, 0.12f), MathF.Max(Rib(v, 0.5f), Rib(v, 0.88f)));
                k *= 1f - 0.3f * rib;
                float rust = MathHelper.Clamp((Fbm(u, v, 4, 5, 19) - 0.52f) * 3.5f, 0f, 1f);
                if (VNoise(u * 24f, v * 2f, 24, 2, 7) > 0.7f) k *= 0.8f;
                float r = MathHelper.Lerp(paint.R * k, 125 * k, rust);
                float g = MathHelper.Lerp(paint.G * k, 65 * k, rust);
                float b = MathHelper.Lerp(paint.B * k, 30 * k, rust);
                return Rgb(r, g, b);
            }, (x, y) =>
            {
                float v = y / (float)S;
                float rib = MathF.Max(Rib(v, 0.12f), MathF.Max(Rib(v, 0.5f), Rib(v, 0.88f)));
                return rib * 3f + (Hash(x, y, 4) - 0.5f) * 0.5f;
            }, 0.1f);
        }

        /// <summary>Steel door with a hazard-stripe kick plate, rivets and a centre seam (one image per face).</summary>
        public static Texture2D Door(GraphicsDevice gd)
        {
            const int S = 256, F = 20;
            return Create(gd, S, (x, y) =>
            {
                float u = x / (float)S, v = y / (float)S;
                float k = 0.75f + Fbm(u, v, 6, 4, 251) * 0.45f;
                bool frame = x < F || x >= S - F || y < F || y >= S - F;
                float r = 108 * k, g = 114 * k, b = 120 * k;
                if (frame) { r *= 0.78f; g *= 0.78f; b *= 0.78f; }
                if (!frame && y > S * 0.78f)
                {
                    bool yellow = (((x + y) / 18) % 2) == 0;
                    if (yellow) { r = 215 * k; g = 172 * k; b = 22 * k; }
                    else { r = 28; g = 28; b = 30; }
                }
                if (MathF.Abs(x - S / 2f) < 1.5f) { r *= 0.4f; g *= 0.4f; b *= 0.4f; }
                float rd = 99f;
                if (y < F || y >= S - F)
                {
                    float cy = y < F ? F / 2f : S - F / 2f;
                    float dx = (x % 32) - 16f, dy = y - cy;
                    rd = MathF.Sqrt(dx * dx + dy * dy);
                }
                else if (x < F || x >= S - F)
                {
                    float cx = x < F ? F / 2f : S - F / 2f;
                    float dx = x - cx, dy = (y % 32) - 16f;
                    rd = MathF.Sqrt(dx * dx + dy * dy);
                }
                if (rd < 3.5f) { r = 150 * k; g = 152 * k; b = 155 * k; }
                return Rgb(r, g, b);
            }, (x, y) =>
            {
                bool frame = x < F || x >= S - F || y < F || y >= S - F;
                return (frame ? 1.5f : 0.5f) + (Hash(x, y, 3) - 0.5f) * 0.5f;
            }, 0.15f);
        }

        /// <summary>Dark supply box with gold trim and a crest (one image per face).</summary>
        public static Texture2D MysteryBox(GraphicsDevice gd)
        {
            const int S = 256, F = 22;
            return Create(gd, S, (x, y) =>
            {
                float u = x / (float)S, v = y / (float)S;
                bool frame = x < F || x >= S - F || y < F || y >= S - F;
                float grain = VNoise(x / 6f, y / 60f, Big, Big, 12);
                float r, g, b;
                if (frame)
                {
                    float k = 0.75f + Fbm(u, v, 8, 3, 261) * 0.5f;
                    r = 205 * k; g = 160 * k; b = 40 * k;
                }
                else
                {
                    float k = 0.6f + grain * 0.7f;
                    r = 36 * k; g = 32 * k; b = 54 * k;
                    float dx = x - S / 2f, dy = y - S / 2f;
                    float d = MathF.Sqrt(dx * dx + dy * dy);
                    bool ring = d > 56f && d < 66f;
                    bool gem = MathF.Abs(dx) + MathF.Abs(dy) < 34f;
                    if (ring || gem) { r = 215 * k; g = 170 * k; b = 45 * k; }
                }
                float cx = x < S / 2 ? 11f : S - 11f, cy = y < S / 2 ? 11f : S - 11f;
                float ddx = x - cx, ddy = y - cy;
                if (ddx * ddx + ddy * ddy < 12f) { r = 80; g = 70; b = 40; }
                return Rgb(r, g, b);
            }, (x, y) =>
            {
                bool frame = x < F || x >= S - F || y < F || y >= S - F;
                float dx = x - S / 2f, dy = y - S / 2f;
                float d = MathF.Sqrt(dx * dx + dy * dy);
                bool deco = (d > 56f && d < 66f) || (MathF.Abs(dx) + MathF.Abs(dy) < 34f);
                return (frame ? 2.5f : (deco ? 2f : 0f)) + (Hash(x, y, 3) - 0.5f) * 0.4f;
            }, 0.15f);
        }

        /// <summary>Industrial generator housing: chipped orange paint, vents and a hazard label.</summary>
        public static Texture2D Generator(GraphicsDevice gd)
        {
            const int S = 256;
            return Create(gd, S, (x, y) =>
            {
                float u = x / (float)S, v = y / (float)S;
                float k = 0.7f + Fbm(u, v, 6, 4, 271) * 0.5f;
                float r = 205 * k, g = 115 * k, b = 25 * k;
                if (Fbm(u, v, 5, 4, 281) > 0.66f) { r = 110 * k; g = 110 * k; b = 115 * k; }
                bool vents = x > 40 && x < 216 && y > 40 && y < 150;
                if (vents)
                {
                    bool slat = (y % 12) < 6;
                    if (!slat) { r = 25; g = 25; b = 28; }
                }
                if (y > 190 && y < 235 && x > 60 && x < 196)
                {
                    bool yellow = (((x + y) / 14) % 2) == 0;
                    if (yellow) { r = 220 * k; g = 180 * k; b = 20 * k; } else { r = 25; g = 25; b = 28; }
                }
                if (x < 8 || x >= S - 8 || y < 8 || y >= S - 8) { r *= 0.6f; g *= 0.6f; b *= 0.6f; }
                return Rgb(r, g, b);
            }, (x, y) =>
            {
                bool vents = x > 40 && x < 216 && y > 40 && y < 150;
                float h = 1f + (Hash(x, y, 5) - 0.5f) * 0.4f;
                if (vents && (y % 12) < 6) h += 2.5f;
                return h;
            }, 0.15f);
        }

        /// <summary>Blood splatter decal: ragged blob, long spikes and flying droplets (premultiplied alpha).</summary>
        public static Texture2D Blood(GraphicsDevice gd, int seed)
        {
            const int S = 128;
            return Create(gd, S, (x, y) =>
            {
                float dx = (x + 0.5f - S / 2f) / (S / 2f), dy = (y + 0.5f - S / 2f) / (S / 2f);
                float r = MathF.Sqrt(dx * dx + dy * dy);
                float ang = MathF.Atan2(dy, dx);
                float a01 = ang / (MathF.PI * 2f) + 0.5f;
                if (a01 >= 1f) a01 -= 1f;
                float n = VNoise(a01 * 12f, 0.5f, 12, 1, seed);
                float spike = VNoise(a01 * 7f, 3.5f, 7, 1, seed + 5);
                float edge = 0.28f + n * 0.24f + (spike > 0.72f ? (spike - 0.72f) * 1.7f : 0f);
                float alpha = MathHelper.Clamp((edge - r) / 0.05f, 0f, 1f);
                for (int i = 0; i < 9; i++)
                {
                    float px = (Hash(i, 1, seed) * 2f - 1f) * 0.8f, py = (Hash(i, 2, seed) * 2f - 1f) * 0.8f;
                    float pr = 0.03f + Hash(i, 3, seed) * 0.05f;
                    float ddx = dx - px, ddy = dy - py;
                    float dd = MathF.Sqrt(ddx * ddx + ddy * ddy);
                    alpha = MathF.Max(alpha, MathHelper.Clamp((pr - dd) / 0.02f, 0f, 1f));
                }
                float k = 0.7f + Fbm(x / (float)S, y / (float)S, 4, 3, seed + 9) * 0.6f;
                return new Color(C(115f * k * alpha), C(6f * k * alpha), C(9f * k * alpha), C(255f * alpha));
            });
        }

        /// <summary>Roof helipad: dark painted concrete with a yellow ring and a big H (use one image per face).</summary>
        public static Texture2D Helipad(GraphicsDevice gd)
        {
            const int S = 256;
            return Create(gd, S, (x, y) =>
            {
                float u = x / (float)S, v = y / (float)S;
                float k = 0.55f + Fbm(u, v, 6, 4, 301) * 0.5f;
                float r = 70f * k, g = 72f * k, b = 76f * k;
                float dx = x - S / 2f, dy = y - S / 2f;
                float d = MathF.Sqrt(dx * dx + dy * dy);
                if (d > 108f && d < 118f) { r = 230f * k; g = 200f * k; b = 40f * k; }
                float ax = MathF.Abs(dx), ay = MathF.Abs(dy);
                bool bar = (ax < 42f && ax > 30f && ay < 62f) || (ay < 8f && ax <= 42f);
                if (bar) { r = 235f * k; g = 235f * k; b = 235f * k; }
                if (Hash(x, y, 5) > 0.997f) { r += 30f; g += 30f; b += 30f; }
                return Rgb(r, g, b);
            }, (x, y) => (Hash(x, y, 4) - 0.5f) * 0.8f, 0.1f);
        }

        // ------------------------------------------------------------ characters, guns, sky

        /// <summary>Sickly zombie skin with bruises and dark veins.</summary>
        public static Texture2D Flesh(GraphicsDevice gd)
        {
            const int S = 128;
            return Create(gd, S, (x, y) =>
            {
                float u = x / (float)S, v = y / (float)S;
                float n = Fbm(u, v, 4, 4, 31);
                float blotch = Fbm(u, v, 3, 3, 41);
                float vein = MathF.Abs(Fbm(u, v, 6, 3, 51) - 0.5f);
                float k = 0.65f + n * 0.7f;
                float r = 112 * k, g = 148 * k, b = 96 * k;
                if (blotch > 0.58f)
                {
                    float t = MathHelper.Clamp((blotch - 0.58f) * 4f, 0f, 1f);
                    r = MathHelper.Lerp(r, 92, t); g = MathHelper.Lerp(g, 70, t); b = MathHelper.Lerp(b, 112, t);
                }
                if (vein < 0.02f)
                {
                    r = MathHelper.Lerp(r, 90, 0.6f); g = MathHelper.Lerp(g, 40, 0.6f); b = MathHelper.Lerp(b, 60, 0.6f);
                }
                return Rgb(r, g, b);
            }, (x, y) => Fbm(x / (float)S, y / (float)S, 8, 3, 33) * 1.5f + (Hash(x, y, 4) - 0.5f) * 0.8f, 0.1f);
        }

        /// <summary>Woven, stained cloth (near white so it can be tinted per zombie).</summary>
        public static Texture2D Cloth(GraphicsDevice gd)
        {
            const int S = 128;
            return Create(gd, S, (x, y) =>
            {
                float u = x / (float)S, v = y / (float)S;
                float weave = (((x / 2) + (y / 2)) % 2 == 0) ? 1f : 0.86f;
                float n = Fbm(u, v, 8, 4, 61);
                float k = weave * (0.7f + n * 0.5f);
                if (Fbm(u, v, 3, 3, 71) > 0.62f) k *= 0.55f;
                float r = 232 * k, g = 232 * k, b = 232 * k;
                if (Fbm(u, v, 3, 3, 81) > 0.68f) { r = 135 * k; g = 28 * k; b = 28 * k; }
                return Rgb(r, g, b);
            }, (x, y) => (((x / 2) + (y / 2)) % 2 == 0) ? 1f : 0f, 0.15f);
        }

        /// <summary>Brushed dark metal for the guns.</summary>
        public static Texture2D GunMetal(GraphicsDevice gd)
        {
            const int S = 128;
            return Create(gd, S, (x, y) =>
            {
                float streak = VNoise(x / 32f, y / 1.2f, Big, Big, 3);
                float speck = Hash(x, y, 9);
                float k = 0.55f + streak * 0.5f + (speck - 0.5f) * 0.12f;
                if (Hash(x, y, 31) > 0.997f) k += 0.5f;
                return Rgb(95 * k, 97 * k, 105 * k);
            }, (x, y) => VNoise(x / 32f, y / 1.2f, Big, Big, 3) * 1.5f, 0.08f);
        }

        /// <summary>Moon disc with a soft glow that fades into the sky colour.</summary>
        public static Texture2D Moon(GraphicsDevice gd)
        {
            const int S = 128;
            return Create(gd, S, (x, y) =>
            {
                float dx = (x + 0.5f - S / 2f) / (S / 2f);
                float dy = (y + 0.5f - S / 2f) / (S / 2f);
                float d = MathF.Sqrt(dx * dx + dy * dy);
                const float disc = 0.40f;
                if (d < disc)
                {
                    float n = Fbm(x / (float)S, y / (float)S, 4, 4, 91);
                    float k = 0.8f + n * 0.35f;
                    return Rgb(238 * k, 236 * k, 215 * k);
                }
                float t = MathHelper.Clamp((1f - d) / (1f - disc), 0f, 1f);
                t = t * t * t;
                return Rgb(Sky.R + 55f * t, Sky.G + 65f * t, Sky.B + 95f * t);
            });
        }
    }
}

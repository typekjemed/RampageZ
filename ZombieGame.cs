using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace ZombieSurvival
{
    class Zombie
    {
        public Vector3 Pos;
        public float Health, Speed, AttackCd, Anim, Facing;
    }

    public class ZombieGame : Game
    {
        const float ArenaHalf = 30f;
        const int MagSize = 12;
        const float ReloadTime = 1.8f;

        GraphicsDeviceManager gfx;
        SpriteBatch sb;
        Texture2D pixel;
        BasicEffect fx;
        VertexBuffer vb;
        IndexBuffer ib;
        Matrix proj;

        readonly Random rng = new Random();
        readonly List<BoundingBox> crates = new List<BoundingBox>();
        readonly List<Zombie> zombies = new List<Zombie>();
        readonly Color sky = new Color(12, 14, 18);

        // Player
        Vector3 pPos;
        float yaw, pitch, vy, health, sinceHit;
        int mag, reserve, points;
        bool reloading;
        float reloadT, fireCd, kick, flash, redFlash, hitMarker;

        // Waves
        int wave, toSpawn;
        float spawnT, interT;
        bool gameOver;

        KeyboardState prevKb;
        bool firstFrame = true;

        Vector3 Eye { get { return pPos + new Vector3(0, 1.7f, 0); } }

        Vector3 Forward
        {
            get
            {
                float cp = MathF.Cos(pitch);
                return new Vector3(-MathF.Sin(yaw) * cp, MathF.Sin(pitch), -MathF.Cos(yaw) * cp);
            }
        }

        public ZombieGame()
        {
            gfx = new GraphicsDeviceManager(this)
            {
                PreferredBackBufferWidth = 1280,
                PreferredBackBufferHeight = 720,
                SynchronizeWithVerticalRetrace = true,
                PreferMultiSampling = true
            };
            IsMouseVisible = false;
            Window.Title = "Zombie Survival";
        }

        protected override void Initialize()
        {
            AddCrate(-8, -6, 3, 2, 3);
            AddCrate(9, -10, 4, 2.2f, 2);
            AddCrate(0, -14, 2, 1.5f, 6);
            AddCrate(-14, 8, 5, 2, 2);
            AddCrate(12, 6, 3, 2, 3);
            AddCrate(-4, -20, 3, 2, 3);
            AddCrate(18, -18, 2, 2, 2);
            AddCrate(-20, -12, 2, 2, 4);
            Reset();
            base.Initialize();
        }

        void AddCrate(float x, float z, float w, float h, float d)
        {
            crates.Add(new BoundingBox(new Vector3(x - w / 2, 0, z - d / 2), new Vector3(x + w / 2, h, z + d / 2)));
        }

        protected override void LoadContent()
        {
            sb = new SpriteBatch(GraphicsDevice);
            pixel = new Texture2D(GraphicsDevice, 1, 1);
            pixel.SetData(new[] { Color.White });

            fx = new BasicEffect(GraphicsDevice);
            fx.LightingEnabled = true;
            fx.EnableDefaultLighting();
            fx.PreferPerPixelLighting = true;
            fx.AmbientLightColor = new Vector3(0.25f);
            fx.FogColor = sky.ToVector3();
            fx.FogStart = 8f;
            fx.FogEnd = 42f;

            float aspect = GraphicsDevice.Viewport.AspectRatio;
            proj = Matrix.CreatePerspectiveFieldOfView(MathHelper.ToRadians(70f), aspect, 0.05f, 200f);

            BuildCube();
        }

        void BuildCube()
        {
            var normals = new[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ };
            var us = new[] { Vector3.UnitY, Vector3.UnitY, -Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitY, Vector3.UnitY };
            var vs = new[] { -Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitX, Vector3.UnitX, Vector3.UnitX, -Vector3.UnitX };

            var verts = new List<VertexPositionNormalTexture>();
            var idx = new List<short>();
            for (int f = 0; f < 6; f++)
            {
                Vector3 n = normals[f], u = us[f], v = vs[f];
                short b = (short)verts.Count;
                verts.Add(new VertexPositionNormalTexture(n * 0.5f - u * 0.5f - v * 0.5f, n, Vector2.Zero));
                verts.Add(new VertexPositionNormalTexture(n * 0.5f + u * 0.5f - v * 0.5f, n, Vector2.Zero));
                verts.Add(new VertexPositionNormalTexture(n * 0.5f + u * 0.5f + v * 0.5f, n, Vector2.Zero));
                verts.Add(new VertexPositionNormalTexture(n * 0.5f - u * 0.5f + v * 0.5f, n, Vector2.Zero));
                idx.AddRange(new short[] { b, (short)(b + 1), (short)(b + 2), b, (short)(b + 2), (short)(b + 3) });
            }
            vb = new VertexBuffer(GraphicsDevice, typeof(VertexPositionNormalTexture), verts.Count, BufferUsage.WriteOnly);
            vb.SetData(verts.ToArray());
            ib = new IndexBuffer(GraphicsDevice, IndexElementSize.SixteenBits, idx.Count, BufferUsage.WriteOnly);
            ib.SetData(idx.ToArray());
        }

        void Reset()
        {
            pPos = new Vector3(0, 0, 10);
            yaw = 0; pitch = 0; vy = 0;
            health = 100; sinceHit = 99;
            mag = MagSize; reserve = 96; points = 0;
            reloading = false; fireCd = 0; kick = 0; flash = 0; redFlash = 0; hitMarker = 0;
            wave = 0; toSpawn = 0; interT = 2f; spawnT = 0;
            zombies.Clear();
            gameOver = false;
        }

        // ---------------------------------------------------------------- UPDATE

        protected override void Update(GameTime gameTime)
        {
            float dt = Math.Min((float)gameTime.ElapsedGameTime.TotalSeconds, 0.05f);
            var kb = Keyboard.GetState();
            var ms = Mouse.GetState();

            if (kb.IsKeyDown(Keys.Escape)) Exit();

            if (!IsActive)
            {
                firstFrame = true;
                prevKb = kb;
                return;
            }

            // Mouse look
            var center = new Point(GraphicsDevice.Viewport.Width / 2, GraphicsDevice.Viewport.Height / 2);
            if (firstFrame) firstFrame = false;
            else
            {
                yaw -= (ms.X - center.X) * 0.0025f;
                pitch -= (ms.Y - center.Y) * 0.0025f;
                pitch = MathHelper.Clamp(pitch, -1.45f, 1.45f);
            }
            Mouse.SetPosition(center.X, center.Y);

            redFlash = Math.Max(0, redFlash - dt);

            if (gameOver)
            {
                Window.Title = "GAME OVER - survived to wave " + wave + " with " + points + " points - press ENTER to restart";
                if (kb.IsKeyDown(Keys.Enter) && !prevKb.IsKeyDown(Keys.Enter)) Reset();
                prevKb = kb;
                return;
            }

            // Movement
            Vector3 fwd = new Vector3(-MathF.Sin(yaw), 0, -MathF.Cos(yaw));
            Vector3 right = new Vector3(MathF.Cos(yaw), 0, -MathF.Sin(yaw));
            Vector3 move = Vector3.Zero;
            if (kb.IsKeyDown(Keys.W)) move += fwd;
            if (kb.IsKeyDown(Keys.S)) move -= fwd;
            if (kb.IsKeyDown(Keys.D)) move += right;
            if (kb.IsKeyDown(Keys.A)) move -= right;
            if (move != Vector3.Zero) move.Normalize();
            float speed = kb.IsKeyDown(Keys.LeftShift) ? 8f : 5f;
            pPos += move * speed * dt;

            if (pPos.Y <= 0.001f && kb.IsKeyDown(Keys.Space)) vy = 6f;
            vy -= 18f * dt;
            pPos.Y += vy * dt;
            if (pPos.Y < 0) { pPos.Y = 0; vy = 0; }
            PushOut(ref pPos, 0.4f);

            // Weapon
            fireCd -= dt;
            flash -= dt;
            hitMarker -= dt;
            sinceHit += dt;
            kick = Math.Max(0, kick - dt * 6f);

            if (reloading)
            {
                reloadT -= dt;
                if (reloadT <= 0)
                {
                    int take = Math.Min(MagSize - mag, reserve);
                    mag += take; reserve -= take;
                    reloading = false;
                }
            }
            else if (((kb.IsKeyDown(Keys.R) && mag < MagSize) || mag == 0) && reserve > 0)
            {
                reloading = true;
                reloadT = ReloadTime;
            }

            if (!reloading && ms.LeftButton == ButtonState.Pressed && fireCd <= 0 && mag > 0)
                Shoot();

            // Buy ammo (E)
            if (kb.IsKeyDown(Keys.E) && !prevKb.IsKeyDown(Keys.E) && points >= 500)
            {
                points -= 500;
                reserve = Math.Min(reserve + 60, 200);
            }

            // Health regen
            if (sinceHit > 4f && health < 100f)
                health = Math.Min(100f, health + 25f * dt);

            UpdateZombies(dt);
            UpdateWaves(dt);

            Window.Title = "Wave " + wave + "  |  Points " + points + "  |  HP " + (int)health +
                           "  |  Ammo " + mag + "/" + reserve + (reloading ? " (reloading)" : "") +
                           "  |  E: buy ammo (500)";
            prevKb = kb;
        }

        void Shoot()
        {
            mag--;
            fireCd = 0.13f;
            kick = 1f;
            flash = 0.05f;
            pitch += 0.004f;

            var ray = new Ray(Eye, Forward);

            float wallDist = float.MaxValue;
            foreach (var c in crates)
            {
                float? d = ray.Intersects(c);
                if (d.HasValue && d.Value < wallDist) wallDist = d.Value;
            }

            Zombie best = null;
            float bestD = wallDist;
            bool head = false;
            foreach (var z in zombies)
            {
                float? dh = ray.Intersects(HeadBox(z));
                if (dh.HasValue && dh.Value < bestD) { best = z; bestD = dh.Value; head = true; }
                float? db = ray.Intersects(BodyBox(z));
                if (db.HasValue && db.Value < bestD) { best = z; bestD = db.Value; head = false; }
            }

            if (best != null)
            {
                best.Health -= head ? 120f : 50f;
                points += 10;
                hitMarker = 0.12f;
                Vector3 push = Forward; push.Y = 0;
                if (push != Vector3.Zero) push.Normalize();
                best.Pos += push * 0.15f;
                if (best.Health <= 0)
                {
                    zombies.Remove(best);
                    points += head ? 100 : 60;
                }
            }
        }

        static BoundingBox BodyBox(Zombie z)
        {
            return new BoundingBox(new Vector3(z.Pos.X - 0.4f, 0, z.Pos.Z - 0.4f), new Vector3(z.Pos.X + 0.4f, 1.55f, z.Pos.Z + 0.4f));
        }

        static BoundingBox HeadBox(Zombie z)
        {
            return new BoundingBox(new Vector3(z.Pos.X - 0.25f, 1.55f, z.Pos.Z - 0.25f), new Vector3(z.Pos.X + 0.25f, 1.95f, z.Pos.Z + 0.25f));
        }

        void UpdateZombies(float dt)
        {
            foreach (var z in zombies)
            {
                Vector3 to = pPos - z.Pos;
                to.Y = 0;
                float dist = to.Length();
                if (dist > 0.001f)
                {
                    Vector3 d = to / dist;
                    z.Facing = MathF.Atan2(-d.X, -d.Z);
                    if (dist > 1.0f)
                    {
                        z.Pos += d * z.Speed * dt;
                        z.Anim += dt * z.Speed * 2.2f;
                    }
                }

                foreach (var o in zombies)
                {
                    if (o == z) continue;
                    Vector3 sep = z.Pos - o.Pos;
                    sep.Y = 0;
                    float l = sep.Length();
                    if (l < 0.8f && l > 0.001f) z.Pos += sep / l * (0.8f - l) * 0.5f;
                }

                PushOut(ref z.Pos, 0.4f);

                z.AttackCd -= dt;
                if (dist < 1.2f && z.AttackCd <= 0)
                {
                    z.AttackCd = 1.0f;
                    health -= 25f;
                    sinceHit = 0;
                    redFlash = 0.6f;
                    if (health <= 0) { health = 0; gameOver = true; }
                }
            }
        }

        void UpdateWaves(float dt)
        {
            if (toSpawn > 0)
            {
                spawnT -= dt;
                if (spawnT <= 0 && zombies.Count < 24)
                {
                    SpawnZombie();
                    toSpawn--;
                    spawnT = Math.Max(0.4f, 2.0f - wave * 0.1f);
                }
            }
            else if (zombies.Count == 0)
            {
                interT -= dt;
                if (interT <= 0) StartWave();
            }
        }

        void StartWave()
        {
            wave++;
            toSpawn = 4 + wave * 3;
            spawnT = 0.5f;
            interT = 4f;
            reserve = Math.Min(reserve + 36, 200);
        }

        void SpawnZombie()
        {
            float edge = ArenaHalf - 1.5f;
            float t = (float)(rng.NextDouble() * 2 - 1) * edge;
            Vector3 p;
            switch (rng.Next(4))
            {
                case 0: p = new Vector3(t, 0, -edge); break;
                case 1: p = new Vector3(t, 0, edge); break;
                case 2: p = new Vector3(-edge, 0, t); break;
                default: p = new Vector3(edge, 0, t); break;
            }
            zombies.Add(new Zombie
            {
                Pos = p,
                Health = 100f + (wave - 1) * 30f,
                Speed = Math.Min(1.8f + wave * 0.25f + (float)rng.NextDouble() * 0.6f, 6.5f),
                Anim = (float)rng.NextDouble() * 6f,
                AttackCd = 0.5f
            });
        }

        void PushOut(ref Vector3 p, float r)
        {
            foreach (var c in crates)
            {
                float cx = MathHelper.Clamp(p.X, c.Min.X, c.Max.X);
                float cz = MathHelper.Clamp(p.Z, c.Min.Z, c.Max.Z);
                float dx = p.X - cx, dz = p.Z - cz;
                float d2 = dx * dx + dz * dz;
                if (d2 >= r * r) continue;

                if (d2 > 1e-6f)
                {
                    float d = MathF.Sqrt(d2);
                    p.X += dx / d * (r - d);
                    p.Z += dz / d * (r - d);
                }
                else
                {
                    // Center is inside the box: exit through the nearest face.
                    float l = p.X - c.Min.X, rr = c.Max.X - p.X, t = p.Z - c.Min.Z, b = c.Max.Z - p.Z;
                    float m = Math.Min(Math.Min(l, rr), Math.Min(t, b));
                    if (m == l) p.X = c.Min.X - r;
                    else if (m == rr) p.X = c.Max.X + r;
                    else if (m == t) p.Z = c.Min.Z - r;
                    else p.Z = c.Max.Z + r;
                }
            }
            float lim = ArenaHalf - 0.5f;
            p.X = MathHelper.Clamp(p.X, -lim, lim);
            p.Z = MathHelper.Clamp(p.Z, -lim, lim);
        }

        // ---------------------------------------------------------------- DRAW

        protected override void Draw(GameTime gameTime)
        {
            GraphicsDevice.Clear(sky);
            GraphicsDevice.BlendState = BlendState.Opaque;
            GraphicsDevice.DepthStencilState = DepthStencilState.Default;
            GraphicsDevice.RasterizerState = RasterizerState.CullNone;
            GraphicsDevice.SetVertexBuffer(vb);
            GraphicsDevice.Indices = ib;

            fx.View = Matrix.CreateLookAt(Eye, Eye + Forward, Vector3.Up);
            fx.Projection = proj;
            fx.FogEnabled = true;
            fx.LightingEnabled = true;

            // Ground and boundary walls
            float s = ArenaHalf * 2f;
            DrawBox(Matrix.Identity, new Vector3(0, -0.25f, 0), new Vector3(s, 0.5f, s), new Color(45, 48, 44));
            var wallCol = new Color(70, 66, 62);
            DrawBox(Matrix.Identity, new Vector3(0, 2, -ArenaHalf), new Vector3(s, 4, 0.6f), wallCol);
            DrawBox(Matrix.Identity, new Vector3(0, 2, ArenaHalf), new Vector3(s, 4, 0.6f), wallCol);
            DrawBox(Matrix.Identity, new Vector3(-ArenaHalf, 2, 0), new Vector3(0.6f, 4, s), wallCol);
            DrawBox(Matrix.Identity, new Vector3(ArenaHalf, 2, 0), new Vector3(0.6f, 4, s), wallCol);

            // Crates
            foreach (var c in crates)
            {
                Vector3 size = c.Max - c.Min;
                DrawBox(Matrix.Identity, (c.Min + c.Max) * 0.5f, size, new Color(110, 80, 50));
            }

            foreach (var z in zombies) DrawZombie(z);

            DrawGun();
            DrawHud();

            base.Draw(gameTime);
        }

        void DrawBox(Matrix parent, Vector3 offset, Vector3 size, Color c)
        {
            fx.World = Matrix.CreateScale(size) * Matrix.CreateTranslation(offset) * parent;
            fx.DiffuseColor = c.ToVector3();
            fx.CurrentTechnique.Passes[0].Apply();
            GraphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, 12);
        }

        void DrawZombie(Zombie z)
        {
            Matrix parent = Matrix.CreateRotationY(z.Facing) * Matrix.CreateTranslation(z.Pos);
            float sw = MathF.Sin(z.Anim) * 0.5f;
            float bob = MathF.Sin(z.Anim * 2f) * 0.04f;

            var pants = new Color(60, 70, 90);
            var shirt = new Color(90, 60, 50);
            var skin = new Color(110, 150, 100);

            DrawBox(parent, new Vector3(-0.18f, 0.4f, sw * 0.4f), new Vector3(0.25f, 0.8f, 0.28f), pants);
            DrawBox(parent, new Vector3(0.18f, 0.4f, -sw * 0.4f), new Vector3(0.25f, 0.8f, 0.28f), pants);
            DrawBox(parent, new Vector3(0, 1.15f + bob, 0), new Vector3(0.6f, 0.7f, 0.35f), shirt);
            DrawBox(parent, new Vector3(0, 1.75f + bob, 0), new Vector3(0.34f, 0.34f, 0.34f), skin);
            DrawBox(parent, new Vector3(-0.4f, 1.3f + bob, -0.35f), new Vector3(0.18f, 0.18f, 0.7f), skin);
            DrawBox(parent, new Vector3(0.4f, 1.3f + bob, -0.35f), new Vector3(0.18f, 0.18f, 0.7f), skin);
            DrawBox(parent, new Vector3(-0.08f, 1.78f + bob, -0.18f), new Vector3(0.06f, 0.06f, 0.04f), new Color(255, 40, 30));
            DrawBox(parent, new Vector3(0.08f, 1.78f + bob, -0.18f), new Vector3(0.06f, 0.06f, 0.04f), new Color(255, 40, 30));
        }

        void DrawGun()
        {
            GraphicsDevice.Clear(ClearOptions.DepthBuffer, Color.Black, 1f, 0);
            fx.View = Matrix.Identity;
            fx.FogEnabled = false;

            float drop = reloading ? MathF.Sin((1f - reloadT / ReloadTime) * MathF.PI) * 0.35f : 0f;
            Vector3 o = new Vector3(0.28f, -0.28f - drop + 0.02f * kick, -0.55f + 0.08f * kick);
            Matrix m = Matrix.CreateTranslation(o);

            DrawBox(m, new Vector3(0, 0, 0), new Vector3(0.07f, 0.1f, 0.45f), new Color(40, 40, 44));
            DrawBox(m, new Vector3(0, 0.01f, -0.35f), new Vector3(0.04f, 0.04f, 0.3f), new Color(25, 25, 28));
            DrawBox(m, new Vector3(0, -0.1f, 0.1f), new Vector3(0.06f, 0.14f, 0.07f), new Color(60, 45, 35));

            if (flash > 0)
            {
                fx.LightingEnabled = false;
                DrawBox(m, new Vector3(0, 0.01f, -0.55f), new Vector3(0.12f, 0.12f, 0.1f), new Color(255, 220, 100));
                fx.LightingEnabled = true;
            }
        }

        void Rect(int x, int y, int w, int h, Color c)
        {
            sb.Draw(pixel, new Rectangle(x, y, w, h), c);
        }

        void DrawHud()
        {
            int W = GraphicsDevice.Viewport.Width, H = GraphicsDevice.Viewport.Height;
            int cx = W / 2, cy = H / 2;

            GraphicsDevice.DepthStencilState = DepthStencilState.None;
            sb.Begin();

            // Crosshair
            Color ch = hitMarker > 0 ? Color.Red : Color.White;
            Rect(cx - 12, cy - 1, 8, 2, ch);
            Rect(cx + 4, cy - 1, 8, 2, ch);
            Rect(cx - 1, cy - 12, 2, 8, ch);
            Rect(cx - 1, cy + 4, 2, 8, ch);

            // Health bar
            Rect(20, H - 40, 224, 20, new Color(0, 0, 0, 160));
            Color hc = Color.Lerp(Color.Red, Color.LimeGreen, health / 100f);
            Rect(22, H - 38, (int)(220 * health / 100f), 16, hc);

            // Ammo pips
            for (int i = 0; i < MagSize; i++)
                Rect(W - 30 - i * 14, H - 40, 10, 20, i < mag ? new Color(255, 210, 90) : new Color(60, 60, 60));
            if (reloading)
            {
                float t = 1f - reloadT / ReloadTime;
                Rect(W - 30 - (MagSize - 1) * 14, H - 50, (int)((MagSize * 14 - 4) * t), 4, Color.White);
            }

            // Damage and low-health overlays
            if (redFlash > 0) Rect(0, 0, W, H, Color.Red * (redFlash * 0.5f));
            if (health < 40f && !gameOver) Rect(0, 0, W, H, Color.DarkRed * ((40f - health) / 40f * 0.35f));
            if (gameOver) Rect(0, 0, W, H, Color.Black * 0.6f);

            sb.End();
        }
    }
}

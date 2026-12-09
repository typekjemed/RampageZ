using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace ZombieSurvival
{
    public partial class ZombieGame : Game
    {
        const float ArenaHalf = 40f;
        const float ZRadius = 0.4f;
        const float SwapTime = 0.3f;
        const float EntityTop = 1.9f;      // walls/props that start above this height don't block movement

        // points (kept low so the whole map can't be bought in a couple of waves)
        const int StartPoints = 300, PtsHit = 2, PtsKill = 20, PtsHead = 40, PtsKnife = 50, PtsRepair = 5;

        static readonly int[] FpsOptions = { 30, 60, 90, 120, 144, 165, 240, 0 };   // 0 = unlimited

        GameState state = GameState.Menu;
        GraphicsDeviceManager gfx;
        SpriteBatch sb;
        BasicEffect fx;
        Matrix proj;
        float time;

        // settings (saved to settings.cfg next to the game)
        int fpsIndex = 3;           // 120 by default
        bool vsync, showFps, borderless = true;
        int volumeStep = 10;        // master volume in tenths
        readonly Stopwatch fpsWatch = Stopwatch.StartNew();
        double fpsLast;
        int fpsFrames;
        float fpsShown;

        Texture2D white, texDirt, texConcrete, texCeiling, texBrick, texPlaster, texCrate;
        Texture2D texContRed, texContBlue, texContGreen, texBarrelR, texBarrelB;
        Texture2D texWood, texMetal, texTiles, texTilesLab, texCarpet, texDoor, texPlank, texMystery, texGenerator;
        Texture2D texFlesh, texCloth, texGun, texMoon, texBlood1, texBlood2, texHelipad;

        Mesh cube;
        readonly List<Mesh> meshes = new List<Mesh>();
        readonly Random rng = new Random();

        // player
        Vector3 pPos, vel;
        float yaw, pitch, vy, health, sinceHit, curSpeed;
        int points;
        float redFlash, hitMarker, bobT, bobAmt, swayX, swayY, landDip;
        bool airborne;
        float punchPitch, punchYaw;     // temporary view kick from recoil
        int lastStep;

        // waves
        int wave, toSpawn;
        float spawnT, interT, waveBanner;

        // input
        KeyboardState prevKb;
        MouseState prevMs;
        int prevWheel;
        bool firstFrame = true;
        float uiScale = 1f;

        Vector3 Eye { get { return pPos + new Vector3(0, 1.7f, 0); } }

        Vector3 Forward
        {
            get
            {
                float py = MathHelper.Clamp(pitch + punchPitch, -1.5f, 1.5f), yw = yaw + punchYaw;
                float cp = MathF.Cos(py);
                return new Vector3(-MathF.Sin(yw) * cp, MathF.Sin(py), -MathF.Cos(yw) * cp);
            }
        }

        public ZombieGame()
        {
            LoadSettings();

            gfx = new GraphicsDeviceManager(this);
            if (borderless)
            {
                var dm = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
                gfx.PreferredBackBufferWidth = dm.Width;
                gfx.PreferredBackBufferHeight = dm.Height;
                gfx.HardwareModeSwitch = false;     // borderless fullscreen (no resolution change)
                gfx.IsFullScreen = true;
            }
            else
            {
                gfx.PreferredBackBufferWidth = 1280;
                gfx.PreferredBackBufferHeight = 720;
                gfx.IsFullScreen = false;
            }
            gfx.PreferMultiSampling = true;
            ApplyFrameLimit();
            IsMouseVisible = true;
            Window.Title = "Zombie Survival";
        }

        // ============================================================ SETTINGS

        static string SettingsPath { get { return Path.Combine(AppContext.BaseDirectory, "settings.cfg"); } }

        void LoadSettings()
        {
            try
            {
                if (!File.Exists(SettingsPath)) return;
                foreach (string line in File.ReadAllLines(SettingsPath))
                {
                    string[] kv = line.Split('=');
                    if (kv.Length != 2) continue;
                    int v;
                    if (!int.TryParse(kv[1].Trim(), out v)) continue;
                    switch (kv[0].Trim())
                    {
                        case "fps": if (v >= 0 && v < FpsOptions.Length) fpsIndex = v; break;
                        case "vsync": vsync = v != 0; break;
                        case "showfps": showFps = v != 0; break;
                        case "fullscreen": borderless = v != 0; break;
                        case "volume": if (v >= 0 && v <= 10) volumeStep = v; break;
                    }
                }
            }
            catch (Exception) { }
        }

        void SaveSettings()
        {
            try
            {
                File.WriteAllLines(SettingsPath, new[]
                {
                    "fps=" + fpsIndex,
                    "vsync=" + (vsync ? 1 : 0),
                    "showfps=" + (showFps ? 1 : 0),
                    "fullscreen=" + (borderless ? 1 : 0),
                    "volume=" + volumeStep
                });
            }
            catch (Exception) { }
        }

        /// <summary>The frame-rate limiter. VSync must be off for limits above your monitor's refresh rate to have any effect.</summary>
        void ApplyFrameLimit()
        {
            int lim = FpsOptions[fpsIndex];
            IsFixedTimeStep = lim > 0;
            if (lim > 0) TargetElapsedTime = TimeSpan.FromSeconds(1.0 / lim);
            gfx.SynchronizeWithVerticalRetrace = vsync;
        }

        void ChangeSetting(int idx, int dir)
        {
            switch (idx)
            {
                case 0:
                    fpsIndex = (fpsIndex + dir + FpsOptions.Length) % FpsOptions.Length;
                    ApplyFrameLimit();
                    gfx.ApplyChanges();
                    break;
                case 1:
                    vsync = !vsync;
                    ApplyFrameLimit();
                    gfx.ApplyChanges();
                    break;
                case 2:
                    showFps = !showFps;
                    break;
                case 4:
                    volumeStep = Math.Clamp(volumeStep + dir, 0, 10);
                    if (audioOk) SoundEffect.MasterVolume = volumeStep / 10f;
                    Snd(sClick, 0.8f);
                    break;
                case 3:
                    ToggleFullscreen();
                    break;
            }
            SaveSettings();
        }

        void ToggleFullscreen()
        {
            borderless = !borderless;
            if (borderless)
            {
                var dm = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
                gfx.PreferredBackBufferWidth = dm.Width;
                gfx.PreferredBackBufferHeight = dm.Height;
                gfx.HardwareModeSwitch = false;
                gfx.IsFullScreen = true;
            }
            else
            {
                gfx.IsFullScreen = false;
                gfx.PreferredBackBufferWidth = 1280;
                gfx.PreferredBackBufferHeight = 720;
            }
            gfx.ApplyChanges();
            firstFrame = true;
        }

        void SetState(GameState s)
        {
            state = s;
            IsMouseVisible = (s == GameState.Menu || s == GameState.Paused);
            menuSel = 0;
            showControls = false;
            showSettings = false;
            if (s == GameState.Playing) firstFrame = true;
        }

        // ============================================================ CONTENT

        protected override void LoadContent()
        {
            sb = new SpriteBatch(GraphicsDevice);
            white = new Texture2D(GraphicsDevice, 1, 1);
            white.SetData(new[] { Color.White });

            GraphicsDevice gd = GraphicsDevice;
            texDirt = TextureFactory.Dirt(gd);
            texConcrete = TextureFactory.Concrete(gd, 0.9f, true);
            texCeiling = TextureFactory.Concrete(gd, 0.45f, false);
            texBrick = TextureFactory.Brick(gd);
            texPlaster = TextureFactory.Plaster(gd);
            texCrate = TextureFactory.Crate(gd);
            texContRed = TextureFactory.Container(gd, new Color(150, 45, 40));
            texContBlue = TextureFactory.Container(gd, new Color(40, 75, 130));
            texContGreen = TextureFactory.Container(gd, new Color(50, 105, 70));
            texBarrelR = TextureFactory.Barrel(gd, new Color(160, 50, 40));
            texBarrelB = TextureFactory.Barrel(gd, new Color(45, 80, 140));
            texWood = TextureFactory.WoodFloor(gd);
            texMetal = TextureFactory.MetalPlate(gd);
            texTiles = TextureFactory.Tiles(gd, new Color(200, 200, 195), new Color(70, 70, 66), true);
            texTilesLab = TextureFactory.Tiles(gd, new Color(170, 205, 200), new Color(60, 80, 78), false);
            texCarpet = TextureFactory.Carpet(gd);
            texDoor = TextureFactory.Door(gd);
            texPlank = TextureFactory.Plank(gd);
            texMystery = TextureFactory.MysteryBox(gd);
            texGenerator = TextureFactory.Generator(gd);
            texFlesh = TextureFactory.Flesh(gd);
            texCloth = TextureFactory.Cloth(gd);
            texGun = TextureFactory.GunMetal(gd);
            texMoon = TextureFactory.Moon(gd);
            texBlood1 = TextureFactory.Blood(gd, 11);
            texBlood2 = TextureFactory.Blood(gd, 47);
            texHelipad = TextureFactory.Helipad(gd);

            fx = new BasicEffect(GraphicsDevice);
            fx.TextureEnabled = true;
            fx.LightingEnabled = true;
            fx.PreferPerPixelLighting = true;
            fx.AmbientLightColor = new Vector3(0.34f, 0.37f, 0.46f);
            fx.SpecularColor = Vector3.Zero;
            fx.DirectionalLight0.Enabled = true;
            fx.DirectionalLight0.Direction = Vector3.Normalize(new Vector3(-0.5f, -1f, -0.35f));
            fx.DirectionalLight0.DiffuseColor = new Vector3(0.70f, 0.75f, 0.95f);
            fx.DirectionalLight0.SpecularColor = Vector3.Zero;
            fx.DirectionalLight1.Enabled = true;
            fx.DirectionalLight1.Direction = Vector3.Normalize(new Vector3(0.6f, -0.3f, 0.7f));
            fx.DirectionalLight1.DiffuseColor = new Vector3(0.22f, 0.19f, 0.14f);
            fx.DirectionalLight1.SpecularColor = Vector3.Zero;
            fx.DirectionalLight2.Enabled = false;
            fx.FogColor = TextureFactory.Sky.ToVector3();
            fx.FogStart = 12f;
            fx.FogEnd = 60f;

            InitAudio();
            BuildWorld();
            BuildNav();

            var cb = new MeshBuilder();
            cb.AddBox(new Vector3(-0.5f), new Vector3(0.5f), 0f);
            cube = cb.Build(GraphicsDevice, white);

            ResetGame();
        }

        // ============================================================ GAME FLOW

        void StartGame()
        {
            ResetGame();
            SetState(GameState.Playing);
        }

        void ResetGame()
        {
            ResetPlayer();
            ResetWorld();
        }

        void ResetPlayer()
        {
            pPos = new Vector3(0f, 0f, 24f);
            vel = Vector3.Zero;
            yaw = 0f; pitch = 0f; vy = 0f;
            health = 100f; sinceHit = 99f; points = StartPoints; curSpeed = 0f;
            redFlash = 0f; hitMarker = 0f; msgT = 0f; waveBanner = 0f;
            bobT = 0f; bobAmt = 0f; swayX = 0f; swayY = 0f; landDip = 0f; airborne = false;
            punchPitch = 0f; punchYaw = 0f; lastStep = 0;
            wave = 0; toSpawn = 0; spawnT = 0f; interT = 5f;
            zombies.Clear();
            ragdolls.Clear();
            ResetWeapons();
        }

        void WinGame()
        {
            heliOn = true;
            heliLift = 0f;
            SetState(GameState.Won);
        }

        // ============================================================ UPDATE

        protected override void Update(GameTime gameTime)
        {
            float dt = Math.Min((float)gameTime.ElapsedGameTime.TotalSeconds, 0.05f);
            KeyboardState kb = Keyboard.GetState();
            MouseState ms = Mouse.GetState();
            uiScale = GraphicsDevice.Viewport.Height / 720f;
            time += dt;

            if (Pressed(kb, Keys.F11)) { ToggleFullscreen(); SaveSettings(); }

            switch (state)
            {
                case GameState.Menu:
                case GameState.Paused:
                    UpdateMenu(kb, ms);
                    break;
                case GameState.Playing:
                    UpdatePlaying(dt, kb, ms);
                    break;
                case GameState.GameOver:
                    UpdateRagdolls(dt);
                    if (Pressed(kb, Keys.Enter)) StartGame();
                    else if (Pressed(kb, Keys.Escape)) { ResetGame(); SetState(GameState.Menu); }
                    break;
                case GameState.Won:
                    heliLift += dt * (1.5f + heliLift * 0.35f);
                    UpdateRagdolls(dt);
                    if (Pressed(kb, Keys.Enter)) StartGame();
                    else if (Pressed(kb, Keys.Escape)) { ResetGame(); SetState(GameState.Menu); }
                    break;
            }

            prevKb = kb;
            prevMs = ms;
            prevWheel = ms.ScrollWheelValue;
            UpdateAudio(dt);
            base.Update(gameTime);
        }

        void UpdateMenu(KeyboardState kb, MouseState ms)
        {
            bool click = ms.LeftButton == ButtonState.Pressed && prevMs.LeftButton == ButtonState.Released;

            if (showControls)
            {
                if (click || Pressed(kb, Keys.Escape) || Pressed(kb, Keys.Enter) || Pressed(kb, Keys.Space)) showControls = false;
                return;
            }

            string[] items = showSettings ? SettingsItems() : MenuItems();
            Rectangle[] rects = MenuRects(items.Length);

            if (Pressed(kb, Keys.Up) || Pressed(kb, Keys.W)) menuSel = (menuSel + items.Length - 1) % items.Length;
            if (Pressed(kb, Keys.Down) || Pressed(kb, Keys.S)) menuSel = (menuSel + 1) % items.Length;
            menuSel = Math.Min(menuSel, items.Length - 1);

            if (ms.X != prevMs.X || ms.Y != prevMs.Y)
                for (int i = 0; i < rects.Length; i++)
                    if (rects[i].Contains(ms.X, ms.Y)) menuSel = i;

            if (showSettings)
            {
                bool left = Pressed(kb, Keys.Left) || Pressed(kb, Keys.A);
                bool right = Pressed(kb, Keys.Right) || Pressed(kb, Keys.D);
                if (menuSel < 5 && (left || right)) ChangeSetting(menuSel, right ? 1 : -1);
            }

            bool clicked = false;
            if (click)
                for (int i = 0; i < rects.Length; i++)
                    if (rects[i].Contains(ms.X, ms.Y)) { menuSel = i; clicked = true; }

            if (Pressed(kb, Keys.Enter) || Pressed(kb, Keys.Space) || clicked)
            {
                if (showSettings)
                {
                    if (menuSel == 5) { showSettings = false; menuSel = 1; }
                    else ChangeSetting(menuSel, 1);
                }
                else MenuActivate(items[menuSel]);
            }
            else if (Pressed(kb, Keys.Escape))
            {
                if (showSettings) { showSettings = false; menuSel = 1; }
                else if (state == GameState.Paused) SetState(GameState.Playing);
            }
        }

        void MenuActivate(string item)
        {
            Snd(sClick, 0.7f);
            if (item == "START GAME") StartGame();
            else if (item == "RESUME") SetState(GameState.Playing);
            else if (item == "SETTINGS") { showSettings = true; menuSel = 0; }
            else if (item == "CONTROLS") showControls = true;
            else if (item == "MAIN MENU") { ResetGame(); SetState(GameState.Menu); }
            else if (item == "QUIT") Exit();
        }

        void UpdatePlaying(float dt, KeyboardState kb, MouseState ms)
        {
            if (!IsActive || Pressed(kb, Keys.Escape))
            {
                SetState(GameState.Paused);
                return;
            }

            // ---- mouse look (slower while zoomed in) + a little weapon sway that follows it
            var center = new Point(GraphicsDevice.Viewport.Width / 2, GraphicsDevice.Viewport.Height / 2);
            float sens = 0.0025f * (CurrentFov() / 70f);
            float mdx = 0f, mdy = 0f;
            if (firstFrame) firstFrame = false;
            else
            {
                mdx = ms.X - center.X;
                mdy = ms.Y - center.Y;
                yaw -= mdx * sens;
                pitch -= mdy * sens;
                pitch = MathHelper.Clamp(pitch, -1.45f, 1.45f);
            }
            Mouse.SetPosition(center.X, center.Y);
            float follow = 1f - MathF.Exp(-12f * dt);
            swayX = MathHelper.Lerp(swayX, MathHelper.Clamp(-mdx * 0.0007f, -0.05f, 0.05f), follow);
            swayY = MathHelper.Lerp(swayY, MathHelper.Clamp(mdy * 0.0007f, -0.04f, 0.04f), follow);

            redFlash = Math.Max(0f, redFlash - dt);
            float settle = MathF.Exp(-8f * dt);          // the recoil kick eases back towards where you were aiming
            punchPitch *= settle;
            punchYaw *= settle;
            hitMarker -= dt;
            sinceHit += dt;
            waveBanner = Math.Max(0f, waveBanner - dt);
            msgT -= dt;

            // ---- movement with acceleration so counter-strafing works like in CS
            Vector3 fwd = new Vector3(-MathF.Sin(yaw), 0, -MathF.Cos(yaw));
            Vector3 right = new Vector3(MathF.Cos(yaw), 0, -MathF.Sin(yaw));
            Vector3 wish = Vector3.Zero;
            if (kb.IsKeyDown(Keys.W)) wish += fwd;
            if (kb.IsKeyDown(Keys.S)) wish -= fwd;
            if (kb.IsKeyDown(Keys.D)) wish += right;
            if (kb.IsKeyDown(Keys.A)) wish -= right;
            if (wish != Vector3.Zero) wish.Normalize();

            float maxSpeed = (kb.IsKeyDown(Keys.LeftShift) ? 8f : 5f) * (1f - 0.35f * AdsE);
            Vector3 target = wish * maxSpeed;
            float rate;
            if (wish == Vector3.Zero) rate = 22f;                           // coasting to a stop
            else if (Vector3.Dot(vel, wish) < -0.3f) rate = 80f;            // counter-strafe: braking hard against motion
            else rate = 50f;                                                // accelerating
            Vector3 diff = target - vel;
            float dl = diff.Length();
            float stepV = rate * dt;
            vel = dl <= stepV ? target : vel + diff / dl * stepV;

            Vector3 old = pPos;
            pPos += vel * dt;
            PushOut(ref pPos, 0.4f, true);

            // ---- vertical: stand on the highest floor / stair surface under you, fall when there is none
            float groundY = SurfaceHeight(pPos.X, pPos.Z, pPos.Y);
            bool grounded = vy <= 0f && pPos.Y - groundY < 0.15f;
            if (grounded)
            {
                pPos.Y = groundY;
                vy = 0f;
                if (kb.IsKeyDown(Keys.Space)) { vy = 6f; grounded = false; }
            }
            if (!grounded)
            {
                vy -= 18f * dt;
                pPos.Y += vy * dt;
                if (pPos.Y <= groundY && vy <= 0f)
                {
                    if (vy < -3f) { landDip = 1f; Snd(sLand, 0.8f); }
                    pPos.Y = groundY;
                    vy = 0f;
                    grounded = true;
                }
            }
            airborne = !grounded;
            landDip = Math.Max(0f, landDip - dt * 5f);

            // real speed (after wall collisions) drives accuracy and the weapon bob
            float actual = new Vector3(pPos.X - old.X, 0f, pPos.Z - old.Z).Length() / Math.Max(dt, 0.0001f);
            curSpeed = MathHelper.Lerp(curSpeed, actual, 0.6f);
            float bobTarget = (grounded && curSpeed > 0.5f) ? MathF.Min(curSpeed / 5f, 1.6f) : 0f;
            bobAmt = MathHelper.Lerp(bobAmt, bobTarget, 1f - MathF.Exp(-10f * dt));
            if (grounded) bobT += dt * curSpeed * 1.5f;
            int stepIdx = (int)MathF.Floor(bobT / MathF.PI);
            if (stepIdx != lastStep)
            {
                lastStep = stepIdx;
                if (grounded && curSpeed > 1.5f) Snd(sStep, 0.28f + 0.1f * bobAmt, Rand(-0.15f, 0.1f));
            }

            UpdateWeapons(dt, kb, ms);
            UpdateInteract(dt, kb);
            UpdateDoors(dt);
            UpdateBoxes(dt);
            UpdateZombies(dt);
            UpdateRagdolls(dt);
            UpdateWaves(dt);

            // slow health regeneration: starts 6 s after the last hit, 6 hp per second
            if (state == GameState.Playing && sinceHit > 6f && health < 100f)
                health = Math.Min(100f, health + 6f * dt);
        }

        // ============================================================ DRAW

        protected override void Draw(GameTime gameTime)
        {
            GraphicsDevice.Clear(TextureFactory.Sky);
            GraphicsDevice.BlendState = BlendState.Opaque;
            GraphicsDevice.DepthStencilState = DepthStencilState.Default;
            GraphicsDevice.RasterizerState = RasterizerState.CullNone;
            GraphicsDevice.SamplerStates[0] = SamplerState.AnisotropicWrap;

            proj = Matrix.CreatePerspectiveFieldOfView(MathHelper.ToRadians(CurrentFov()), GraphicsDevice.Viewport.AspectRatio, 0.08f, 220f);

            Vector3 eye, fwd;
            if (state == GameState.Menu)
            {
                float a = time * 0.18f;
                eye = new Vector3(0f, 2.4f, 21f);
                fwd = new Vector3(-MathF.Sin(a), -0.08f, -MathF.Cos(a));
            }
            else
            {
                eye = Eye;
                fwd = Forward;
            }
            fx.View = Matrix.CreateLookAt(eye, eye + fwd, Vector3.Up);
            fx.Projection = proj;

            DrawScene(eye);

            if (state == GameState.Menu)
            {
                DrawMenu();
            }
            else
            {
                if (state != GameState.Won) DrawViewModel();
                DrawHud();
                if (state == GameState.Paused) DrawMenu();
            }

            // fps counter
            fpsFrames++;
            double now = fpsWatch.Elapsed.TotalSeconds;
            if (now - fpsLast >= 0.5)
            {
                fpsShown = (float)(fpsFrames / (now - fpsLast));
                fpsFrames = 0;
                fpsLast = now;
            }
            if (showFps) DrawFps();

            base.Draw(gameTime);
        }

        void DrawScene(Vector3 eye)
        {
            // moon (unlit, no fog)
            fx.FogEnabled = false;
            fx.LightingEnabled = false;
            Vector3 moonPos = eye + Vector3.Normalize(new Vector3(-0.45f, 0.5f, -0.75f)) * 150f;
            Matrix moonWorld = Matrix.CreateScale(new Vector3(22f, 22f, 0.1f)) * Matrix.CreateBillboard(moonPos, eye, Vector3.Up, null);
            DrawCubeWorld(moonWorld, texMoon, Color.White);

            fx.FogEnabled = true;
            fx.LightingEnabled = true;
            foreach (Mesh m in meshes)
            {
                fx.World = Matrix.Identity;
                fx.Texture = m.Texture;
                fx.DiffuseColor = Vector3.One;
                fx.CurrentTechnique.Passes[0].Apply();
                m.Draw(GraphicsDevice);
            }

            DrawDecals();
            DrawMapObjects();
            foreach (Zombie z in zombies) DrawZombie(z);
            foreach (Ragdoll r in ragdolls) DrawRagdoll(r);
        }

        void DrawCubeWorld(Matrix world, Texture2D tex, Color tint)
        {
            fx.World = world;
            fx.Texture = tex;
            fx.DiffuseColor = tint.ToVector3();
            fx.CurrentTechnique.Passes[0].Apply();
            cube.Draw(GraphicsDevice);
        }

        void DrawCube(Matrix parent, Vector3 offset, Vector3 size, Texture2D tex, Color tint)
        {
            DrawCubeWorld(Matrix.CreateScale(size) * Matrix.CreateTranslation(offset) * parent, tex, tint);
        }

        /// <summary>Self-lit box (lamps, eyes, muzzle flash, status lights).</summary>
        void DrawGlow(Matrix parent, Vector3 offset, Vector3 size, Vector3 color)
        {
            fx.EmissiveColor = color;
            DrawCube(parent, offset, size, white, Color.Black);
            fx.EmissiveColor = Vector3.Zero;
        }
    }
}

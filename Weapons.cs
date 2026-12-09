using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace ZombieSurvival
{
    public partial class ZombieGame
    {
        // id: 0 glock, 1 magnum, 2 smg, 3 rifle, 4 shotgun, 5 lmg, 6 sniper
        // Recoil = camera kick per shot in radians (part of it stays, so you have to pull down)
        static readonly WeaponDef[] Defs =
        {
            new WeaponDef { Name = "GLOCK", MagSize = 17, StartReserve = 85, MaxReserve = 119, Pellets = 1, WallCost = 0,
                FireDelay = 0.12f, ReloadTime = 1.4f, BodyDamage = 40f, Spread = 0.004f, MoveSpread = 0.035f,
                Bloom = 0.006f, MaxBloom = 0.02f, Recoil = 0.014f, MuzzleZ = -0.17f, Auto = false },
            new WeaponDef { Name = "MAGNUM", MagSize = 6, StartReserve = 36, MaxReserve = 60, Pellets = 1, WallCost = 0,
                FireDelay = 0.45f, ReloadTime = 2.6f, BodyDamage = 130f, Spread = 0.003f, MoveSpread = 0.05f,
                Bloom = 0.012f, MaxBloom = 0.03f, Recoil = 0.05f, MuzzleZ = -0.32f, Auto = false },
            new WeaponDef { Name = "SMG", MagSize = 32, StartReserve = 160, MaxReserve = 256, Pellets = 1, WallCost = 1000,
                FireDelay = 0.075f, ReloadTime = 1.9f, BodyDamage = 35f, Spread = 0.007f, MoveSpread = 0.045f,
                Bloom = 0.003f, MaxBloom = 0.035f, Recoil = 0.010f, MuzzleZ = -0.38f, Auto = true },
            new WeaponDef { Name = "RIFLE", MagSize = 30, StartReserve = 150, MaxReserve = 240, Pellets = 1, WallCost = 1800,
                FireDelay = 0.10f, ReloadTime = 2.2f, BodyDamage = 55f, Spread = 0.005f, MoveSpread = 0.06f,
                Bloom = 0.004f, MaxBloom = 0.03f, Recoil = 0.017f, MuzzleZ = -0.64f, Auto = true },
            new WeaponDef { Name = "SHOTGUN", MagSize = 6, StartReserve = 36, MaxReserve = 60, Pellets = 8, WallCost = 1200,
                FireDelay = 0.85f, ReloadTime = 2.5f, BodyDamage = 28f, Spread = 0.05f, MoveSpread = 0.02f,
                Bloom = 0f, MaxBloom = 0f, Recoil = 0.065f, MuzzleZ = -0.85f, Auto = false },
            new WeaponDef { Name = "LMG", MagSize = 100, StartReserve = 200, MaxReserve = 300, Pellets = 1, WallCost = 2500,
                FireDelay = 0.085f, ReloadTime = 5.0f, BodyDamage = 55f, Spread = 0.006f, MoveSpread = 0.08f,
                Bloom = 0.004f, MaxBloom = 0.05f, Recoil = 0.014f, MuzzleZ = -0.82f, Auto = true },
            new WeaponDef { Name = "SNIPER", MagSize = 5, StartReserve = 30, MaxReserve = 40, Pellets = 1, WallCost = 0,
                FireDelay = 1.1f, ReloadTime = 3.0f, BodyDamage = 300f, Spread = 0.0008f, MoveSpread = 0.12f,
                Bloom = 0.02f, MaxBloom = 0.05f, Recoil = 0.075f, MuzzleZ = -1.0f, Auto = false }
        };

        // aiming down sights: where the model sits in view space so its sights line up with the screen centre, and the zoomed FOV
        static readonly Vector3[] AdsPos =
        {
            new Vector3(0f, -0.054f, -0.30f), new Vector3(0f, -0.052f, -0.36f), new Vector3(0f, -0.068f, -0.40f),
            new Vector3(0f, -0.075f, -0.44f), new Vector3(0f, -0.058f, -0.40f), new Vector3(0f, -0.085f, -0.50f),
            new Vector3(0f, -0.088f, -0.50f)
        };
        static readonly float[] AdsFov = { 58f, 56f, 55f, 50f, 58f, 52f, 22f };

        // slots 0 and 1 hold guns, 2 is the knife
        readonly WeaponState[] inv = new WeaponState[2];
        int cur, lastGun;
        bool reloading;
        float reloadT, fireCd, swapT, kick, flash, bloom;
        float knifeSwing, knifeCd, inspectT, adsT;
        bool knifeHitDone = true;
        const float KnifeDur = 0.5f, InspectDur = 3.4f;

        float AdsE { get { return adsT * adsT * (3f - 2f * adsT); } }

        static float Ease(float x) { return x * x * (3f - 2f * x); }
        static float Clamp01(float x) { return MathHelper.Clamp(x, 0f, 1f); }

        bool Pressed(KeyboardState kb, Keys k) { return kb.IsKeyDown(k) && !prevKb.IsKeyDown(k); }

        float CurrentFov()
        {
            if (cur >= 0 && cur < 2 && inv[cur] != null)
                return MathHelper.Lerp(70f, AdsFov[inv[cur].Id], AdsE);
            return 70f;
        }

        static WeaponState NewState(int id)
        {
            return new WeaponState { Id = id, Mag = Defs[id].MagSize, Reserve = Defs[id].StartReserve };
        }

        void ResetWeapons()
        {
            inv[0] = NewState(0);     // you start with just a pistol
            inv[1] = null;
            cur = 0; lastGun = 0;
            reloading = false; reloadT = 0f; fireCd = 0f; swapT = 0f; kick = 0f; flash = 0f; bloom = 0f;
            knifeSwing = 0f; knifeCd = 0f; inspectT = 0f; adsT = 0f; knifeHitDone = true;
        }

        int FindOwned(int id)
        {
            for (int i = 0; i < inv.Length; i++)
                if (inv[i] != null && inv[i].Id == id) return i;
            return -1;
        }

        /// <summary>Weapon boxes and wall buys: refill if you own it, fill the empty slot, otherwise replace the gun in your hands.</summary>
        void GiveWeapon(int id)
        {
            int owned = FindOwned(id);
            if (owned >= 0)
            {
                inv[owned].Mag = Defs[id].MagSize;
                inv[owned].Reserve = Defs[id].MaxReserve;
                SwitchTo(owned);
                return;
            }
            int slot = inv[1] == null ? 1 : (cur < 2 ? cur : lastGun);
            inv[slot] = NewState(id);
            cur = -1;               // force the raise animation even when replacing the held gun
            SwitchTo(slot);
        }

        void SwitchTo(int i)
        {
            if (i == cur || i < 0 || i > 2) return;
            if (i < 2 && inv[i] == null) return;
            cur = i;
            if (i < 2) lastGun = i;
            reloading = false;
            swapT = SwapTime;
            fireCd = Math.Max(fireCd, 0.2f);
            bloom = 0f;
            adsT = 0f;
            inspectT = 0f;
            Snd(sRack, 0.35f, 0.2f);
        }

        void CycleWeapon(int dir)
        {
            int[] slots = inv[1] != null ? new[] { 0, 1, 2 } : new[] { 0, 2 };
            int idx = Array.IndexOf(slots, cur);
            if (idx < 0) idx = 0;
            idx = (idx + dir + slots.Length) % slots.Length;
            SwitchTo(slots[idx]);
        }

        // ============================================================ UPDATE

        void UpdateWeapons(float dt, KeyboardState kb, MouseState ms)
        {
            if (Pressed(kb, Keys.D1)) SwitchTo(0);
            if (Pressed(kb, Keys.D2)) SwitchTo(1);
            if (Pressed(kb, Keys.D3)) SwitchTo(2);
            int wheel = ms.ScrollWheelValue - prevWheel;
            if (wheel != 0) CycleWeapon(wheel > 0 ? -1 : 1);

            fireCd -= dt;
            swapT = Math.Max(0f, swapT - dt);
            flash -= dt;
            kick = Math.Max(0f, kick - dt * 6f);
            bloom = Math.Max(0f, bloom - dt * 0.12f);
            knifeCd -= dt;

            bool lmb = ms.LeftButton == ButtonState.Pressed;
            bool lmbEdge = lmb && prevMs.LeftButton == ButtonState.Released;

            // aiming down sights: hold the right mouse button
            bool wantAds = ms.RightButton == ButtonState.Pressed && cur >= 0 && cur < 2 && !reloading && swapT <= 0f && !kb.IsKeyDown(Keys.LeftShift);
            adsT = MathHelper.Clamp(adsT + (wantAds ? 1f : -1f) * dt * 7f, 0f, 1f);

            if (inspectT > 0f)
            {
                inspectT += dt;
                if (inspectT >= InspectDur) inspectT = 0f;
            }

            if (knifeSwing > 0f)
            {
                knifeSwing -= dt;
                if (!knifeHitDone && knifeSwing <= 0.29f)     // contact at the end of the thrust
                {
                    knifeHitDone = true;
                    KnifeHit();
                }
            }

            if (cur == 2)
            {
                reloading = false;
                if (Pressed(kb, Keys.Y) && knifeSwing <= 0f && swapT <= 0f && inspectT <= 0f) inspectT = 0.001f;   // inspect
                if (lmbEdge && knifeCd <= 0f && swapT <= 0f)
                {
                    inspectT = 0f;
                    knifeSwing = KnifeDur;
                    knifeCd = 0.55f;
                    knifeHitDone = false;
                    Snd(sKnifeSwish, 0.7f, Rand(-0.1f, 0.1f));
                }
                return;
            }

            WeaponState ws = inv[cur];
            WeaponDef d = Defs[ws.Id];

            if (reloading)
            {
                reloadT -= dt;
                if (reloadT <= 0f)
                {
                    int take = Math.Min(d.MagSize - ws.Mag, ws.Reserve);
                    ws.Mag += take;
                    ws.Reserve -= take;
                    reloading = false;
                    Snd(sRack, 0.55f);
                }
            }
            else if (swapT <= 0f && ws.Reserve > 0 && ((kb.IsKeyDown(Keys.R) && ws.Mag < d.MagSize) || ws.Mag == 0))
            {
                reloading = true;
                reloadT = d.ReloadTime;
                Snd(sReload, 0.7f);
            }

            bool trigger = d.Auto ? lmb : lmbEdge;
            if (!reloading && swapT <= 0f && trigger && fireCd <= 0f)
            {
                if (ws.Mag > 0) Shoot(ws, d);
                else if (ws.Reserve == 0) { fireCd = 0.25f; Snd(sDry, 0.6f, -0.2f); }      // empty click
            }
        }

        /// <summary>
        /// CS-style accuracy: perfectly tight while (nearly) standing still, much looser while running,
        /// worse in the air, plus a little "bloom" from sustained fire. Aiming down sights tightens it.
        /// Counter-strafing (tapping the opposite key) stops you faster, so you get accurate sooner.
        /// </summary>
        float CurrentSpread(WeaponDef d)
        {
            float moveFactor = MathHelper.Clamp((curSpeed - 1.7f) / 6.5f, 0f, 1f);
            float aim = 1f - 0.5f * AdsE;
            float s = (d.Spread + d.MoveSpread * moveFactor + bloom) * aim;
            if (airborne) s += 0.07f;
            return s;
        }

        void Shoot(WeaponState ws, WeaponDef d)
        {
            float spread = CurrentSpread(d);

            ws.Mag--;
            fireCd = d.FireDelay;
            kick = 1f - 0.5f * AdsE;
            flash = 0.06f;
            bloom = Math.Min(bloom + d.Bloom, d.MaxBloom);
            Snd(sShot[ws.Id], 0.9f, Rand(-0.05f, 0.05f));

            Vector3 fwd = Forward;
            Vector3 right = Vector3.Normalize(Vector3.Cross(fwd, Vector3.Up));
            Vector3 up = Vector3.Cross(right, fwd);

            for (int p = 0; p < d.Pellets; p++)
            {
                Vector3 dir = fwd;
                if (spread > 0f)
                {
                    float ang = (float)(rng.NextDouble() * Math.PI * 2.0);
                    float rad = MathF.Sqrt((float)rng.NextDouble()) * spread;
                    dir = Vector3.Normalize(fwd + right * (MathF.Cos(ang) * rad) + up * (MathF.Sin(ang) * rad));
                }
                FireRay(new Ray(Eye, dir), d.BodyDamage, d.Pellets > 1 ? 5f : 7f);
            }

            // recoil: the view punches up (and a bit sideways), settles back, but part of the climb stays
            float rp = d.Recoil * (1f - 0.3f * AdsE);
            punchPitch += rp;
            punchYaw += Rand(-1f, 1f) * rp * 0.45f;
            pitch += rp * 0.35f;
            pitch = MathHelper.Clamp(pitch, -1.45f, 1.45f);
        }

        /// <summary>Hitscan: any headshot kills instantly, body shots do 'bodyDamage'.</summary>
        void FireRay(Ray ray, float bodyDamage, float ragPower)
        {
            float wallDist = float.MaxValue;
            foreach (BoundingBox c in solids)
            {
                float? dd = ray.Intersects(c);
                if (dd.HasValue && dd.Value < wallDist) wallDist = dd.Value;
            }

            Zombie best = null;
            float bestD = wallDist;
            bool head = false;
            foreach (Zombie z in zombies)
            {
                float? dh = ray.Intersects(HeadBox(z));
                if (dh.HasValue && dh.Value < bestD) { best = z; bestD = dh.Value; head = true; }
                float? db = ray.Intersects(BodyBox(z));
                if (db.HasValue && db.Value < bestD) { best = z; bestD = db.Value; head = false; }
            }
            if (best == null) return;

            points += PtsHit;
            hitMarker = 0.12f;
            SndAt(head ? sHead : sFlesh, best.Pos + new Vector3(0f, 1.2f, 0f), 0.8f, Rand(-0.1f, 0.1f));

            bool kill = head;
            if (!head)
            {
                best.Health -= bodyDamage;
                kill = best.Health <= 0f;
            }

            SpawnBlood(best, ray.Direction, head, kill);
            if (kill) KillZombie(best, ray.Direction, ragPower, head, head ? PtsHead : PtsKill);
            else
            {
                Vector3 push = ray.Direction; push.Y = 0f;
                if (push != Vector3.Zero) push.Normalize();
                best.Pos += push * 0.1f;
            }
        }

        void KnifeHit()
        {
            Vector3 f = Forward;
            f.Y = 0f;
            if (f == Vector3.Zero) return;
            f.Normalize();

            Zombie best = null;
            float bd = 2.4f;
            foreach (Zombie z in zombies)
            {
                if (MathF.Abs(z.Pos.Y - pPos.Y) > 1.6f) continue;
                Vector3 to = z.Pos - pPos;
                to.Y = 0f;
                float dd = to.Length();
                if (dd > bd) continue;
                if (dd > 0.01f && Vector3.Dot(to / dd, f) < 0.4f) continue;
                if (!ClearLine(pPos, z.Pos, 0.05f)) continue;
                best = z;
                bd = dd;
            }
            if (best == null) return;

            hitMarker = 0.12f;
            SndAt(sKnifeHit, best.Pos + new Vector3(0f, 1.2f, 0f), 0.9f, Rand(-0.1f, 0.1f));
            best.Health -= 150f;
            bool kill = best.Health <= 0f;
            SpawnBlood(best, f, false, kill);
            if (kill) KillZombie(best, f, 8f, false, PtsKnife);
            else
            {
                points += PtsHit;
                best.Pos += f * 0.4f;
            }
        }

        // ============================================================ VIEW MODEL

        void DrawViewModel()
        {
            if (cur >= 0 && cur < 2 && inv[cur] != null && inv[cur].Id == 6 && AdsE > 0.85f) return;   // looking through the sniper scope

            GraphicsDevice.Clear(ClearOptions.DepthBuffer, Color.Black, 1f, 0);
            fx.View = Matrix.Identity;
            fx.FogEnabled = false;
            fx.LightingEnabled = true;

            float ads = AdsE;
            float bobScale = 1f - ads * 0.85f;
            float bx = MathF.Sin(bobT) * 0.012f * bobAmt * bobScale + swayX;
            float by = -MathF.Abs(MathF.Sin(bobT)) * 0.016f * bobAmt * bobScale + swayY - landDip * 0.05f + MathF.Sin(time * 1.4f) * 0.0018f;
            float bz = MathF.Cos(bobT * 2f) * 0.006f * bobAmt * bobScale;
            float roll = MathF.Sin(bobT) * 0.025f * bobAmt * bobScale;
            float drop = swapT / SwapTime * 0.4f;

            if (cur == 2)
            {
                Vector3 hip = new Vector3(0.22f + bx, -0.24f - drop + by, -0.42f + bz);
                Matrix km;
                if (knifeSwing > 0f) km = KnifeStabPose(1f - knifeSwing / KnifeDur, hip);
                else if (inspectT > 0f) km = KnifeInspectPose(inspectT / InspectDur, hip);
                else km = Matrix.CreateRotationX(0.15f) * Matrix.CreateRotationZ(roll) * Matrix.CreateTranslation(hip);
                DrawKnifeModel(km);
                return;
            }

            WeaponState ws = inv[cur];
            WeaponDef d = Defs[ws.Id];
            float reloadP = reloading ? 1f - reloadT / d.ReloadTime : 0f;
            float reloadDrop = reloading ? MathF.Sin(reloadP * MathF.PI) * 0.35f : 0f;

            Vector3 hipPos = new Vector3(0.26f + bx, -0.27f - drop - reloadDrop + by, -0.5f + bz);
            Vector3 o = Vector3.Lerp(hipPos, AdsPos[ws.Id], ads);
            o.Y += 0.02f * kick;
            o.Z += (ws.Id == 4 ? 0.16f : 0.09f) * kick;
            float tilt = (reloading ? -MathF.Sin(reloadP * MathF.PI) * 0.5f : 0f) + 0.1f * kick;      // muzzle climbs with every shot
            Matrix m = Matrix.CreateRotationZ(roll * (1f - ads)) * Matrix.CreateRotationX(tilt) * Matrix.CreateTranslation(o);

            float pump = 0f;
            if (ws.Id == 4) pump = MathF.Sin(MathHelper.Clamp(1f - fireCd / d.FireDelay, 0f, 1f) * MathF.PI) * 0.12f;
            else if (ws.Id == 0) pump = ws.Mag == 0 ? 0.035f : 0.035f * MathF.Max(0f, kick * 1.6f - 0.6f);   // slide travel

            DrawWeaponModel(ws.Id, m, pump);

            if (flash > 0f)
            {
                float sz = ws.Id == 4 ? 0.2f : (ws.Id == 0 ? 0.07f : 0.12f);
                DrawGlow(m, new Vector3(0f, 0.02f, d.MuzzleZ), new Vector3(sz, sz, 0.1f), new Vector3(1f, 0.85f, 0.4f));
            }
        }

        /// <summary>Stab: pull the knife back, drive it straight forward, snap it back.</summary>
        Matrix KnifeStabPose(float p, Vector3 hip)
        {
            float wind = Ease(Clamp01(p / 0.22f));
            float thrust = Ease(Clamp01((p - 0.22f) / 0.2f));
            float ret = Ease(Clamp01((p - 0.55f) / 0.45f));
            float pull = wind * (1f - thrust);      // 0 -> 1 -> 0 : wind-up
            float ext = thrust * (1f - ret);        // 0 -> 1 -> 0 : extension
            Vector3 pos = hip + new Vector3(-0.03f * ext + 0.02f * pull, 0.03f * pull - 0.035f * ext, 0.15f * pull - 0.5f * ext);
            Matrix rot = Matrix.CreateRotationX(0.15f + 0.4f * pull - 0.2f * ext) * Matrix.CreateRotationY(0.3f * pull - 0.15f * ext);
            return rot * Matrix.CreateTranslation(pos);
        }

        /// <summary>Inspect: raise the knife, turn it to show the blade, roll it, flip it in the air, lower it.</summary>
        Matrix KnifeInspectPose(float t, Vector3 hip)
        {
            Vector3 center = new Vector3(0.02f, -0.13f, -0.36f);
            float raise = Ease(Clamp01(t / 0.18f)) * (1f - Ease(Clamp01((t - 0.86f) / 0.14f)));
            float turn = Ease(Clamp01((t - 0.18f) / 0.22f));
            float spin = Ease(Clamp01((t - 0.42f) / 0.28f));
            float toss = Ease(Clamp01((t - 0.72f) / 0.14f));
            Vector3 pos = Vector3.Lerp(hip, center, raise) + new Vector3(0f, 0.06f * MathF.Sin(toss * MathF.PI), 0f);
            Matrix rot = Matrix.CreateRotationZ(MathF.PI * 2f * spin)
                       * Matrix.CreateRotationX(-0.4f * raise + 0.15f * (1f - raise) + MathF.PI * 2f * toss)
                       * Matrix.CreateRotationY((-0.95f * turn + 0.45f * spin) * raise);
            return rot * Matrix.CreateTranslation(pos);
        }

        // ============================================================ MODELS

        void B(Matrix m, float x, float y, float z, float w, float h, float d, Texture2D tex, Color c)
        {
            DrawCube(m, new Vector3(x, y, z), new Vector3(w, h, d), tex, c);
        }

        /// <summary>
        /// Gun models built from boxes. Barrel points along -Z. Used for the view model, weapon boxes and wall buys.
        /// 'pump' is the shotgun's forend travel, or the pistol slide travel.
        /// Angled parts (grips, magazines, stocks) hang from a pivot placed inside the part above them so nothing floats.
        /// </summary>
        void DrawWeaponModel(int id, Matrix m, float pump)
        {
            Color metal = new Color(150, 152, 160), dark = new Color(85, 85, 92), black = new Color(30, 30, 34);
            Color steel = new Color(105, 107, 115), bright = new Color(225, 225, 230), brass = new Color(210, 165, 60);
            Color wood = new Color(190, 120, 70), poly = new Color(58, 60, 64);
            Texture2D G = texGun, P = texCloth;      // brushed metal / stippled polymer

            switch (id)
            {
                case 0: // pistol: polymer frame, serrated slide, angled stippled grip
                {
                    float s = pump;
                    Matrix gm = Matrix.CreateRotationX(-0.24f) * Matrix.CreateTranslation(0f, -0.006f, 0.026f) * m;
                    B(m, 0f, 0f, -0.04f, 0.031f, 0.022f, 0.175f, P, poly);                       // frame
                    B(m, 0f, -0.012f, -0.105f, 0.027f, 0.006f, 0.045f, G, steel);                 // accessory rail
                    B(m, 0f, 0.030f, -0.045f + s, 0.030f, 0.038f, 0.200f, G, steel);              // slide
                    B(m, 0f, 0.0495f, -0.045f + s, 0.016f, 0.002f, 0.19f, G, black);              // flat top strip
                    B(m, 0f, 0.031f, 0.0555f + s, 0.026f, 0.03f, 0.003f, G, black);               // rear plate
                    for (int i = 0; i < 5; i++) B(m, 0f, 0.031f, 0.008f + i * 0.0095f + s, 0.0312f, 0.034f, 0.0035f, G, black);   // rear serrations
                    for (int i = 0; i < 3; i++) B(m, 0f, 0.031f, -0.13f + i * 0.0095f + s, 0.0312f, 0.034f, 0.0035f, G, black);   // front serrations
                    B(m, 0.0152f, 0.036f, -0.03f + s, 0.0022f, 0.016f, 0.045f, G, black);         // ejection port
                    B(m, 0f, 0.0285f, -0.1465f, 0.012f, 0.012f, 0.006f, G, black);                // barrel tip stays put
                    B(m, 0f, 0.0525f, -0.135f + s, 0.007f, 0.008f, 0.012f, G, bright);            // front sight
                    B(m, -0.0085f, 0.0525f, 0.045f + s, 0.007f, 0.008f, 0.01f, G, steel);         // rear sight posts
                    B(m, 0.0085f, 0.0525f, 0.045f + s, 0.007f, 0.008f, 0.01f, G, steel);
                    B(m, 0f, -0.0305f, -0.04f, 0.012f, 0.005f, 0.1f, P, poly);                    // trigger guard (runs back into the grip)
                    B(m, 0f, -0.021f, -0.088f, 0.012f, 0.022f, 0.006f, P, poly);
                    B(m, 0f, -0.020f, -0.047f, 0.006f, 0.018f, 0.006f, G, bright);                // trigger
                    B(m, -0.0165f, 0.006f, -0.02f, 0.003f, 0.006f, 0.022f, G, steel);             // slide stop
                    B(gm, 0f, -0.058f, 0f, 0.031f, 0.116f, 0.048f, P, poly);                      // grip
                    B(gm, 0f, -0.045f, -0.0255f, 0.027f, 0.06f, 0.006f, P, new Color(72, 74, 78)); // finger grooves
                    B(gm, -0.0165f, -0.014f, -0.012f, 0.003f, 0.01f, 0.01f, G, steel);            // magazine release
                    B(gm, 0f, -0.119f, 0.003f, 0.033f, 0.007f, 0.054f, G, steel);                 // magazine base plate
                    break;
                }
                case 1: // magnum revolver
                {
                    Matrix gm = Matrix.CreateRotationX(-0.3f) * Matrix.CreateTranslation(0f, -0.03f, 0.07f) * m;
                    B(m, 0f, 0f, 0f, 0.036f, 0.07f, 0.15f, G, metal);                           // frame
                    B(m, 0f, 0.039f, -0.03f, 0.03f, 0.008f, 0.19f, G, dark);                    // top strap
                    B(m, 0f, 0.018f, -0.19f, 0.03f, 0.03f, 0.24f, G, dark);                     // barrel
                    B(m, 0f, -0.012f, -0.19f, 0.026f, 0.022f, 0.2f, G, metal);                  // underlug
                    B(m, 0f, 0.018f, -0.312f, 0.034f, 0.034f, 0.008f, G, metal);                // crown
                    B(m, 0f, 0.004f, -0.05f, 0.046f, 0.052f, 0.075f, G, metal);                 // cylinder
                    for (int i = 0; i < 3; i++)
                    {
                        float zz = -0.075f + i * 0.025f;
                        B(m, 0.0235f, 0.004f, zz, 0.003f, 0.034f, 0.012f, G, dark);             // flutes
                        B(m, -0.0235f, 0.004f, zz, 0.003f, 0.034f, 0.012f, G, dark);
                    }
                    B(m, 0f, 0.046f, -0.29f, 0.008f, 0.014f, 0.01f, G, bright);                 // front sight
                    B(m, 0f, 0.047f, 0.03f, 0.016f, 0.008f, 0.012f, G, dark);                   // rear sight
                    B(m, 0f, 0.044f, 0.078f, 0.01f, 0.022f, 0.016f, G, dark);                   // hammer
                    B(m, 0f, -0.04f, -0.012f, 0.006f, 0.022f, 0.006f, G, bright);               // trigger
                    B(m, 0f, -0.05f, -0.01f, 0.01f, 0.006f, 0.1f, G, metal);                    // trigger guard
                    B(m, 0f, -0.043f, -0.062f, 0.01f, 0.02f, 0.006f, G, metal);
                    B(gm, 0f, -0.055f, 0f, 0.036f, 0.11f, 0.05f, G, wood);                      // wooden grip
                    B(gm, 0.0185f, -0.05f, 0f, 0.002f, 0.07f, 0.032f, G, brass);                // brass inlays
                    B(gm, -0.0185f, -0.05f, 0f, 0.002f, 0.07f, 0.032f, G, brass);
                    B(gm, 0f, -0.113f, 0.004f, 0.038f, 0.008f, 0.054f, G, metal);               // butt cap
                    break;
                }
                case 2: // smg with suppressor, red dot, foregrip and folded stock
                {
                    Matrix gm = Matrix.CreateRotationX(-0.28f) * Matrix.CreateTranslation(0f, -0.03f, 0.11f) * m;
                    Matrix mm = Matrix.CreateRotationX(-0.1f) * Matrix.CreateTranslation(0f, -0.036f, 0.02f) * m;
                    B(m, 0f, 0f, 0f, 0.058f, 0.075f, 0.28f, G, metal);                          // receiver
                    B(m, 0f, 0.041f, -0.01f, 0.05f, 0.008f, 0.22f, G, dark);                    // top cover
                    B(m, 0f, -0.004f, -0.205f, 0.052f, 0.058f, 0.13f, P, poly);                 // handguard
                    for (int i = 0; i < 3; i++)
                    {
                        float zz = -0.17f - i * 0.03f;
                        B(m, 0.0265f, -0.004f, zz, 0.003f, 0.03f, 0.015f, G, black);            // vents
                        B(m, -0.0265f, -0.004f, zz, 0.003f, 0.03f, 0.015f, G, black);
                    }
                    B(m, 0f, 0.004f, -0.3f, 0.022f, 0.022f, 0.06f, G, dark);                    // barrel
                    B(m, 0f, 0.004f, -0.35f, 0.032f, 0.032f, 0.045f, G, black);                 // suppressor
                    B(mm, 0f, -0.08f, 0f, 0.026f, 0.16f, 0.04f, G, dark);                       // magazine
                    B(gm, 0f, -0.045f, 0f, 0.034f, 0.09f, 0.045f, P, poly);                     // pistol grip
                    B(m, 0f, -0.06f, -0.17f, 0.03f, 0.055f, 0.03f, P, poly);                    // foregrip
                    B(m, 0f, 0.008f, 0.25f, 0.02f, 0.03f, 0.2f, G, metal);                      // wire stock
                    B(m, 0f, -0.02f, 0.25f, 0.016f, 0.012f, 0.18f, G, metal);
                    B(m, 0f, -0.005f, 0.355f, 0.03f, 0.07f, 0.01f, P, poly);
                    B(m, 0f, 0.05f, -0.03f, 0.03f, 0.01f, 0.07f, G, dark);                      // red dot sight
                    B(m, 0f, 0.068f, -0.03f, 0.03f, 0.026f, 0.07f, G, black);
                    DrawGlow(m, new Vector3(0f, 0.068f, -0.0655f), new Vector3(0.022f, 0.02f, 0.004f), new Vector3(0.7f, 0.1f, 0.05f));
                    B(m, 0.036f, 0.025f, -0.02f, 0.014f, 0.01f, 0.02f, G, bright);              // charging handle
                    break;
                }
                case 3: // assault rifle: wood furniture, vented handguard, iron sights, curved mag
                {
                    Matrix gm = Matrix.CreateRotationX(-0.35f) * Matrix.CreateTranslation(0f, -0.055f, 0.12f) * m;
                    Matrix mm = Matrix.CreateRotationX(-0.18f) * Matrix.CreateTranslation(0f, -0.055f, 0f) * m;
                    B(m, 0f, 0.012f, 0f, 0.062f, 0.058f, 0.34f, G, metal);                      // upper receiver
                    B(m, 0f, -0.035f, 0.02f, 0.056f, 0.05f, 0.24f, G, dark);                    // lower receiver
                    B(m, 0f, 0.046f, -0.03f, 0.024f, 0.008f, 0.26f, G, metal);                  // top rail
                    B(m, 0f, 0f, -0.30f, 0.062f, 0.062f, 0.26f, G, wood);                       // handguard
                    for (int i = 0; i < 5; i++) B(m, 0f, 0.0325f, -0.21f - i * 0.04f, 0.04f, 0.004f, 0.012f, G, black);   // heat vents
                    B(m, 0f, 0.012f, -0.5f, 0.022f, 0.022f, 0.14f, G, dark);                    // barrel
                    B(m, 0f, 0.012f, -0.59f, 0.034f, 0.034f, 0.04f, G, black);                  // muzzle brake
                    B(m, 0f, 0.045f, -0.46f, 0.03f, 0.05f, 0.02f, G, dark);                     // gas block
                    B(m, 0f, 0.078f, -0.46f, 0.006f, 0.03f, 0.006f, G, metal);                  // front sight post
                    B(m, 0f, 0.055f, 0.08f, 0.03f, 0.025f, 0.02f, G, dark);                     // rear sight
                    B(mm, 0f, -0.085f, 0f, 0.03f, 0.17f, 0.06f, G, dark);                       // magazine
                    B(gm, 0f, -0.05f, 0f, 0.036f, 0.1f, 0.05f, P, poly);                        // pistol grip
                    B(m, 0f, -0.005f, 0.28f, 0.05f, 0.075f, 0.23f, G, wood);                    // stock
                    B(m, 0f, -0.01f, 0.395f, 0.054f, 0.11f, 0.02f, G, dark);                    // butt pad
                    B(m, 0f, -0.066f, 0.065f, 0.012f, 0.005f, 0.065f, G, metal);                // trigger guard
                    B(m, 0f, -0.056f, 0.055f, 0.006f, 0.016f, 0.006f, G, bright);               // trigger
                    B(m, 0.036f, 0.03f, 0.05f, 0.014f, 0.01f, 0.03f, G, bright);                // charging handle
                    break;
                }
                case 4: // pump shotgun
                {
                    Matrix sm = Matrix.CreateRotationX(0.1f) * Matrix.CreateTranslation(0f, -0.01f, 0.15f) * m;
                    B(m, 0f, 0.005f, 0f, 0.07f, 0.095f, 0.3f, G, metal);                        // receiver
                    B(m, 0.0365f, 0.02f, 0f, 0.003f, 0.03f, 0.09f, G, black);                   // ejection port
                    B(m, 0f, 0.028f, -0.48f, 0.04f, 0.04f, 0.68f, G, dark);                     // barrel
                    B(m, 0f, 0.052f, -0.5f, 0.012f, 0.006f, 0.64f, G, metal);                   // vent rib
                    B(m, 0f, -0.026f, -0.43f, 0.036f, 0.036f, 0.56f, G, metal);                 // magazine tube
                    B(m, 0f, -0.026f, -0.7175f, 0.04f, 0.04f, 0.015f, G, dark);                 // end cap
                    B(m, 0f, -0.03f, -0.32f - pump, 0.07f, 0.06f, 0.2f, G, wood);               // pump forend
                    for (int i = 0; i < 5; i++) B(m, 0f, -0.03f, -0.4f - pump + i * 0.035f, 0.072f, 0.062f, 0.004f, G, dark);   // grip grooves
                    B(m, 0f, 0.058f, -0.81f, 0.008f, 0.012f, 0.008f, G, bright);                // bead sight
                    B(sm, 0f, 0f, 0.14f, 0.065f, 0.1f, 0.28f, G, wood);                         // stock
                    B(sm, 0f, -0.012f, 0.285f, 0.07f, 0.12f, 0.02f, G, dark);                   // butt pad
                    B(m, 0f, -0.06f, 0.04f, 0.014f, 0.006f, 0.09f, G, metal);                   // trigger guard
                    B(m, 0f, -0.047f, 0.035f, 0.006f, 0.018f, 0.006f, G, bright);               // trigger
                    for (int i = 0; i < 3; i++) B(m, -0.038f, -0.008f, -0.06f + i * 0.04f, 0.006f, 0.016f, 0.03f, G, brass);    // spare shells
                    break;
                }
                case 5: // light machine gun: heat shield, ammo box with belt, bipod
                {
                    Matrix gm = Matrix.CreateRotationX(-0.3f) * Matrix.CreateTranslation(0f, -0.055f, 0.16f) * m;
                    B(m, 0f, 0f, 0f, 0.085f, 0.11f, 0.52f, G, metal);                           // receiver
                    B(m, 0f, 0.063f, -0.05f, 0.07f, 0.016f, 0.4f, G, dark);                     // top cover
                    B(m, 0f, 0.005f, -0.4f, 0.075f, 0.08f, 0.28f, G, dark);                     // heat shield
                    for (int i = 0; i < 6; i++)
                    {
                        float zz = -0.3f - i * 0.04f;
                        B(m, 0.0385f, 0.005f, zz, 0.003f, 0.03f, 0.014f, G, bright);            // vents
                        B(m, -0.0385f, 0.005f, zz, 0.003f, 0.03f, 0.014f, G, bright);
                    }
                    B(m, 0f, 0.012f, -0.64f, 0.04f, 0.04f, 0.2f, G, dark);                      // barrel
                    B(m, 0f, 0.012f, -0.78f, 0.05f, 0.05f, 0.07f, G, black);                    // flash hider
                    B(m, 0f, 0.105f, -0.15f, 0.02f, 0.03f, 0.18f, G, metal);                    // carry handle
                    B(m, 0f, 0.085f, -0.06f, 0.016f, 0.03f, 0.016f, G, metal);
                    B(m, 0f, 0.085f, -0.24f, 0.016f, 0.03f, 0.016f, G, metal);
                    B(m, 0f, -0.115f, 0.03f, 0.13f, 0.12f, 0.15f, G, dark);                     // ammo box
                    for (int i = 0; i < 6; i++) B(m, 0.055f - i * 0.004f, -0.045f + i * 0.0125f, 0.03f, 0.012f, 0.012f, 0.03f, G, brass);   // belt
                    B(m, 0f, -0.01f, 0.4f, 0.06f, 0.1f, 0.28f, P, poly);                        // stock
                    B(m, 0f, -0.01f, 0.55f, 0.062f, 0.12f, 0.02f, G, dark);
                    B(gm, 0f, -0.05f, 0f, 0.04f, 0.11f, 0.05f, P, poly);                        // pistol grip
                    B(m, -0.04f, -0.1f, -0.52f, 0.008f, 0.14f, 0.008f, G, metal);               // bipod legs
                    B(m, 0.04f, -0.1f, -0.52f, 0.008f, 0.14f, 0.008f, G, metal);
                    B(m, -0.04f, -0.17f, -0.52f, 0.02f, 0.008f, 0.02f, G, black);
                    B(m, 0.04f, -0.17f, -0.52f, 0.02f, 0.008f, 0.02f, G, black);
                    B(m, 0f, 0.045f, -0.58f, 0.01f, 0.04f, 0.01f, G, metal);                    // front sight
                    B(m, 0f, 0.075f, 0.12f, 0.03f, 0.02f, 0.02f, G, dark);                      // rear sight
                    break;
                }
                case 6: // bolt-action sniper rifle with a scope
                {
                    Matrix gm = Matrix.CreateRotationX(-0.3f) * Matrix.CreateTranslation(0f, -0.045f, 0.12f) * m;
                    B(m, 0f, 0f, 0f, 0.06f, 0.085f, 0.38f, G, metal);                           // receiver
                    B(m, 0f, 0.022f, 0.06f, 0.04f, 0.04f, 0.2f, G, dark);                       // bolt housing
                    B(m, 0.045f, 0.012f, 0.14f, 0.045f, 0.01f, 0.01f, G, metal);                // bolt handle
                    B(m, 0.07f, 0.012f, 0.14f, 0.016f, 0.016f, 0.016f, G, dark);
                    B(m, 0f, 0.01f, -0.57f, 0.026f, 0.026f, 0.76f, G, dark);                    // barrel
                    B(m, 0f, 0.01f, -0.99f, 0.04f, 0.04f, 0.07f, G, black);                     // muzzle brake
                    B(m, 0.0205f, 0.01f, -0.99f, 0.002f, 0.02f, 0.012f, G, bright);
                    B(m, -0.0205f, 0.01f, -0.99f, 0.002f, 0.02f, 0.012f, G, bright);
                    B(m, 0f, -0.015f, -0.3f, 0.05f, 0.055f, 0.2f, P, poly);                     // forend
                    B(m, 0f, 0.088f, -0.04f, 0.04f, 0.04f, 0.3f, G, dark);                      // scope tube
                    B(m, 0f, 0.088f, -0.2f, 0.056f, 0.056f, 0.07f, G, dark);                    // objective bell
                    B(m, 0f, 0.088f, 0.14f, 0.05f, 0.05f, 0.05f, G, dark);                      // eyepiece
                    B(m, 0f, 0.12f, -0.04f, 0.02f, 0.02f, 0.03f, G, metal);                     // turrets
                    B(m, 0.03f, 0.088f, -0.04f, 0.02f, 0.02f, 0.03f, G, metal);
                    B(m, 0f, 0.058f, -0.12f, 0.018f, 0.02f, 0.03f, G, metal);                   // scope mounts
                    B(m, 0f, 0.058f, 0.05f, 0.018f, 0.02f, 0.03f, G, metal);
                    DrawGlow(m, new Vector3(0f, 0.088f, -0.2365f), new Vector3(0.044f, 0.044f, 0.004f), new Vector3(0.12f, 0.35f, 0.75f));
                    DrawGlow(m, new Vector3(0f, 0.088f, 0.1675f), new Vector3(0.036f, 0.036f, 0.004f), new Vector3(0.08f, 0.2f, 0.45f));
                    B(m, 0f, -0.005f, 0.36f, 0.05f, 0.1f, 0.34f, P, poly);                      // stock
                    B(m, 0f, 0.058f, 0.36f, 0.045f, 0.02f, 0.14f, P, poly);                     // cheek rest
                    B(m, 0f, -0.01f, 0.535f, 0.054f, 0.12f, 0.02f, G, dark);                    // butt pad
                    B(m, 0f, -0.065f, 0f, 0.03f, 0.06f, 0.07f, G, dark);                        // magazine
                    B(gm, 0f, -0.045f, 0f, 0.034f, 0.09f, 0.045f, P, poly);                     // grip
                    B(m, -0.03f, -0.045f, -0.42f, 0.008f, 0.008f, 0.14f, G, metal);             // folded bipod
                    B(m, 0.03f, -0.045f, -0.42f, 0.008f, 0.008f, 0.14f, G, metal);
                    break;
                }
            }
        }

        /// <summary>Combat bayonet: clip-point blade with fuller, spine teeth, crossguard with muzzle ring, ribbed grip and pommel.</summary>
        void DrawKnifeModel(Matrix m)
        {
            Color steel = new Color(190, 195, 205), edge = new Color(225, 228, 235), dark = new Color(40, 40, 44), rubber = new Color(35, 38, 40);
            Texture2D G = texGun;
            B(m, 0f, 0f, -0.2f, 0.012f, 0.04f, 0.28f, G, steel);                  // blade
            B(m, 0f, -0.019f, -0.2f, 0.004f, 0.004f, 0.28f, G, edge);             // sharpened edge
            B(m, 0f, -0.006f, -0.36f, 0.012f, 0.028f, 0.06f, G, steel);           // clip point
            B(m, 0f, -0.012f, -0.405f, 0.012f, 0.014f, 0.03f, G, steel);
            B(m, 0f, 0.004f, -0.19f, 0.0135f, 0.006f, 0.2f, G, dark);             // fuller
            B(m, 0f, 0.024f, -0.2f, 0.014f, 0.008f, 0.26f, G, dark);              // spine
            for (int i = 0; i < 5; i++) B(m, 0f, 0.0295f, -0.12f - i * 0.018f, 0.014f, 0.004f, 0.008f, G, steel);      // saw teeth
            B(m, 0f, 0f, -0.045f, 0.012f, 0.1f, 0.02f, G, steel);                 // crossguard
            B(m, 0f, -0.035f, -0.03f, 0.03f, 0.02f, 0.025f, G, dark);             // muzzle ring
            B(m, 0f, 0f, 0.05f, 0.032f, 0.045f, 0.13f, G, rubber);                // grip
            for (int i = 0; i < 4; i++) B(m, 0f, 0f, 0.01f + i * 0.03f, 0.034f, 0.047f, 0.006f, G, dark);                // grip ribs
            B(m, 0f, 0f, 0.13f, 0.03f, 0.04f, 0.03f, G, steel);                   // pommel
        }
    }
}

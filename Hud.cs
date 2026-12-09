using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ZombieSurvival
{
    public partial class ZombieGame
    {
        string msg = "";
        float msgT;
        int menuSel;
        bool showControls, showSettings;

        void Say(string s)
        {
            msg = s;
            msgT = 1.8f;
            if (s.StartsWith("NOT ENOUGH") || s.StartsWith("REQUIRES")) Snd(sError, 0.6f);
        }

        int U(float n) { return Math.Max(1, (int)MathF.Round(n * uiScale)); }
        void Rect(int x, int y, int w, int h, Color c) { sb.Draw(white, new Rectangle(x, y, w, h), c); }
        void T(string s, int x, int y, int scale, Color c) { PixelFont.Draw(sb, white, s, x, y, scale, c); }
        void TC(string s, int cx, int y, int scale, Color c) { PixelFont.Draw(sb, white, s, cx - PixelFont.Width(s, scale) / 2, y, scale, c); }
        void TR(string s, int rx, int y, int scale, Color c) { PixelFont.Draw(sb, white, s, rx - PixelFont.Width(s, scale), y, scale, c); }

        // ============================================================ IN-GAME HUD

        void DrawHud()
        {
            int W = GraphicsDevice.Viewport.Width, H = GraphicsDevice.Viewport.Height;
            uiScale = H / 720f;
            int cx = W / 2, cy = H / 2, m = U(24);
            Color grey = new Color(190, 190, 190), dim = new Color(110, 110, 110);
            Color red = new Color(215, 45, 40), gold = new Color(255, 215, 90);
            WeaponState held = (cur >= 0 && cur < 2) ? inv[cur] : null;
            float ads = AdsE;

            GraphicsDevice.DepthStencilState = DepthStencilState.None;
            sb.Begin(samplerState: SamplerState.PointClamp);

            // sniper scope
            if (held != null && held.Id == 6 && ads > 0.85f) DrawScopeMask(W, H);

            // screen overlays
            if (redFlash > 0f) Rect(0, 0, W, H, Color.Red * (redFlash * 0.5f));
            if (health < 40f && state == GameState.Playing) Rect(0, 0, W, H, Color.DarkRed * ((40f - health) / 40f * 0.35f));

            // crosshair: the gap shows your real current inaccuracy (move = wide, stand still = tight, aiming = tighter)
            Color ch = hitMarker > 0f ? new Color(255, 60, 60) : Color.White;
            int th = Math.Max(2, U(2));
            if (held != null && ads < 0.2f)
            {
                float pxPerRad = (H * 0.5f) / MathF.Tan(MathHelper.ToRadians(CurrentFov()) * 0.5f);
                int gap = Math.Max(U(3), (int)(CurrentSpread(Defs[held.Id]) * pxPerRad));
                int len = U(9);
                Rect(cx - gap - len, cy - th / 2, len, th, ch);
                Rect(cx + gap, cy - th / 2, len, th, ch);
                Rect(cx - th / 2, cy - gap - len, th, len, ch);
                Rect(cx - th / 2, cy + gap, th, len, ch);
            }
            else if (held == null)
                Rect(cx - th, cy - th, th * 2, th * 2, ch);

            // top-centre: objective
            string objective = !powerOn ? "FIND THE GENERATOR ON THE UPPER FLOOR AND POWER IT UP" : "POWER IS ON - REACH THE ROOF HELICOPTER";
            TC(objective, cx, m, U(2), new Color(230, 210, 150));

            // top-left: wave / points / zombies
            int y = m;
            T("WAVE", m, y, U(3), grey); y += U(26);
            T(wave.ToString(), m, y, U(9), red); y += U(9 * 7 + 16);
            T("POINTS", m, y, U(3), grey); y += U(26);
            T(points.ToString(), m, y, U(5), gold); y += U(5 * 7 + 16);
            T("ZOMBIES", m, y, U(3), grey); y += U(26);
            T((zombies.Count + toSpawn).ToString(), m, y, U(5), Color.White);

            // top-right: power + where you are
            TR(powerOn ? "POWER ON" : "POWER OFF", W - m, m, U(3), powerOn ? new Color(110, 230, 120) : red);
            string[] levelNames = { "GROUND FLOOR", "UPPER FLOOR", "ROOF" };
            TR(levelNames[LevelOf(pPos.Y)], W - m, m + U(30), U(2), grey);

            // bottom-left: health
            int bw = U(300), bh = U(20), bx = m, by = H - m - bh;
            Color hc = Color.Lerp(Color.Red, Color.LimeGreen, health / 100f);
            T("HEALTH", bx, by - U(28), U(3), grey);
            T(((int)MathF.Ceiling(health)).ToString(), bx + U(125), by - U(28), U(3), hc);
            Rect(bx - U(3), by - U(3), bw + U(6), bh + U(6), Color.Black * 0.6f);
            Rect(bx, by, (int)(bw * health / 100f), bh, hc);

            // bottom-right: weapon, slots, ammo
            int rx = W - m, ay = H - m - U(42);
            if (held != null)
            {
                WeaponDef d = Defs[held.Id];
                TR(held.Mag + " / " + held.Reserve, rx, ay, U(6), held.Mag == 0 ? red : Color.White);
                TR(d.Name, rx, ay - U(32), U(3), Color.White);
            }
            else TR("M9 BAYONET", rx, ay, U(4), Color.White);

            int sx = rx, sy = ay - U(60);
            for (int slot = 2; slot >= 0; slot--)
            {
                string label;
                if (slot == 2) label = "[3] KNIFE";
                else if (inv[slot] != null) label = "[" + (slot + 1) + "] " + Defs[inv[slot].Id].Name;
                else continue;
                TR(label, sx, sy, U(2), slot == cur ? Color.White : dim);
                sx -= PixelFont.Width(label, U(2)) + U(18);
            }

            if (reloading && held != null)
            {
                float p = 1f - reloadT / Defs[held.Id].ReloadTime;
                int rbw = U(220);
                TC("RELOADING", cx, H - U(190), U(3), Color.White);
                Rect(cx - rbw / 2 - U(2), H - U(158), rbw + U(4), U(10), Color.Black * 0.6f);
                Rect(cx - rbw / 2, H - U(156), (int)(rbw * p), U(6), Color.White);
            }
            else if (held != null && held.Mag == 0 && held.Reserve == 0)
            {
                TC("NO AMMO", cx, H - U(190), U(3), red);
            }

            // interaction prompt + hold bar + messages
            if (state == GameState.Playing)
            {
                Interact it = curInteract;
                if (it.Type != 0 && it.Prompt != null)
                {
                    TC(it.Prompt, cx, cy + U(90), U(3), it.Col);
                    if (it.Hold && holdProgress > 0f)
                    {
                        int pbw = U(260);
                        float f = Math.Min(1f, holdProgress / it.HoldTime);
                        Rect(cx - pbw / 2 - U(2), cy + U(128), pbw + U(4), U(12), Color.Black * 0.6f);
                        Rect(cx - pbw / 2, cy + U(130), (int)(pbw * f), U(8), Color.White);
                    }
                }
                if (msgT > 0f)
                    TC(msg, cx, cy + U(165), U(3), new Color(255, 230, 120) * Math.Min(1f, msgT));
            }

            // wave banner / countdown
            if (state == GameState.Playing || state == GameState.Paused)
            {
                if (waveBanner > 0f)
                {
                    float a = MathHelper.Clamp(waveBanner / 0.8f, 0f, 1f);
                    TC("WAVE " + wave, cx, U(100), U(10), red * a);
                }
                else if (toSpawn == 0 && zombies.Count == 0)
                {
                    TC(wave == 0 ? "GET READY" : "WAVE CLEARED", cx, U(100), U(6), Color.White);
                    TC("NEXT WAVE IN " + (int)MathF.Ceiling(Math.Max(interT, 0f)), cx, U(160), U(3), grey);
                }
            }

            // game over
            if (state == GameState.GameOver)
            {
                Rect(0, 0, W, H, Color.Black * 0.6f);
                TC("GAME OVER", cx, cy - U(130), U(12), red);
                TC("YOU REACHED WAVE " + wave, cx, cy - U(20), U(5), Color.White);
                TC("POINTS " + points, cx, cy + U(30), U(5), gold);
                TC("ENTER - PLAY AGAIN    ESC - MENU", cx, cy + U(110), U(3), grey);
            }

            // escaped
            if (state == GameState.Won)
            {
                Rect(0, 0, W, H, Color.Black * Math.Min(0.55f, heliLift * 0.06f));
                if (heliLift > 1.5f)
                {
                    TC("YOU ESCAPED!", cx, cy - U(130), U(12), new Color(120, 230, 130));
                    TC("WAVES SURVIVED " + Math.Max(0, wave - 1) + "    POINTS " + points, cx, cy - U(20), U(4), Color.White);
                    TC("ENTER - PLAY AGAIN    ESC - MENU", cx, cy + U(70), U(3), grey);
                }
            }

            sb.End();
        }

        void DrawScopeMask(int W, int H)
        {
            int cx = W / 2, cy = H / 2, rad = (int)(H * 0.42f);
            for (int y = 0; y < H; y += 2)
            {
                int dy = y - cy;
                if (Math.Abs(dy) >= rad) { Rect(0, y, W, 2, Color.Black); continue; }
                int half = (int)MathF.Sqrt(rad * rad - dy * dy);
                Rect(0, y, cx - half, 2, Color.Black);
                Rect(cx + half, y, W - (cx + half), 2, Color.Black);
            }
            Rect(cx - rad, cy - 1, rad * 2, 2, Color.Black * 0.85f);
            Rect(cx - 1, cy - rad, 2, rad * 2, Color.Black * 0.85f);
        }

        void DrawFps()
        {
            int W = GraphicsDevice.Viewport.Width, H = GraphicsDevice.Viewport.Height;
            uiScale = H / 720f;
            GraphicsDevice.DepthStencilState = DepthStencilState.None;
            sb.Begin(samplerState: SamplerState.PointClamp);
            TR("FPS " + (int)MathF.Round(fpsShown), W - U(24), U(24) + U(56), U(2), new Color(150, 220, 150));
            sb.End();
        }

        // ============================================================ MENU

        string FpsLabel()
        {
            int v = FpsOptions[fpsIndex];
            return v == 0 ? "UNLIMITED" : v.ToString();
        }

        string[] MenuItems()
        {
            if (state == GameState.Paused) return new[] { "RESUME", "SETTINGS", "CONTROLS", "MAIN MENU", "QUIT" };
            return new[] { "START GAME", "SETTINGS", "CONTROLS", "QUIT" };
        }

        string[] SettingsItems()
        {
            return new[]
            {
                "FPS LIMIT: " + FpsLabel(),
                "VSYNC: " + (vsync ? "ON" : "OFF"),
                "SHOW FPS: " + (showFps ? "ON" : "OFF"),
                "FULLSCREEN: " + (borderless ? "ON" : "OFF"),
                "VOLUME: " + (volumeStep * 10) + "%",
                "BACK"
            };
        }

        Rectangle[] MenuRects(int count)
        {
            int W = GraphicsDevice.Viewport.Width, H = GraphicsDevice.Viewport.Height;
            int bw = U(420), bh = U(56), gap = U(16);
            int total = count * bh + (count - 1) * gap;
            int y0 = Math.Max(U(190), H / 2 - total / 2 + U(30));
            var r = new Rectangle[count];
            for (int i = 0; i < count; i++)
                r[i] = new Rectangle(W / 2 - bw / 2, y0 + i * (bh + gap), bw, bh);
            return r;
        }

        void DrawMenu()
        {
            int W = GraphicsDevice.Viewport.Width, H = GraphicsDevice.Viewport.Height;
            uiScale = H / 720f;
            int cx = W / 2;
            Color grey = new Color(190, 190, 190), red = new Color(215, 45, 40);

            GraphicsDevice.DepthStencilState = DepthStencilState.None;
            sb.Begin(samplerState: SamplerState.PointClamp);
            Rect(0, 0, W, H, Color.Black * (state == GameState.Paused ? 0.65f : 0.5f));

            if (showSettings) TC("SETTINGS", cx, U(90), U(12), red);
            else if (state == GameState.Paused) TC("PAUSED", cx, U(90), U(12), red);
            else
            {
                TC("ZOMBIE SURVIVAL", cx, U(80), U(10), red);
                TC("HOLD OUT. POWER UP. GET TO THE ROOF.", cx, U(170), U(3), grey);
            }

            if (showControls) DrawControls(cx, U(230));
            else
            {
                string[] items = showSettings ? SettingsItems() : MenuItems();
                Rectangle[] rects = MenuRects(items.Length);
                for (int i = 0; i < items.Length; i++)
                {
                    bool sel = i == menuSel;
                    Rectangle r = rects[i];
                    Rect(r.X - U(3), r.Y - U(3), r.Width + U(6), r.Height + U(6), sel ? new Color(230, 80, 60) : new Color(70, 70, 70));
                    Rect(r.X, r.Y, r.Width, r.Height, sel ? new Color(110, 22, 18) : new Color(18, 18, 20));
                    TC(items[i], r.X + r.Width / 2, r.Y + (r.Height - U(4 * 7)) / 2, U(4), sel ? Color.White : grey);
                }
                if (showSettings)
                    TC("CLICK OR LEFT / RIGHT TO CHANGE", cx, rects[items.Length - 1].Bottom + U(30), U(2), new Color(150, 150, 150));
            }

            TC("F11 - TOGGLE FULLSCREEN", cx, H - U(40), U(2), new Color(130, 130, 130));
            sb.End();
        }

        void DrawControls(int cx, int y)
        {
            Color white2 = Color.White, grey = new Color(190, 190, 190), gold = new Color(255, 215, 90);
            int s = U(2), line = U(30);
            string[] rows =
            {
                "WASD - MOVE     SHIFT - SPRINT     SPACE - JUMP",
                "MOUSE - LOOK     LEFT CLICK - FIRE / STAB     RIGHT CLICK - AIM",
                "R - RELOAD     1 2 3 OR SCROLL - SWITCH WEAPON     Y - INSPECT KNIFE",
                "F - INTERACT: DOORS, WEAPON BOX, WALL GUNS,",
                "BARRICADES (HOLD), GENERATOR (HOLD), HELICOPTER (HOLD)",
                "",
                "STAND STILL, COUNTER-STRAFE OR AIM BEFORE YOU SHOOT",
                "HEADSHOTS KILL ANY ZOMBIE INSTANTLY",
                "STAIRS UP ARE IN THE WEST OFFICES - THE GENERATOR IS UPSTAIRS",
                "POWER OPENS THE ROOF STAIRS - THE HELICOPTER WAITS ON THE ROOF",
                "",
                "PRESS ESC OR CLICK TO GO BACK"
            };
            for (int i = 0; i < rows.Length; i++)
            {
                Color c = (i >= 6 && i <= 9) ? gold : (i == 11 ? grey : white2);
                TC(rows[i], cx, y + i * line, s, c);
            }
        }
    }
}

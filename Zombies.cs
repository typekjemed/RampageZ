using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ZombieSurvival
{
    public partial class ZombieGame
    {
        readonly List<Zombie> zombies = new List<Zombie>();
        readonly List<Ragdoll> ragdolls = new List<Ragdoll>();
        float ragAcc;

        static readonly Color[] ShirtColors =
        {
            new Color(120, 60, 50), new Color(60, 80, 110), new Color(90, 90, 60), new Color(110, 110, 110), new Color(80, 50, 90)
        };
        static readonly Color[] PantsColors =
        {
            new Color(50, 55, 70), new Color(70, 60, 45), new Color(45, 45, 45)
        };

        float Rand(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }

        // ============================================================ WAVES

        void UpdateWaves(float dt)
        {
            if (toSpawn > 0)
            {
                spawnT -= dt;
                if (spawnT <= 0f && zombies.Count < 30)
                {
                    if (SpawnZombie()) toSpawn--;
                    spawnT = Math.Max(0.45f, 1.8f - wave * 0.08f);
                }
            }
            else if (zombies.Count == 0)
            {
                if (wave > 0 && !clearedSnd) { clearedSnd = true; Snd(sWaveEnd, 0.8f); }
                interT -= dt;
                if (interT <= 0f) StartWave();
            }
        }

        void StartWave()
        {
            wave++;
            toSpawn = Math.Min(8 + wave * 5, 120);       // more zombies per wave
            spawnT = 0.5f;
            interT = 6f;
            waveBanner = 3f;
            clearedSnd = false;
            Snd(sWaveStart, 0.7f);
            foreach (WeaponState ws in inv)
            {
                if (ws == null) continue;
                WeaponDef d = Defs[ws.Id];
                ws.Reserve = Math.Min(ws.Reserve + d.MagSize, d.MaxReserve);
            }
        }

        /// <summary>Zombies appear in the yard outside a barricade in any area connected to the player by open doors.</summary>
        bool SpawnZombie()
        {
            bool[] reach = ReachableAreas(AreaOf(pPos));
            var candidates = new List<int>();
            for (int i = 0; i < barricades.Count; i++)
                if (reach[barricades[i].Area]) candidates.Add(i);
            if (candidates.Count == 0) return false;

            int bi = candidates[rng.Next(candidates.Count)];
            Barricade b = barricades[bi];
            float lat = Rand(-0.9f, 0.9f);

            zombies.Add(new Zombie
            {
                Pos = b.Pos + b.Out * 3.5f + b.Tan * lat,
                State = 0,
                Target = bi,
                Lateral = lat,
                TearT = 1.5f,
                Layer = 0,
                Health = 100f + (wave - 1) * 30f,
                Speed = Math.Min(1.8f + wave * 0.25f + (float)rng.NextDouble() * 0.6f, 6.5f),
                Anim = (float)rng.NextDouble() * 6f,
                AttackCd = 0.5f,
                GroanT = Rand(1f, 6f),
                Shirt = ShirtColors[rng.Next(ShirtColors.Length)],
                Pants = PantsColors[rng.Next(PantsColors.Length)]
            });
            return true;
        }

        // ============================================================ ZOMBIE AI

        static bool IsOutside(Vector3 p)
        {
            return MathF.Abs(p.X) > 32.4f || MathF.Abs(p.Z) > 32.4f;
        }

        int NearestBarricade(Vector3 p)
        {
            int best = -1;
            float bd = float.MaxValue;
            for (int i = 0; i < barricades.Count; i++)
            {
                float d = Vector3.DistanceSquared(p, barricades[i].Pos);
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        static BoundingBox BodyBox(Zombie z)
        {
            return new BoundingBox(new Vector3(z.Pos.X - 0.4f, z.Pos.Y, z.Pos.Z - 0.4f), new Vector3(z.Pos.X + 0.4f, z.Pos.Y + 1.55f, z.Pos.Z + 0.4f));
        }

        static BoundingBox HeadBox(Zombie z)
        {
            return new BoundingBox(new Vector3(z.Pos.X - 0.25f, z.Pos.Y + 1.55f, z.Pos.Z - 0.25f), new Vector3(z.Pos.X + 0.25f, z.Pos.Y + 1.98f, z.Pos.Z + 0.25f));
        }

        void TearPlank(Barricade b)
        {
            var present = new List<int>();
            for (int i = 0; i < b.Plank.Length; i++)
                if (b.Plank[i]) present.Add(i);
            if (present.Count == 0) return;

            b.Plank[present[rng.Next(present.Count)]] = false;
            b.Count--;
            SndAt(sPlank, b.Pos + new Vector3(0f, 1.3f, 0f), 0.9f, Rand(-0.15f, 0.15f));
            if (b.Count == 0) { RebuildNav(); flowT = 0f; }
        }

        /// <summary>Where the flow field of a level should lead: the player if he is on that level, otherwise the stairs towards him.</summary>
        Vector3 FlowTarget(int layer, int playerLevel)
        {
            if (layer == playerLevel) return pPos;
            if (layer < playerLevel) return stairs[layer].BottomEntry;
            return stairs[layer - 1].TopExit;
        }

        bool LayerNeeded(int layer, int playerLevel)
        {
            if (layer == playerLevel) return true;
            foreach (Zombie z in zombies)
                if (z.Layer == layer && z.State == 1) return true;
            return false;
        }

        void UpdateZombies(float dt)
        {
            int pl = LevelOf(pPos.Y);

            // keep the flow fields fresh: one level every 0.1 s, all of them right after the map changed
            flowT -= dt;
            if (flowDirty)
            {
                for (int l = 0; l < 3; l++)
                    if (LayerNeeded(l, pl)) ComputeFlow(l, FlowTarget(l, pl));
                flowDirty = false;
                flowT = 0.1f;
            }
            else if (flowT <= 0f)
            {
                flowLayer = (flowLayer + 1) % 3;
                if (LayerNeeded(flowLayer, pl)) ComputeFlow(flowLayer, FlowTarget(flowLayer, pl));
                flowT = 0.1f;
            }

            bool dead = false;
            foreach (Zombie z in zombies)
            {
                if (z.SlowT > 0f) z.SlowT -= dt;

                z.GroanT -= dt;
                if (z.GroanT <= 0f)
                {
                    z.GroanT = Rand(4f, 9f);
                    if (groanCd <= 0f && z.State == 1)
                    {
                        groanCd = 0.4f;
                        SndAt(sGroan[rng.Next(sGroan.Length)], z.Pos + new Vector3(0f, 1.6f, 0f), 0.8f, Rand(-0.15f, 0.15f));
                    }
                }

                // a barricade was repaired while this zombie was still outside: go tear it down again
                if (z.State == 1 && z.OnStair < 0 && z.Layer == 0 && IsOutside(z.Pos))
                {
                    int nb = NearestBarricade(z.Pos);
                    if (nb >= 0 && barricades[nb].Count > 0) { z.State = 0; z.Target = nb; }
                }

                Vector3 to = pPos - z.Pos;
                to.Y = 0f;
                float dist2 = to.Length();

                if (z.State == 0) UpdateBarricadeZombie(z, dt);
                else if (z.OnStair >= 0) UpdateStairs(z, dt);
                else UpdateChaser(z, to, dist2, dt, pl);

                if (z.OnStair < 0)
                {
                    // keep zombies from stacking
                    foreach (Zombie o in zombies)
                    {
                        if (o == z || o.Layer != z.Layer || o.OnStair >= 0) continue;
                        Vector3 sep = z.Pos - o.Pos;
                        sep.Y = 0f;
                        float l = sep.Length();
                        if (l < 0.8f && l > 0.001f) z.Pos += sep / l * (0.8f - l) * 0.5f;
                    }
                    PushOut(ref z.Pos, ZRadius, false);
                }

                // attack (not through walls, planks or floors)
                z.AttackCd -= dt;
                if (z.State == 1 && dist2 < 1.2f && MathF.Abs(z.Pos.Y - pPos.Y) < 1.6f && z.AttackCd <= 0f && ClearLine(z.Pos, pPos, 0.05f))
                {
                    z.AttackCd = 1.0f;
                    health -= 25f;
                    sinceHit = 0f;
                    redFlash = 0.6f;
                    Snd(sHurt, 1f, Rand(-0.1f, 0.1f));
                    SndAt(sZAttack, z.Pos + new Vector3(0f, 1.3f, 0f), 0.8f, Rand(-0.1f, 0.1f));
                    if (health <= 0f) { health = 0f; dead = true; }
                }
            }
            if (dead) SetState(GameState.GameOver);
        }

        void UpdateBarricadeZombie(Zombie z, float dt)
        {
            Barricade b = barricades[z.Target];
            if (b.Count == 0)
            {
                z.State = 1;
                z.SlowT = 2.5f;       // clambering through the window takes a moment
                return;
            }

            Vector3 spot = b.Pos + b.Out * 1.05f + b.Tan * z.Lateral;
            Vector3 to = spot - z.Pos;
            to.Y = 0f;
            float d = to.Length();
            if (d > 0.3f)
            {
                Vector3 dir = to / d;
                z.Dir = dir;
                z.Pos += dir * z.Speed * dt;
                z.Anim += dt * z.Speed * 2.2f;
                z.Facing = MathF.Atan2(-dir.X, -dir.Z);
            }
            else
            {
                z.Facing = MathF.Atan2(b.Out.X, b.Out.Z);   // face the planks
                z.Anim += dt * 4f;
                z.TearT -= dt;
                if (z.TearT <= 0f)
                {
                    TearPlank(b);
                    z.TearT = 3.2f + (float)rng.NextDouble() * 1.6f;     // slow work: each plank takes several seconds
                }
            }
        }

        void UpdateChaser(Zombie z, Vector3 to, float dist2, float dt, int pl)
        {
            float spd = z.Speed * (z.SlowT > 0f ? 0.5f : 1f);
            Vector3 desired = Vector3.Zero;

            if (z.Layer == pl)
            {
                // straight at the player if the way is clear, otherwise follow the flow field around obstacles
                if (dist2 > 0.001f)
                {
                    if (ClearLine(z.Pos, pPos, 0.5f)) desired = to / dist2;
                    else
                    {
                        desired = FlowDirection(z);
                        if (desired == Vector3.Zero) desired = to / dist2;
                    }
                }
            }
            else
            {
                // the player is on another floor: head for the stairs that lead there
                bool up = z.Layer < pl;
                Vector3 portal = up ? stairs[z.Layer].BottomEntry : stairs[z.Layer - 1].TopExit;
                Vector3 pto = portal - z.Pos;
                pto.Y = 0f;
                float pd = pto.Length();
                if (pd < 0.9f) { BeginStairs(z, up); return; }
                if (ClearLine(z.Pos, portal, 0.5f)) desired = pto / pd;
                else
                {
                    desired = FlowDirection(z);
                    if (desired == Vector3.Zero) desired = pto / pd;
                }
            }

            if (z.Dir == Vector3.Zero) z.Dir = desired;
            else
            {
                z.Dir = Vector3.Lerp(z.Dir, desired, 1f - MathF.Exp(-9f * dt));
                if (z.Dir.LengthSquared() > 1e-4f) z.Dir.Normalize();
            }

            if (z.Layer != pl || dist2 > 1.0f)
            {
                if (z.Dir != Vector3.Zero)
                {
                    z.Pos += z.Dir * spd * dt;
                    z.Anim += dt * spd * 2.2f;
                }
            }

            Vector3 face = (z.Layer == pl && dist2 < 1.5f) ? to : z.Dir;
            if (face.LengthSquared() > 1e-4f) z.Facing = MathF.Atan2(-face.X, -face.Z);
        }

        void BeginStairs(Zombie z, bool up)
        {
            int si = up ? z.Layer : z.Layer - 1;
            Stair s = stairs[si];
            z.OnStair = si;
            z.StairUp = up;
            z.StairT = 0f;
            z.StairFrom = z.Pos;
            z.StairTo = up ? s.TopExit : s.BottomEntry;
        }

        void UpdateStairs(Zombie z, float dt)
        {
            Stair s = stairs[z.OnStair];
            Vector3 a = z.StairFrom, b = z.StairTo;
            float dx = b.X - a.X, dz = b.Z - a.Z;
            float len = MathF.Max(0.1f, MathF.Sqrt(dx * dx + dz * dz));

            z.StairT += dt * z.Speed * 0.8f / len;
            float t = MathF.Min(1f, z.StairT);
            float x = a.X + dx * t, zz = a.Z + dz * t;
            z.Pos = new Vector3(x, s.Height(x, zz), zz);
            z.Anim += dt * z.Speed * 2.2f;
            z.Facing = MathF.Atan2(-dx, -dz);

            if (t >= 1f)
            {
                z.Layer += z.StairUp ? 1 : -1;
                z.Pos = new Vector3(x, LayerY[z.Layer], zz);
                z.OnStair = -1;
                z.Dir = Vector3.Zero;
            }
        }

        // ============================================================ KILLS + RAGDOLLS

        void KillZombie(Zombie z, Vector3 dir, float power, bool head, int bonusPoints)
        {
            zombies.Remove(z);
            points += bonusPoints;
            SndAt(sZDie, z.Pos + new Vector3(0f, 1.2f, 0f), 0.9f, Rand(-0.1f, 0.1f));
            SpawnRagdoll(z, dir, power, head);
        }

        void SpawnRagdoll(Zombie z, Vector3 dir, float power, bool head)
        {
            if (ragdolls.Count >= 14) ragdolls.RemoveAt(0);

            const float step = 1f / 60f;
            var r = new Ragdoll { Shirt = z.Shirt, Pants = z.Pants };
            Matrix m = Matrix.CreateRotationY(z.Facing) * Matrix.CreateTranslation(z.Pos);

            Vector3 flat = new Vector3(dir.X, 0f, dir.Z);
            if (flat != Vector3.Zero) flat.Normalize();
            Vector3 imp = flat * power + new Vector3(0f, 2.5f, 0f);

            for (int i = 0; i < 13; i++)
            {
                Vector3 p = Vector3.Transform(Ragdoll.Pose[i], m);
                r.P[i] = p;
                Vector3 v = imp + new Vector3(Rand(-1f, 1f), Rand(-0.5f, 1f), Rand(-1f, 1f));
                if (i == 0 && head) v += flat * power * 0.8f + new Vector3(0f, 3f, 0f);
                r.Prev[i] = p - v * step;
            }
            for (int l = 0; l < r.Rest.Length; l++)
                r.Rest[l] = Vector3.Distance(r.P[Ragdoll.Links[l * 2]], r.P[Ragdoll.Links[l * 2 + 1]]);

            ragdolls.Add(r);
        }

        void UpdateRagdolls(float dt)
        {
            const float step = 1f / 60f;
            ragAcc += dt;
            int guard = 0;
            while (ragAcc >= step && guard++ < 4)
            {
                ragAcc -= step;
                foreach (Ragdoll r in ragdolls) StepRagdoll(r, step);
            }
            if (ragAcc > step) ragAcc = 0f;

            for (int i = ragdolls.Count - 1; i >= 0; i--)
            {
                ragdolls[i].Age += dt;
                if (ragdolls[i].Age > 12f) ragdolls.RemoveAt(i);
            }
        }

        /// <summary>Verlet integration + distance constraints between the 13 body points.</summary>
        void StepRagdoll(Ragdoll r, float dt)
        {
            for (int i = 0; i < 13; i++)
            {
                Vector3 p = r.P[i];
                Vector3 v = (p - r.Prev[i]) * 0.985f;
                r.Prev[i] = p;
                p += v;
                p.Y -= 9.8f * dt * dt;
                r.P[i] = p;
            }

            for (int it = 0; it < 6; it++)
            {
                for (int l = 0; l < r.Rest.Length; l++)
                {
                    int a = Ragdoll.Links[l * 2], b = Ragdoll.Links[l * 2 + 1];
                    Vector3 d = r.P[b] - r.P[a];
                    float len = d.Length();
                    if (len < 1e-5f) continue;
                    float diff = (len - r.Rest[l]) / len * 0.5f;
                    r.P[a] += d * diff;
                    r.P[b] -= d * diff;
                }

                for (int i = 0; i < 13; i++)
                {
                    Vector3 p = r.P[i];
                    float floor = SurfaceHeight(p.X, p.Z, p.Y + 0.4f);
                    if (p.Y < floor + 0.06f)
                    {
                        p.Y = floor + 0.06f;
                        r.Prev[i].X += (p.X - r.Prev[i].X) * 0.25f;   // ground friction
                        r.Prev[i].Z += (p.Z - r.Prev[i].Z) * 0.25f;
                    }
                    r.P[i] = p;
                }
            }

            // walls once per step (cheaper than inside the constraint loop)
            for (int i = 0; i < 13; i++)
            {
                Vector3 p = r.P[i];
                float floor = SurfaceHeight(p.X, p.Z, p.Y + 0.4f);
                PushOutY(ref p, 0.1f, false, floor);
                r.P[i] = p;
            }
        }

        // ============================================================ DRAW ZOMBIES

        void DrawZombie(Zombie z)
        {
            Matrix parent = Matrix.CreateRotationY(z.Facing) * Matrix.CreateTranslation(z.Pos);
            float sw = MathF.Sin(z.Anim) * 0.5f;
            float bob = MathF.Sin(z.Anim * 2f) * 0.04f;

            DrawCube(parent, new Vector3(-0.18f, 0.4f, sw * 0.4f), new Vector3(0.25f, 0.8f, 0.28f), texCloth, z.Pants);
            DrawCube(parent, new Vector3(0.18f, 0.4f, -sw * 0.4f), new Vector3(0.25f, 0.8f, 0.28f), texCloth, z.Pants);
            DrawCube(parent, new Vector3(0, 1.15f + bob, 0), new Vector3(0.6f, 0.7f, 0.35f), texCloth, z.Shirt);
            DrawCube(parent, new Vector3(0, 1.75f + bob, 0), new Vector3(0.34f, 0.34f, 0.34f), texFlesh, Color.White);
            DrawCube(parent, new Vector3(0, 1.95f + bob, 0.02f), new Vector3(0.36f, 0.08f, 0.36f), texCloth, new Color(40, 32, 26));

            for (int side = -1; side <= 1; side += 2)
            {
                float ax = 0.4f * side;
                DrawCube(parent, new Vector3(ax, 1.35f + bob, -0.15f), new Vector3(0.18f, 0.18f, 0.35f), texCloth, z.Shirt);
                DrawCube(parent, new Vector3(ax, 1.35f + bob, -0.5f), new Vector3(0.15f, 0.15f, 0.4f), texFlesh, Color.White);
                DrawGlow(parent, new Vector3(0.08f * side, 1.78f + bob, -0.18f), new Vector3(0.06f, 0.06f, 0.04f), new Vector3(1f, 0.15f, 0.08f));
            }
        }

        static Matrix SegWorld(Vector3 a, Vector3 b, float thick)
        {
            Vector3 d = b - a;
            float len = d.Length();
            if (len < 1e-4f) return Matrix.CreateScale(0f);
            Vector3 z = d / len;
            Vector3 helper = MathF.Abs(z.Y) > 0.95f ? Vector3.UnitX : Vector3.UnitY;
            Vector3 x = Vector3.Normalize(Vector3.Cross(helper, z));
            Vector3 y = Vector3.Cross(z, x);
            Matrix basis = new Matrix(x.X, x.Y, x.Z, 0f, y.X, y.Y, y.Z, 0f, z.X, z.Y, z.Z, 0f, 0f, 0f, 0f, 1f);
            return Matrix.CreateScale(thick, thick, len) * basis * Matrix.CreateTranslation((a + b) * 0.5f);
        }

        void DrawRagdoll(Ragdoll r)
        {
            Vector3[] p = r.P;

            // torso frame from the shoulders and hips
            Vector3 shMid = (p[1] + p[2]) * 0.5f, hipMid = (p[3] + p[4]) * 0.5f;
            Vector3 right = Vector3.Normalize(p[2] - p[1]);
            Vector3 up0 = Vector3.Normalize(shMid - hipMid);
            Vector3 back = Vector3.Normalize(Vector3.Cross(right, up0));
            Vector3 up = Vector3.Cross(back, right);
            Matrix basis = new Matrix(right.X, right.Y, right.Z, 0f, up.X, up.Y, up.Z, 0f, back.X, back.Y, back.Z, 0f, 0f, 0f, 0f, 1f);

            Vector3 torso = (shMid + hipMid) * 0.5f;
            DrawCubeWorld(Matrix.CreateScale(0.6f, 0.7f, 0.35f) * basis * Matrix.CreateTranslation(torso), texCloth, r.Shirt);
            DrawCubeWorld(Matrix.CreateScale(0.34f) * basis * Matrix.CreateTranslation(p[0]), texFlesh, Color.White);

            DrawCubeWorld(SegWorld(p[1], p[5], 0.17f), texCloth, r.Shirt);
            DrawCubeWorld(SegWorld(p[2], p[6], 0.17f), texCloth, r.Shirt);
            DrawCubeWorld(SegWorld(p[5], p[7], 0.14f), texFlesh, Color.White);
            DrawCubeWorld(SegWorld(p[6], p[8], 0.14f), texFlesh, Color.White);

            DrawCubeWorld(SegWorld(p[3], p[9], 0.24f), texCloth, r.Pants);
            DrawCubeWorld(SegWorld(p[4], p[10], 0.24f), texCloth, r.Pants);
            DrawCubeWorld(SegWorld(p[9], p[11], 0.21f), texCloth, r.Pants);
            DrawCubeWorld(SegWorld(p[10], p[12], 0.21f), texCloth, r.Pants);
        }
    }
}

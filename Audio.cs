using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;

namespace ZombieSurvival
{
    /// <summary>
    /// All sounds are synthesized in code (noise bursts, tones, formant "voices") when the game starts,
    /// so no audio files are needed. If there is no audio device the game just runs silently.
    /// </summary>
    static class Synth
    {
        const int Rate = 22050;
        static readonly Random R = new Random(7);

        static float Noise() { return (float)(R.NextDouble() * 2.0 - 1.0); }
        static float Sin(float hz, float t) { return MathF.Sin(2f * MathF.PI * hz * t); }
        static float Exp(float x) { return MathF.Exp(x); }

        static byte[] ToPcm(float[] data, int count)
        {
            var buf = new byte[count * 2];
            for (int i = 0; i < count; i++)
            {
                short s = (short)(MathHelper.Clamp(data[i], -1f, 1f) * 30000f);
                buf[i * 2] = (byte)(s & 0xFF);
                buf[i * 2 + 1] = (byte)((s >> 8) & 0xFF);
            }
            return buf;
        }

        /// <summary>f(t seconds, p 0..1 progress) -> sample.</summary>
        static SoundEffect Make(float seconds, Func<float, float, float> f)
        {
            int n = Math.Max(1, (int)(seconds * Rate));
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float v = f(i / (float)Rate, i / (float)n);
                float edge = Math.Min(1f, Math.Min(i, n - 1 - i) / 48f);   // no clicks at the ends
                d[i] = v * edge;
            }
            return new SoundEffect(ToPcm(d, n), Rate, AudioChannels.Mono);
        }

        /// <summary>Seamless loop: the tail is blended into the start.</summary>
        static SoundEffect MakeLoop(float seconds, Func<float, float> f)
        {
            int n = (int)(seconds * Rate), x = Rate / 10;
            var tmp = new float[n + x];
            for (int i = 0; i < n + x; i++) tmp[i] = f(i / (float)Rate);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                if (i < x) { float a = i / (float)x; d[i] = tmp[i] * a + tmp[n + i] * (1f - a); }
                else d[i] = tmp[i];
            }
            return new SoundEffect(ToPcm(d, n), Rate, AudioChannels.Mono);
        }

        // ------------------------------------------------------------ weapons

        public static SoundEffect Shot(int id)
        {
            float[] dur = { 0.20f, 0.40f, 0.16f, 0.26f, 0.48f, 0.22f, 0.65f };
            float[] dec = { 28f, 14f, 34f, 24f, 11f, 30f, 8f };
            float[] low = { 130f, 75f, 150f, 105f, 60f, 95f, 48f };
            float[] lpA = { 0.55f, 0.35f, 0.65f, 0.50f, 0.28f, 0.50f, 0.22f };
            float lp = 0f, d = dec[id], f0 = low[id], a = lpA[id];
            return Make(dur[id], (t, p) =>
            {
                float n = Noise();
                lp += a * (n - lp);
                float crack = (n - lp) * Exp(-t * d * 2.5f) * 0.5f;
                float body = lp * Exp(-t * d) * 1.6f;
                float thump = Sin(f0 * (1f - 0.3f * p), t) * Exp(-t * d * 0.7f) * 0.9f;
                float v = crack + body + thump;
                if (id == 4) v += Noise() * Exp(-t * 7f) * 0.15f;
                return v * 0.8f;
            });
        }

        public static SoundEffect Click()
        {
            return Make(0.05f, (t, p) => (Noise() * 0.5f + Sin(1800f, t) * 0.5f) * Exp(-t * 90f));
        }

        static float Clack(float t, float at, float freq)
        {
            float u = t - at;
            if (u < 0f) return 0f;
            return (Noise() * 0.6f + Sin(freq, u) * 0.6f) * Exp(-u * 110f) * 0.8f;
        }

        public static SoundEffect Reload()
        {
            return Make(0.5f, (t, p) => Clack(t, 0f, 700f) + Clack(t, 0.22f, 950f) * 1.2f + Clack(t, 0.27f, 500f) * 0.6f);
        }

        public static SoundEffect Rack()
        {
            return Make(0.2f, (t, p) => Clack(t, 0f, 1200f) + Clack(t, 0.09f, 800f) * 1.1f);
        }

        public static SoundEffect KnifeSwish()
        {
            float lp = 0f;
            return Make(0.22f, (t, p) =>
            {
                float env = MathF.Sin(MathF.PI * p);
                env *= env;
                lp += (0.15f + 0.6f * p) * (Noise() - lp);
                return lp * env * 1.2f;
            });
        }

        public static SoundEffect KnifeHit()
        {
            float lp = 0f;
            return Make(0.2f, (t, p) =>
            {
                lp += 0.3f * (Noise() - lp);
                return (Sin(95f, t) * Exp(-t * 22f) + lp * Exp(-t * 30f) * 0.9f) * 0.9f;
            });
        }

        public static SoundEffect Flesh()
        {
            float lp = 0f;
            return Make(0.12f, (t, p) =>
            {
                lp += 0.35f * (Noise() - lp);
                return (Sin(110f, t) * Exp(-t * 35f) + lp * Exp(-t * 45f)) * 0.8f;
            });
        }

        public static SoundEffect Headshot()
        {
            return Make(0.16f, (t, p) =>
                (Noise() * Exp(-t * 60f) * 0.7f + Sin(420f, t) * Exp(-t * 40f) * 0.5f + Sin(90f, t) * Exp(-t * 25f) * 0.6f) * 0.9f);
        }

        // ------------------------------------------------------------ player

        public static SoundEffect Step()
        {
            float lp = 0f;
            return Make(0.12f, (t, p) =>
            {
                lp += 0.15f * (Noise() - lp);
                return (lp * 1.6f * Exp(-t * 38f) + Sin(70f, t) * Exp(-t * 45f) * 0.7f) * 0.8f;
            });
        }

        public static SoundEffect Land()
        {
            float lp = 0f;
            return Make(0.2f, (t, p) =>
            {
                lp += 0.1f * (Noise() - lp);
                return (lp * 2f * Exp(-t * 22f) + Sin(55f, t) * Exp(-t * 28f)) * 0.9f;
            });
        }

        public static SoundEffect Heartbeat()
        {
            return Make(0.6f, (t, p) =>
            {
                float a = t < 0.22f ? Sin(55f, t) * Exp(-t * 18f) : 0f;
                float u = t - 0.22f;
                float b = u >= 0f ? Sin(48f, u) * Exp(-u * 16f) * 0.7f : 0f;
                return (a + b) * 1.1f;
            });
        }

        // ------------------------------------------------------------ voices (zombies, player)

        static float Formant(float f, float center, float width)
        {
            float x = (f - center) / width;
            return Exp(-x * x);
        }

        static SoundEffect Voice(float dur, float f0a, float f0b, float fm1, float fm2, float breath, float gain)
        {
            float phase = 0f, lp = 0f;
            const float twoPi = 2f * MathF.PI;
            return Make(dur, (t, p) =>
            {
                float f0 = MathHelper.Lerp(f0a, f0b, p) * (1f + 0.04f * Sin(5.5f, t));
                phase += twoPi * f0 / Rate;
                if (phase > twoPi * 1000f) phase -= twoPi * 1000f;
                float v = 0f;
                for (int h = 1; h <= 14; h++)
                {
                    float fh = f0 * h;
                    if (fh > 4000f) break;
                    float w = 1f / h + 1.2f * Formant(fh, fm1, 140f) + 0.9f * Formant(fh, fm2, 220f);
                    v += MathF.Sin(h * phase) * w * 0.12f;
                }
                lp += 0.25f * (Noise() - lp);
                v += lp * breath;
                float env = MathF.Min(1f, p / 0.08f) * MathF.Pow(1f - p, 0.8f);
                return v * env * gain;
            });
        }

        public static SoundEffect Groan(int variant)
        {
            if (variant == 0) return Voice(1.2f, 85f, 55f, 520f, 1000f, 0.15f, 1.0f);
            if (variant == 1) return Voice(1.0f, 105f, 70f, 450f, 1100f, 0.18f, 1.0f);
            return Voice(1.4f, 70f, 50f, 600f, 900f, 0.12f, 1.0f);
        }

        public static SoundEffect ZombieAttack() { return Voice(0.5f, 120f, 90f, 700f, 1300f, 0.5f, 1.0f); }
        public static SoundEffect ZombieDie() { return Voice(0.8f, 110f, 40f, 500f, 900f, 0.3f, 1.0f); }
        public static SoundEffect PlayerHurt() { return Voice(0.35f, 160f, 110f, 650f, 1200f, 0.25f, 0.9f); }

        // ------------------------------------------------------------ world

        public static SoundEffect Door()
        {
            float lp = 0f, lp2 = 0f;
            return Make(1.1f, (t, p) =>
            {
                lp += 0.25f * (Noise() - lp);
                lp2 += 0.03f * (Noise() - lp2);
                float clunk = t < 0.25f ? (Sin(140f, t) * Exp(-t * 14f) + lp * Exp(-t * 40f) * 0.6f) : 0f;
                float rumble = lp2 * MathF.Sin(MathF.PI * p) * 2.2f;
                return (clunk + rumble) * 0.9f;
            });
        }

        public static SoundEffect Switch()
        {
            float phase = 0f, lp = 0f;
            return Make(1.6f, (t, p) =>
            {
                float f = 60f + 340f * p * p;
                phase += 2f * MathF.PI * f / Rate;
                if (phase > 2f * MathF.PI * 1000f) phase -= 2f * MathF.PI * 1000f;
                lp += 0.2f * (Noise() - lp);
                float clunk = t < 0.3f ? (Sin(90f, t) * Exp(-t * 12f) + lp * Exp(-t * 30f)) : 0f;
                float whine = MathF.Sin(phase) * MathF.Sin(MathF.PI * p) * 0.35f;
                return (clunk + whine + lp * 0.1f * p) * 0.9f;
            });
        }

        public static SoundEffect GeneratorHum()
        {
            float lp = 0f;
            return MakeLoop(1.0f, t =>
            {
                lp += 0.05f * (Noise() - lp);
                return (Sin(50f, t) * 0.5f + Sin(100f, t) * 0.3f + Sin(150f, t) * 0.12f + Sin(25f, t) * 0.2f + lp * 0.25f) * 0.5f;
            });
        }

        public static SoundEffect Plank()
        {
            float lp = 0f;
            return Make(0.28f, (t, p) =>
            {
                lp += 0.5f * (Noise() - lp);
                float v = lp * Exp(-t * 18f) * 1.1f + Sin(190f, t) * Exp(-t * 30f) * 0.8f;
                if (t > 0.08f) v += Noise() * Exp(-(t - 0.08f) * 60f) * 0.5f;
                return v * 0.9f;
            });
        }

        public static SoundEffect Hammer()
        {
            return Make(0.12f, (t, p) => (Sin(310f, t) * Exp(-t * 45f) + Noise() * Exp(-t * 160f) * 0.6f) * 0.9f);
        }

        public static SoundEffect Cash()
        {
            return Make(0.3f, (t, p) =>
            {
                float a = t < 0.08f ? Sin(988f, t) * Exp(-t * 12f) : 0f;
                float u = t - 0.08f;
                float b = u >= 0f ? Sin(1318f, u) * Exp(-u * 9f) : 0f;
                return (a + b) * 0.5f;
            });
        }

        public static SoundEffect Error()
        {
            return Make(0.25f, (t, p) => (MathF.Sin(2f * MathF.PI * 150f * t) > 0f ? 0.3f : -0.3f) * (1f - p));
        }

        public static SoundEffect BoxOpen()
        {
            return Make(1.0f, (t, p) =>
            {
                float v = Sin(523f, t) * Exp(-t * 4f) * 0.4f;
                if (t > 0.1f) v += Sin(659f, t - 0.1f) * Exp(-(t - 0.1f) * 4f) * 0.35f;
                if (t > 0.2f) v += Sin(784f, t - 0.2f) * Exp(-(t - 0.2f) * 4f) * 0.3f;
                if (t > 0.3f) v += Sin(1047f, t - 0.3f) * Exp(-(t - 0.3f) * 4f) * 0.3f;
                return v;
            });
        }

        public static SoundEffect Tick()
        {
            return Make(0.03f, (t, p) => Sin(2400f, t) * Exp(-t * 120f) * 0.6f);
        }

        public static SoundEffect WaveStart()
        {
            return Make(2.2f, (t, p) =>
            {
                float v = 0f;
                for (int h = 1; h <= 8; h++) v += Sin(82.4f * h, t) / h * 0.6f + Sin(123.5f * h, t) / h * 0.4f;
                float env = MathF.Pow(MathF.Sin(MathF.PI * p), 0.7f);
                return v * env * 0.5f;
            });
        }

        public static SoundEffect WaveEnd()
        {
            return Make(1.0f, (t, p) => (Sin(440f, t) * Exp(-t * 4f) * 0.4f + (t > 0.15f ? Sin(554f, t - 0.15f) * Exp(-(t - 0.15f) * 4f) * 0.35f : 0f)));
        }

        // ------------------------------------------------------------ loops

        public static SoundEffect HeliLoop()
        {
            float lp = 0f;
            return MakeLoop(1.0f, t =>
            {
                float chop = MathF.Pow(0.5f + 0.5f * Sin(17f, t), 3f);
                lp += 0.08f * (Noise() - lp);
                float whine = Sin(180f, t) * 0.15f + Sin(360f, t) * 0.07f;
                return (lp * 2.2f * chop + whine * (0.6f + 0.4f * chop) + Sin(34f, t) * 0.25f * chop) * 0.7f;
            });
        }

        public static SoundEffect Ambient()
        {
            float lp = 0f;
            return MakeLoop(8.0f, t =>
            {
                lp += 0.01f * (Noise() - lp);
                float swell = 0.6f + 0.4f * Sin(0.125f, t);
                float drone = Sin(55f, t) * 0.12f + Sin(82.5f, t) * 0.07f;
                return (lp * 5f * swell + drone) * 0.5f;
            });
        }
    }

    public partial class ZombieGame
    {
        readonly SoundEffect[] sShot = new SoundEffect[7];
        readonly SoundEffect[] sGroan = new SoundEffect[3];
        SoundEffect sClick, sDry, sReload, sRack, sKnifeSwish, sKnifeHit, sFlesh, sHead, sStep, sLand, sHurt, sBeat;
        SoundEffect sDoor, sSwitch, sHum, sPlank, sHammer, sCash, sError, sBoxOpen, sTick, sWaveStart, sWaveEnd;
        SoundEffect sZDie, sZAttack;
        SoundEffectInstance amb, hum, heli;
        bool audioOk, clearedSnd;
        float beatT, groanCd;

        void InitAudio()
        {
            try
            {
                for (int i = 0; i < sShot.Length; i++) sShot[i] = Synth.Shot(i);
                for (int i = 0; i < sGroan.Length; i++) sGroan[i] = Synth.Groan(i);
                sClick = Synth.Click(); sDry = Synth.Click(); sReload = Synth.Reload(); sRack = Synth.Rack();
                sKnifeSwish = Synth.KnifeSwish(); sKnifeHit = Synth.KnifeHit(); sFlesh = Synth.Flesh(); sHead = Synth.Headshot();
                sStep = Synth.Step(); sLand = Synth.Land(); sHurt = Synth.PlayerHurt(); sBeat = Synth.Heartbeat();
                sDoor = Synth.Door(); sSwitch = Synth.Switch(); sHum = Synth.GeneratorHum(); sPlank = Synth.Plank();
                sHammer = Synth.Hammer(); sCash = Synth.Cash(); sError = Synth.Error(); sBoxOpen = Synth.BoxOpen();
                sTick = Synth.Tick(); sWaveStart = Synth.WaveStart(); sWaveEnd = Synth.WaveEnd();
                sZDie = Synth.ZombieDie(); sZAttack = Synth.ZombieAttack();

                SoundEffect.MasterVolume = volumeStep / 10f;

                amb = Synth.Ambient().CreateInstance();
                amb.IsLooped = true;
                amb.Volume = 0.18f;
                amb.Play();

                heli = Synth.HeliLoop().CreateInstance();
                heli.IsLooped = true;
                heli.Volume = 0f;
                heli.Play();

                audioOk = true;
            }
            catch (Exception)
            {
                audioOk = false;     // no audio device: play silently
            }
        }

        void Snd(SoundEffect s, float vol = 1f, float pitch = 0f)
        {
            if (!audioOk || s == null) return;
            try { s.Play(MathHelper.Clamp(vol, 0f, 1f), MathHelper.Clamp(pitch, -1f, 1f), 0f); } catch (Exception) { }
        }

        /// <summary>Positional sound: louder when close, panned left/right, quieter through a floor.</summary>
        void SndAt(SoundEffect s, Vector3 pos, float vol = 1f, float pitch = 0f)
        {
            if (!audioOk || s == null) return;
            Vector3 rel = pos - Eye;
            float dist = rel.Length();
            float v = vol / (1f + dist * dist * 0.012f);
            if (MathF.Abs(pos.Y - pPos.Y) > 3f) v *= 0.5f;
            if (v < 0.02f) return;
            Vector3 right = new Vector3(MathF.Cos(yaw), 0f, -MathF.Sin(yaw));
            float pan = dist > 0.1f ? MathHelper.Clamp(Vector3.Dot(rel / dist, right) * 0.9f, -1f, 1f) : 0f;
            try { s.Play(MathHelper.Clamp(v, 0f, 1f), MathHelper.Clamp(pitch, -1f, 1f), pan); } catch (Exception) { }
        }

        void StartGenHum()
        {
            if (!audioOk) return;
            try
            {
                if (hum == null)
                {
                    hum = sHum.CreateInstance();
                    hum.IsLooped = true;
                }
                hum.Volume = 0f;
                hum.Play();
            }
            catch (Exception) { }
        }

        void StopGenHum()
        {
            if (!audioOk || hum == null) return;
            try { hum.Stop(); } catch (Exception) { }
        }

        void UpdateAudio(float dt)
        {
            if (!audioOk) return;
            groanCd = Math.Max(0f, groanCd - dt);

            try
            {
                amb.Volume = state == GameState.Menu ? 0.12f : 0.18f;

                // helicopter: audible on the roof, much quieter elsewhere, spools up when you escape
                float hv = 0f;
                if (state != GameState.Menu)
                {
                    float d = Vector3.Distance(pPos, heliPos);
                    hv = MathHelper.Clamp(1f - d / 60f, 0f, 1f) * 0.9f;
                    if (LevelOf(pPos.Y) != 2) hv *= 0.35f;
                    if (state == GameState.Won) hv = 1f;
                }
                heli.Volume = hv;
                heli.Pitch = state == GameState.Won ? MathF.Min(0.7f, heliLift * 0.02f) : 0f;

                if (hum != null && powerOn)
                {
                    float d = Vector3.Distance(pPos, genPos);
                    hum.Volume = state == GameState.Menu ? 0f : MathHelper.Clamp(1f - d / 45f, 0f, 1f) * 0.7f;
                }
            }
            catch (Exception) { }

            // heartbeat when badly hurt
            if (state == GameState.Playing && health < 35f)
            {
                beatT -= dt;
                if (beatT <= 0f)
                {
                    Snd(sBeat, 0.9f - health / 80f);
                    beatT = 0.85f + health / 100f;
                }
            }
        }
    }
}

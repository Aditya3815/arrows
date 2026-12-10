using System;
using Arrows.Core;
using UnityEngine;

namespace Arrows.Game
{
    /// <summary>
    /// PLACEHOLDER sounds, synthesised in code because there are no recorded clips yet (real foley comes later). Relay click, ratchet, dull tock,
    /// soft thud, soft tones, a filtered-noise friction loop. Deliberately plain: no stock "whoosh", no fanfare. Every clip is named PLACEHOLDER_*.
    /// </summary>
    public static class PlaceholderSynth
    {
        const int Rate = 22050;

        public static AudioClip[][] BuildAll(out AudioClip friction)
        {
            var all = new AudioClip[8][];
            for (int e = 0; e < all.Length; e++)
            {
                var ev = (SoundEvent)e;
                int n = AudioDirector.VariationCount(ev);
                all[e] = new AudioClip[n];
                for (int v = 0; v < n; v++) all[e][v] = Clip("PLACEHOLDER_" + ev + "_" + v, Render(ev, v));
            }
            friction = Clip("PLACEHOLDER_Friction", FrictionLoop());
            friction.hideFlags = HideFlags.None;
            return all;
        }

        static AudioClip Clip(string name, float[] data)
        {
            var c = AudioClip.Create(name, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            return c;
        }

        static float[] Render(SoundEvent e, int v)
        {
            switch (e)
            {
                case SoundEvent.TapAccepted: return RelayClick(v);
                case SoundEvent.Slide: return Ratchet(v);
                case SoundEvent.Exit: return Tock(v);
                case SoundEvent.Blocked: return Thud(v);
                case SoundEvent.HeartLoss: return HeartLoss(v);
                case SoundEvent.Hint: return SoftTone(v);
                case SoundEvent.Win: return ResolvedInterval(v);
                default: return UiTick(v);
            }
        }

        static float[] Buffer(float seconds) => new float[(int)(seconds * Rate)];
        static float T(int i) => (float)i / Rate;

        // xorshift noise, repeatable
        sealed class Noise { uint s; public Noise(uint seed) { s = seed == 0 ? 1u : seed; } public float Next() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (s & 0xFFFF) / 32768f - 1f; } }

        static float[] RelayClick(int v)
        {
            var d = Buffer(0.09f); var n = new Noise(11u + (uint)v * 7919u);
            float f = 1500f + v * 170f, knock = 175f + v * 14f, hp = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = T(i), raw = n.Next(); hp = raw - hp * 0.6f;                       // crude high-pass of the noise burst
                float burst = hp * Mathf.Exp(-t * 900f) * 0.5f;
                float tick = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * 75f) * 0.45f;
                float thunk = Mathf.Sin(2f * Mathf.PI * knock * t) * Mathf.Exp(-t * 85f) * 0.5f;
                d[i] = (burst + tick + thunk) * 0.8f;
            }
            return d;
        }

        static float[] Ratchet(int v)
        {
            var d = Buffer(0.12f); var n = new Noise(31u + (uint)v * 104729u);
            float f = 1100f + v * 130f;
            for (int k = 0; k < 3; k++)
            {
                int start = (int)(k * 0.016f * Rate);
                for (int i = 0; start + i < d.Length && i < 0.02f * Rate; i++)
                {
                    float t = T(i);
                    d[start + i] += (Mathf.Sin(2f * Mathf.PI * f * (1f + 0.1f * k) * t) * 0.35f + n.Next() * 0.25f) * Mathf.Exp(-t * 260f) * (1f - 0.18f * k);
                }
            }
            return d;
        }

        static float[] Tock(int v)
        {
            var d = Buffer(0.22f); var n = new Noise(47u + (uint)v * 15485863u);
            float f = 130f + v * 12f, lp = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = T(i); lp += (n.Next() - lp) * 0.12f;
                d[i] = (Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * 26f) * 0.75f + lp * Mathf.Exp(-t * 70f) * 0.35f) * 0.9f;
            }
            return d;
        }

        static float[] Thud(int v)
        {
            var d = Buffer(0.32f); var n = new Noise(61u + (uint)v * 32452843u);
            float f = 78f + v * 7f, lp = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = T(i); lp += (n.Next() - lp) * 0.06f;
                float sweep = 1f + 0.5f * Mathf.Exp(-t * 35f);
                d[i] = (Mathf.Sin(2f * Mathf.PI * f * sweep * t) * Mathf.Exp(-t * 15f) * 0.95f + lp * Mathf.Exp(-t * 45f) * 0.5f) * 0.9f;
            }
            return d;
        }

        static float[] HeartLoss(int v)
        {
            var d = Buffer(0.5f);
            float f0 = 392f * (1f + 0.02f * v);
            double ph = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float t = T(i);
                float f = Mathf.Lerp(f0, f0 * 0.84f, Mathf.Clamp01(t / 0.3f));          // a short soft step down
                ph += 2.0 * Math.PI * f / Rate;
                float env = Mathf.Clamp01(t / 0.02f) * Mathf.Exp(-t * 7f);
                d[i] = (float)Math.Sin(ph) * env * 0.5f + Mathf.Sin(2f * Mathf.PI * 92f * t) * Mathf.Exp(-t * 20f) * 0.35f;
            }
            return d;
        }

        static float[] SoftTone(int v)
        {
            var d = Buffer(0.7f);
            float f = 523.25f * (1f + 0.012f * v);
            for (int i = 0; i < d.Length; i++)
            {
                float t = T(i);
                float env = Mathf.Clamp01(t / 0.04f) * Mathf.Exp(-t * 4.5f);
                d[i] = (Mathf.Sin(2f * Mathf.PI * f * t) + 0.15f * Mathf.Sin(2f * Mathf.PI * f * 2f * t)) * env * 0.4f;
            }
            return d;
        }

        // One resolved interval: a root and a fifth above it, the upper note settling in from slightly flat. A single voice, no fanfare.
        static float[] ResolvedInterval(int v)
        {
            var d = Buffer(1.25f);
            float root = new[] { 261.63f, 293.66f, 246.94f }[v % 3], fifth = root * 1.5f;
            double p1 = 0, p2 = 0;
            for (int i = 0; i < d.Length; i++)
            {
                float t = T(i);
                float flat = Mathf.Lerp(0.94f, 1f, Mathf.Clamp01(t / 0.25f));
                p1 += 2.0 * Math.PI * root / Rate; p2 += 2.0 * Math.PI * fifth * flat / Rate;
                float env = Mathf.Clamp01(t / 0.06f) * Mathf.Exp(-t * 2.4f);
                d[i] = ((float)Math.Sin(p1) * 0.5f + (float)Math.Sin(p2) * 0.38f) * env * 0.7f;
            }
            return d;
        }

        static float[] UiTick(int v)
        {
            var d = Buffer(0.05f);
            float f = 1100f + v * 120f;
            for (int i = 0; i < d.Length; i++) { float t = T(i); d[i] = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * 160f) * 0.5f; }
            return d;
        }

        // 1 s seamless loop of low-passed noise: the last 60 ms are cross-faded into the first 60 ms.
        static float[] FrictionLoop()
        {
            int n = Rate, ov = (int)(0.06f * Rate);
            var x = new float[n + ov]; var noise = new Noise(2025u);
            float a = 0f, b = 0f;
            for (int i = 0; i < x.Length; i++)
            {
                a += (noise.Next() - a) * 0.18f; b += (a - b) * 0.18f;                         // two one-pole low-passes
                float ripple = 0.85f + 0.15f * Mathf.Sin(2f * Mathf.PI * 13f * T(i));
                x[i] = b * ripple * 2.6f;
            }
            var y = new float[n];
            for (int i = 0; i < n; i++)
            {
                if (i < ov) { float w = (float)i / ov; y[i] = x[i] * w + x[n + i] * (1f - w); }
                else y[i] = x[i];
            }
            return y;
        }
    }
}

using System;
using UnityEngine;

namespace Takkyuu
{
    public static class ProceduralSound
    {
        private const int SampleRate = 44100;

        public static AudioClip ServeCue() => Render("ServeCue", 0.16f, t => Tone(t, 0f, 1760f, 0.14f, 0.5f));

        public static AudioClip MyHit()
        {
            var noise = new System.Random(1);
            return Render("MyHit", 0.14f, t =>
                Knock(t, 0f, 2300f, 45f, 0.55f) + Knock(t, 0f, 3900f, 80f, 0.3f) +
                (float)(noise.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 400f) * 0.4f);
        }

        public static AudioClip OpponentHit() => Render("OpponentHit", 0.5f, t =>
            Knock(t, 0f, 780f, 38f, 0.6f) + Knock(t, 0.085f, 560f, 30f, 0.65f) +
            Knock(t, 0.2f, 780f, 34f, 0.14f) + Knock(t, 0.285f, 560f, 26f, 0.16f));

        public static AudioClip Point() => Render("Point", 0.5f, t =>
            Tone(t, 0f, 784f, 0.12f, 0.4f) + Tone(t, 0.11f, 988f, 0.12f, 0.4f) + Tone(t, 0.22f, 1319f, 0.26f, 0.4f));

        public static AudioClip Miss() => Render("Miss", 0.6f, t =>
            Buzz(t, 0f, 392f, 0.2f, 0.3f) + Buzz(t, 0.21f, 294f, 0.36f, 0.3f));

        public static AudioClip LockWarning() => Render("LockWarning", 0.26f, t =>
            Tone(t, 0f, 440f, 0.09f, 0.2f) + Tone(t, 0.14f, 440f, 0.09f, 0.2f));

        public static AudioClip Win() => Render("Win", 1.5f, t =>
            Tone(t, 0f, 523f, 0.15f, 0.35f) + Tone(t, 0.14f, 659f, 0.15f, 0.35f) + Tone(t, 0.28f, 784f, 0.15f, 0.35f) +
            Tone(t, 0.42f, 1047f, 0.95f, 0.3f) + Tone(t, 0.42f, 1319f, 0.95f, 0.22f) + Tone(t, 0.42f, 784f, 0.95f, 0.2f));

        public static AudioClip Lose() => Render("Lose", 1.6f, t =>
            Buzz(t, 0f, 440f, 0.3f, 0.25f) + Buzz(t, 0.3f, 415f, 0.3f, 0.25f) +
            Buzz(t, 0.6f, 392f, 0.3f, 0.25f) + Buzz(t, 0.9f, 330f, 0.65f, 0.28f));

        private static AudioClip Render(string name, float duration, Func<float, float> wave)
        {
            var samples = new float[Mathf.CeilToInt(duration * SampleRate)];
            for (int i = 0; i < samples.Length; i++)
                samples[i] = Mathf.Clamp(wave(i / (float)SampleRate), -1f, 1f);
            var clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static float Sine(float t, float frequency) => Mathf.Sin(2f * Mathf.PI * frequency * t);

        private static float Knock(float t, float start, float frequency, float decay, float volume)
        {
            t -= start;
            return t < 0f ? 0f : Sine(t, frequency) * Mathf.Exp(-t * decay) * volume;
        }

        private static float Envelope(float t, float duration)
        {
            if (t < 0f || t > duration) return 0f;
            return Mathf.Min(1f, t / 0.005f) * Mathf.Min(1f, (duration - t) / (duration * 0.5f));
        }

        private static float Tone(float t, float start, float frequency, float duration, float volume)
        {
            t -= start;
            return (Sine(t, frequency) + 0.25f * Sine(t, frequency * 2f)) * 0.8f * Envelope(t, duration) * volume;
        }

        private static float Buzz(float t, float start, float frequency, float duration, float volume)
        {
            t -= start;
            return (Sine(t, frequency) + 0.5f * Sine(t, frequency * 3f) + 0.25f * Sine(t, frequency * 5f)) * Envelope(t, duration) * volume;
        }
    }
}

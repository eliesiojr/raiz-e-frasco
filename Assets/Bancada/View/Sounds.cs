using System;
using UnityEngine;

namespace RaizEFrasco.View
{
    sealed class Sounds
    {
        const int Rate = 44100;

        public readonly AudioSource Grit, Bubble, Whoosh;
        public readonly AudioClip Plop, Ting, Chime, Discover, Pop, Puff;
        readonly AudioSource shots;
        readonly System.Random random = new System.Random(7);

        public Sounds(GameObject host)
        {
            shots = host.AddComponent<AudioSource>();

            float low = 0f;
            Grit = Loop(host, Clip("grit", 1f, t =>
            {
                float n = Noise();
                low += (n - low) * 0.3f;
                return (n - low) * (random.NextDouble() < 0.5 ? 0.7f : 0.2f);
            }));
            Bubble = Loop(host, Clip("bubble", 2f, t =>
            {
                // eight blips a second, each rising in pitch; pitches repeat only every loop
                int i = (int)(t * 8f);
                float local = t * 8f - i;
                float freq = 180f + i * 137 % 260;
                return Mathf.Sin(2f * Mathf.PI * freq * local / 8f * (1f + local)) * Mathf.Sin(Mathf.PI * local) * 0.5f;
            }));
            float air = 0f;
            Whoosh = Loop(host, Clip("whoosh", 1f, t => (air += (Noise() - air) * 0.08f) * 2.5f));

            Plop = Clip("plop", 0.18f, t => Mathf.Sin(2f * Mathf.PI * (380f * t - 800f * t * t)) * Mathf.Exp(-18f * t));
            Ting = Clip("ting", 0.6f, t => Tone(1760f, t, 8f) * 0.6f);
            Chime = Clip("chime", 1.1f, t => (Tone(523.25f, t, 4f) + Tone(659.25f, t - 0.14f, 4f) + Tone(783.99f, t - 0.28f, 3f)) * 0.4f);
            Discover = Clip("discover", 0.8f, t => (Tone(440f, t, 5f) + Tone(880f, t - 0.18f, 4f)) * 0.45f);
            Pop = Clip("pop", 0.1f, t => Mathf.Sin(2f * Mathf.PI * 240f * t) * Mathf.Exp(-40f * t));
            float soft = 0f;
            Puff = Clip("puff", 0.5f, t => (soft += (Noise() - soft) * 0.05f) * Mathf.Exp(-6f * t) * 2f);
        }

        public void Play(AudioClip clip, float volume = 0.4f) => shots.PlayOneShot(clip, volume);

        float Noise() => (float)random.NextDouble() * 2f - 1f;

        static float Tone(float freq, float t, float decay) =>
            t < 0f ? 0f : Mathf.Sin(2f * Mathf.PI * freq * t) * Mathf.Exp(-decay * t) * Mathf.Min(1f, t * 200f);

        static AudioClip Clip(string name, float seconds, Func<float, float> wave)
        {
            var data = new float[(int)(seconds * Rate)];
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(wave(i / (float)Rate), -1f, 1f);
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioSource Loop(GameObject host, AudioClip clip)
        {
            var source = host.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.volume = 0f;
            source.Play();
            return source;
        }
    }
}

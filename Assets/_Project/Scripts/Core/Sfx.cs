using UnityEngine;

namespace MutuallyAssured
{
    /// <summary>
    /// Placeholder sounds synthesized at startup, so the prototype has whistles, sirens and
    /// clangs without any audio assets. Swap for real recordings later.
    /// </summary>
    public static class Sfx
    {
        private const int Rate = 22050;
        private static AudioClip _whistle, _siren, _clang, _boom, _bell, _hiss, _kapow, _thud;

        public static AudioClip Whistle => _whistle ??= Make("whistle", 2f, (t, i) => Mathf.Sin(2f * Mathf.PI * Phase(i, f => 1400f + 300f * Mathf.Sin(f * 6f))) * 0.35f);
        public static AudioClip Siren => _siren ??= Make("siren", 4f, (t, i) => Mathf.Sin(2f * Mathf.PI * Phase(i, f => 520f + 380f * (0.5f - 0.5f * Mathf.Cos(f * Mathf.PI * 2f / 4f)))) * 0.5f);
        public static AudioClip Clang => _clang ??= Make("clang", 0.35f, (t, i) => Env(t, 0.35f, 10f) * (Mathf.Sin(t * 2f * Mathf.PI * 1830f) + 0.7f * Mathf.Sin(t * 2f * Mathf.PI * 2710f) + 0.4f * Mathf.Sin(t * 2f * Mathf.PI * 4120f)) * 0.3f);
        public static AudioClip Boom => _boom ??= Make("boom", 2.5f, (t, i) => Env(t, 2.5f, 1.8f) * Brown() * 1.2f);
        public static AudioClip Bell => _bell ??= Make("bell", 1.2f, (t, i) => Env(t, 1.2f, 3f) * (Mathf.Sin(t * 2f * Mathf.PI * 880f) + 0.5f * Mathf.Sin(t * 2f * Mathf.PI * 1320f)) * 0.4f);
        public static AudioClip Hiss => _hiss ??= Make("hiss", 1f, (t, i) => (Random.value * 2f - 1f) * 0.15f);
        public static AudioClip Kapow => _kapow ??= Make("kapow", 0.6f, (t, i) => Env(t, 0.6f, 6f) * (Random.value * 2f - 1f) * 0.8f);
        public static AudioClip Thud => _thud ??= Make("thud", 0.3f, (t, i) => Env(t, 0.3f, 12f) * Mathf.Sin(t * 2f * Mathf.PI * 90f) * 0.8f);

        private static float _phase;
        private static float _brown;

        private static float Phase(int i, System.Func<float, float> freqAt)
        {
            if (i == 0) _phase = 0f;
            float f = freqAt(i / (float)Rate);
            _phase += f / Rate;
            return _phase;
        }

        private static float Brown()
        {
            _brown = Mathf.Clamp(_brown + (Random.value * 2f - 1f) * 0.08f, -1f, 1f);
            return _brown;
        }

        private static float Env(float t, float len, float k) => Mathf.Exp(-t * k) * Mathf.Clamp01((len - t) * 20f);

        private static AudioClip Make(string name, float seconds, System.Func<float, int, float> fn)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            float[] data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(fn(i / (float)Rate, i), -1f, 1f);
            AudioClip clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>One-shot 3D sound at a point. Big sounds use a long rolloff so the whole street hears them.</summary>
        public static void PlayAt(AudioClip clip, Vector3 pos, float volume = 1f, float pitch = 1f, float maxDistance = 120f)
        {
            if (clip == null) return;
            GameObject go = new GameObject("sfx_" + clip.name);
            go.transform.position = pos;
            AudioSource src = go.AddComponent<AudioSource>();
            Configure3D(src, maxDistance);
            src.clip = clip;
            src.volume = volume;
            src.pitch = pitch;
            src.Play();
            Object.Destroy(go, clip.length / Mathf.Max(0.1f, pitch) + 0.1f);
        }

        public static AudioSource Loop(GameObject host, AudioClip clip, float volume, float maxDistance)
        {
            AudioSource src = host.AddComponent<AudioSource>();
            Configure3D(src, maxDistance);
            src.clip = clip;
            src.loop = true;
            src.volume = volume;
            return src;
        }

        public static void Configure3D(AudioSource src, float maxDistance)
        {
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 4f;
            src.maxDistance = maxDistance;
            src.dopplerLevel = 0f;
            src.playOnAwake = false;
        }
    }
}

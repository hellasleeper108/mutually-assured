using System;
using System.Collections.Generic;
using UnityEngine;

namespace MutuallyAssured
{
    /// <summary>Greybox juice: explosions, mushroom clouds, KAPOW bursts, sparks, exhaust puffs, craters.</summary>
    public static class Fx
    {
        private static readonly List<GameObject> Craters = new List<GameObject>();

        private static readonly Color Fire = new Color(1f, 0.55f, 0.15f);
        private static readonly Color SmokeGrey = new Color(0.55f, 0.53f, 0.5f);

        public static void Explosion(Vector3 pos, int tier)
        {
            float radius = GameConfig.BlastRadius[tier];
            Sfx.PlayAt(Sfx.Boom, pos, 1f, tier == 3 ? 0.5f : tier == 2 ? 0.75f : 1f, tier == 3 ? 400f : 200f);

            GameObject ball = Greybox.Ball(null, "Blast", pos, 1f, Fire, false, 3f);
            Animate(ball, 1.2f, (go, t) =>
            {
                float s = Mathf.Lerp(1f, radius * 2f, Mathf.Sqrt(Mathf.Min(1f, t * 2f)));
                go.transform.localScale = Vector3.one * s * (t > 0.5f ? Mathf.Lerp(1f, 0.2f, (t - 0.5f) * 2f) : 1f);
            });

            if (tier == 3)
            {
                // Mushroom cloud: a rising stem and cap that hang around so everyone sees it.
                GameObject stem = Greybox.Cyl(null, "MushroomStem", pos, new Vector3(6f, 1f, 6f), SmokeGrey, false, 0.3f);
                GameObject cap = Greybox.Ball(null, "MushroomCap", pos, 4f, new Color(0.85f, 0.6f, 0.4f), false, 0.6f);
                Animate(stem, 10f, (go, t) =>
                {
                    float h = Mathf.Lerp(1f, 22f, Mathf.Min(1f, t * 4f));
                    go.transform.localScale = new Vector3(6f, h, 6f);
                    go.transform.position = pos + Vector3.up * h;
                });
                Animate(cap, 10f, (go, t) =>
                {
                    float k = Mathf.Min(1f, t * 4f);
                    go.transform.position = pos + Vector3.up * Mathf.Lerp(2f, 46f, k);
                    go.transform.localScale = new Vector3(Mathf.Lerp(4f, 34f, k), Mathf.Lerp(4f, 16f, k), Mathf.Lerp(4f, 34f, k));
                });
            }

            GameObject crater = Greybox.Cyl(null, "Crater", pos + Vector3.up * 0.04f, new Vector3(radius * 0.9f, 0.02f, radius * 0.9f), new Color(0.18f, 0.16f, 0.14f), false);
            Craters.Add(crater);

            Hud.Popup(pos + Vector3.up * 4f, tier == 3 ? "KA-BLAMMO!!" : "KA-BOOM!", new Color(1f, 0.5f, 0.2f), 2.5f);

            PlayerController local = PlayerController.Local;
            if (local != null)
            {
                float d = Vector3.Distance(local.transform.position, pos);
                local.Shake(Mathf.Clamp01(1f - d / (radius * 4f)) * (tier == 3 ? 1.5f : 0.7f));
            }
        }

        public static void Kapow(Vector3 pos, int tier)
        {
            Sfx.PlayAt(Sfx.Kapow, pos, 1f, 1f, 200f);
            GameObject burst = Greybox.Ball(null, "Kapow", pos, 1f, new Color(1f, 0.95f, 0.3f), false, 4f);
            Animate(burst, 0.6f, (go, t) => go.transform.localScale = Vector3.one * Mathf.Lerp(1f, 6f + tier * 2f, t) * (1f - t * 0.7f));
            for (int i = 0; i < 8; i++) Puff(pos + UnityEngine.Random.insideUnitSphere * 2f, 1.2f, new Color(1f, 0.9f, 0.85f));
            Hud.Popup(pos, "KAPOW!", new Color(1f, 0.9f, 0.2f), 2f);
            if (tier == 3) Puff(pos, 8f, new Color(0.5f, 0.85f, 0.4f)); // fallout cloud
        }

        public static void Sparks(Vector3 pos)
        {
            for (int i = 0; i < 6; i++)
            {
                Vector3 dir = UnityEngine.Random.onUnitSphere;
                GameObject s = Greybox.Box(null, "Spark", pos, Vector3.one * 0.1f, new Color(1f, 0.9f, 0.4f), false, 4f);
                Animate(s, 0.35f, (go, t) => go.transform.position = pos + dir * t * 3f);
            }
        }

        public static void Smoke(Vector3 pos)
        {
            for (int i = 0; i < 6; i++) Puff(pos + UnityEngine.Random.insideUnitSphere, 1.5f);
        }

        public static void Puff(Vector3 pos, float size) => Puff(pos, size, new Color(0.85f, 0.85f, 0.85f));

        public static void Puff(Vector3 pos, float size, Color c)
        {
            GameObject p = Greybox.Ball(null, "Puff", pos, size, c, false);
            Animate(p, 1.2f, (go, t) =>
            {
                go.transform.localScale = Vector3.one * size * (1f + t) * (1f - t);
                go.transform.position = pos + Vector3.up * t * 1.5f;
            });
        }

        public static void ClearRound()
        {
            foreach (GameObject c in Craters) if (c != null) UnityEngine.Object.Destroy(c);
            Craters.Clear();
        }

        public static void Animate(GameObject go, float life, Action<GameObject, float> step)
        {
            FxAnim a = go.AddComponent<FxAnim>();
            a.Life = life;
            a.Step = step;
        }
    }

    public class FxAnim : MonoBehaviour
    {
        public float Life = 1f;
        public Action<GameObject, float> Step;
        private float _age;

        private void Update()
        {
            _age += Time.deltaTime;
            float t = Mathf.Clamp01(_age / Life);
            Step?.Invoke(gameObject, t);
            if (_age >= Life) Destroy(gameObject);
        }
    }
}

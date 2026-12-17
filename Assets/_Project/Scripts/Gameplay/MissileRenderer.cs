using System.Collections.Generic;
using UnityEngine;

namespace MutuallyAssured
{
    /// <summary>
    /// Draws every missile in GameState.Missiles from its launch values alone. The body follows the
    /// clean analytic curve; a child mesh adds a comic wobble (Tier 1 sputters) while the hitbox math
    /// stays on the curve. Each missile whistles, rising in pitch as it nears its target.
    /// </summary>
    public class MissileRenderer : MonoBehaviour
    {
        public static MissileRenderer Instance { get; private set; }

        private class View
        {
            public Transform Root, Wobble, Body;
            public AudioSource Whistle;
            public float FlashUntil, PuffTimer;
            public int Tier;
        }

        private readonly Dictionary<int, View> _views = new Dictionary<int, View>();
        private readonly HashSet<int> _seen = new HashSet<int>();
        private readonly List<int> _remove = new List<int>();

        private static readonly Color[] TierColor = { Color.white, new Color(0.9f, 0.2f, 0.15f), new Color(0.95f, 0.55f, 0.1f), new Color(0.4f, 0.95f, 0.35f) };

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            foreach (View v in _views.Values) if (v.Root != null) Destroy(v.Root.gameObject);
        }

        public void Flash(int id)
        {
            if (_views.TryGetValue(id, out View v)) v.FlashUntil = Time.time + 0.08f;
        }

        private void LateUpdate()
        {
            GameState gs = GameState.Instance;
            if (gs == null) return;
            double now = NetClock.Now;
            _seen.Clear();

            for (int i = 0; i < gs.Missiles.Count; i++)
            {
                MissileState m = gs.Missiles[i];
                _seen.Add(m.Id);
                if (!_views.TryGetValue(m.Id, out View v))
                {
                    v = Create(m);
                    _views[m.Id] = v;
                }

                float t = MissileMath.Progress(m, now);
                Vector3 pos = MissileMath.Position(m, t);
                Vector3 vel = MissileMath.Velocity(m, t);
                v.Root.position = pos;
                if (vel.sqrMagnitude > 0.01f) v.Root.rotation = Quaternion.FromToRotation(Vector3.up, vel.normalized);

                float wobbleAmp = m.Tier == 1 ? 0.35f : m.Tier == 2 ? 0.15f : 0.08f;
                float wobbleFreq = m.Tier == 1 ? 11f : 5f;
                v.Wobble.localPosition = new Vector3(Mathf.Sin(Time.time * wobbleFreq + m.Id) * wobbleAmp, 0f, Mathf.Cos(Time.time * wobbleFreq * 0.7f + m.Id) * wobbleAmp);

                bool flashing = Time.time < v.FlashUntil;
                Greybox.Recolor(v.Body.gameObject, flashing ? Color.white : TierColor[m.Tier], flashing ? 4f : (m.Tier == 3 ? 1.5f : 0.3f));

                v.Whistle.pitch = 0.7f + t * 0.9f;
                v.Whistle.volume = 0.4f + t * 0.6f;

                v.PuffTimer -= Time.deltaTime;
                if (v.PuffTimer <= 0f)
                {
                    v.PuffTimer = 0.12f;
                    Fx.Puff(v.Body.position, 0.3f + m.Tier * 0.25f);
                }
            }

            _remove.Clear();
            foreach (KeyValuePair<int, View> kv in _views)
                if (!_seen.Contains(kv.Key)) _remove.Add(kv.Key);
            foreach (int id in _remove)
            {
                if (_views[id].Root != null) Destroy(_views[id].Root.gameObject);
                _views.Remove(id);
            }
        }

        private View Create(MissileState m)
        {
            float d = GameConfig.VisualDiameter[m.Tier];
            Transform root = new GameObject($"Missile_{m.Id}_T{m.Tier}").transform;
            Transform wobble = new GameObject("Wobble").transform;
            wobble.SetParent(root, false);
            GameObject body = Greybox.Cyl(wobble, "Body", Vector3.zero, new Vector3(d, d * 1.6f, d), TierColor[m.Tier], false);
            Greybox.Ball(wobble, "Nose", new Vector3(0f, d * 1.6f, 0f), d, Greybox.Darken(TierColor[m.Tier], 0.6f), false);
            Greybox.Box(wobble, "FinA", new Vector3(0f, -d * 1.3f, 0f), new Vector3(d * 2.2f, d * 0.6f, 0.05f), Color.white, false);
            Greybox.Box(wobble, "FinB", new Vector3(0f, -d * 1.3f, 0f), new Vector3(0.05f, d * 0.6f, d * 2.2f), Color.white, false);
            AudioSource whistle = Sfx.Loop(root.gameObject, Sfx.Whistle, 0.5f, 160f);
            whistle.Play();
            return new View { Root = root, Wobble = wobble, Body = body.transform, Whistle = whistle, Tier = m.Tier };
        }
    }
}

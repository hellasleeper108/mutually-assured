using System.Collections.Generic;
using UnityEngine;

namespace MutuallyAssured
{
    /// <summary>
    /// The owner's slingshot. Hold left mouse to draw (a dotted arc previews the first ~40% of the
    /// shot), release to fire. Pellets are simulated locally and swept against every missile's
    /// analytic position each frame (a 0.35 m sphere cast against the inflated hitbox), so they
    /// never tunnel. On a hit we play the CLANG and flash immediately, then tell the host, which
    /// favors the shooter. Other players see a cosmetic copy of each pellet.
    /// </summary>
    public class LocalSlingshot : MonoBehaviour
    {
        private const float Gravity = 9.81f;
        private const float MinSpeed = 28f, MaxSpeed = 62f;

        public int Pellets { get; private set; } = GameConfig.PouchSize;
        public float Draw { get; private set; }

        private PlayerController _pc;
        private LineRenderer _line;
        private readonly Dictionary<int, int> _hitsPerMissile = new Dictionary<int, int>();

        private class Pellet
        {
            public Transform View;
            public Vector3 Pos, Vel;
            public float Life;
            public bool Real;
        }

        private static readonly List<Pellet> Live = new List<Pellet>();

        public void Init(PlayerController pc)
        {
            _pc = pc;
            GameObject lineGo = new GameObject("SlingshotArc");
            lineGo.transform.SetParent(transform, false);
            _line = lineGo.AddComponent<LineRenderer>();
            _line.sharedMaterial = Greybox.Mat(new Color(1f, 0.95f, 0.6f), 1.5f);
            _line.widthMultiplier = 0.03f;
            _line.positionCount = 0;
            _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public void Refill() => Pellets = GameConfig.PouchSize;

        private void Update()
        {
            if (_pc == null || _pc.Cam == null) return;
            bool canShoot = Cursor.lockState == CursorLockMode.Locked
                            && !_pc.IsKnocked(NetClock.Now)
                            && _pc.CarryIndex.Value < 0
                            && Pellets > 0;

            if (canShoot && InputShim.MouseHeld)
            {
                Draw = Mathf.Min(1f, Draw + Time.deltaTime / 0.6f);
                DrawPreview();
            }
            else if (Draw > 0f)
            {
                if (canShoot && Draw > 0.15f) Fire();
                Draw = 0f;
                _line.positionCount = 0;
            }

            Simulate(Time.deltaTime);
        }

        private void Aim(out Vector3 origin, out Vector3 velocity)
        {
            Transform cam = _pc.Cam.transform;
            origin = cam.position + cam.forward * 0.5f - cam.up * 0.1f;
            velocity = cam.forward * Mathf.Lerp(MinSpeed, MaxSpeed, Draw);
        }

        private void DrawPreview()
        {
            Aim(out Vector3 o, out Vector3 v);
            const int n = 16;
            float span = 1.2f * 0.4f; // first ~40% of a typical flight
            _line.positionCount = n;
            for (int i = 0; i < n; i++)
            {
                float t = span * i / (n - 1);
                _line.SetPosition(i, o + v * t + 0.5f * Gravity * t * t * Vector3.down);
            }
        }

        private void Fire()
        {
            Aim(out Vector3 o, out Vector3 v);
            Pellets--;
            Spawn(o, v, true);
            Sfx.PlayAt(Sfx.Thud, o, 0.4f, 2.2f, 20f);
            _pc.CmdFirePellet(o, v);
        }

        public static void SpawnCosmetic(Vector3 origin, Vector3 velocity) => Spawn(origin, velocity, false);

        private static void Spawn(Vector3 o, Vector3 v, bool real)
        {
            GameObject view = Greybox.Ball(null, "Pellet", o, 0.12f, new Color(0.3f, 0.3f, 0.3f), false);
            Live.Add(new Pellet { View = view.transform, Pos = o, Vel = v, Life = 4f, Real = real });
        }

        private void Simulate(float dt)
        {
            GameState gs = GameState.Instance;
            double now = NetClock.Now;
            for (int i = Live.Count - 1; i >= 0; i--)
            {
                Pellet p = Live[i];
                Vector3 from = p.Pos;
                p.Vel += Vector3.down * Gravity * dt;
                p.Pos += p.Vel * dt;
                p.Life -= dt;
                if (p.View != null) p.View.position = p.Pos;

                bool dead = p.Life <= 0f || p.Pos.y < -0.5f;
                if (!dead && p.Real && gs != null && TryHit(gs, from, p.Pos, now)) dead = true;

                if (dead)
                {
                    if (p.View != null) Destroy(p.View.gameObject);
                    Live.RemoveAt(i);
                }
            }
        }

        private bool TryHit(GameState gs, Vector3 from, Vector3 to, double now)
        {
            for (int i = 0; i < gs.Missiles.Count; i++)
            {
                MissileState m = gs.Missiles[i];
                Vector3 mp = MissileMath.Position(m, now);
                float r = GameConfig.HitboxRadius[m.Tier] + GameConfig.PelletCastRadius;
                if (MissileMath.SqrDistancePointSegment(mp, from, to) > r * r) continue;

                // Instant local juice, no waiting on the host.
                _hitsPerMissile.TryGetValue(m.Id, out int hits);
                hits++;
                _hitsPerMissile[m.Id] = hits;
                Sfx.PlayAt(Sfx.Clang, mp, 1f, 1f + 0.18f * (hits - 1), 150f); // each CLANG pitches up
                Fx.Sparks(mp);
                if (MissileRenderer.Instance != null) MissileRenderer.Instance.Flash(m.Id);
                Hud.Popup(mp, "CLANG!", new Color(1f, 0.95f, 0.5f));

                _pc.CmdPelletHit(m.Id, 1);
                return true;
            }
            return false;
        }
    }
}

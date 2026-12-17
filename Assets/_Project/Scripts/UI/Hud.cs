using System.Collections.Generic;
using UnityEngine;

namespace MutuallyAssured
{
    /// <summary>
    /// Immediate-mode greybox UI: connect menu, round timer, Nuclear Winter meter, event feed,
    /// interaction prompt, house panel, incoming-missile warnings, scoreboard and pause menu.
    /// No Canvas or prefabs needed. Replace with the halftone magazine UI later.
    /// </summary>
    public class Hud : MonoBehaviour
    {
        private static readonly List<(string text, float time)> Feed = new List<(string, float)>();
        private static readonly List<(Vector3 pos, string text, Color color, float until)> Popups = new List<(Vector3, string, Color, float)>();

        public static bool WantsMouse { get; private set; }

        private string _name = "Neighbor";
        private string _address = "127.0.0.1";
        private GUIStyle _big, _mid, _small, _center, _box;

        public static void AddFeed(string text)
        {
            Feed.Add((text, Time.time));
            if (Feed.Count > 8) Feed.RemoveAt(0);
            Debug.Log("[Sunnyvale] " + text);
        }

        public static void Popup(Vector3 worldPos, string text, Color color, float seconds = 1f)
        {
            Popups.Add((worldPos, text, color, Time.time + seconds));
        }

        private void Awake()
        {
            _name = PlayerPrefs.GetString("ma_name", "Neighbor");
            _address = PlayerPrefs.GetString("ma_addr", "127.0.0.1");
            Settings.MouseSensitivity = PlayerPrefs.GetFloat("ma_sens", 2f);
        }

        private void Styles()
        {
            if (_big != null) return;
            _big = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _mid = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold };
            _small = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
            _center = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            _box = new GUIStyle(GUI.skin.box) { fontSize = 14, alignment = TextAnchor.UpperLeft, padding = new RectOffset(10, 10, 8, 8) };
        }

        private void Update()
        {
            GameState gs = GameState.Instance;
            PlayerController me = PlayerController.Local;
            if (gs != null && me != null && gs.Phase.Value != RoundPhase.Playing && InputShim.Down(K.Enter) && NetBootstrap.Instance != null && NetBootstrap.Instance.IsHost)
                me.CmdStartRound();
        }

        private void OnGUI()
        {
            Styles();
            NetBootstrap boot = NetBootstrap.Instance;
            PlayerController me = PlayerController.Local;
            GameState gs = GameState.Instance;

            if (boot == null || !boot.IsConnected || me == null || gs == null)
            {
                WantsMouse = true;
                DrawMenu(boot);
                return;
            }

            DrawTopBar(gs);
            DrawFeed();
            DrawCrosshairAndPrompt(me);
            DrawHousePanel(gs, me);
            DrawNeighborhood(gs, me);
            DrawIncoming(gs, me);
            DrawPopups();

            // Clicking the game re-locks the cursor, unless the click lands on one of these panels.
            bool unlocked = Cursor.lockState != CursorLockMode.Locked;
            bool overUi = false;
            bool showBoard = InputShim.Held(K.Tab) || gs.Phase.Value != RoundPhase.Playing;
            if (showBoard && DrawScoreboard(gs, boot).Contains(Event.current.mousePosition)) overUi = true;
            if (unlocked && gs.Phase.Value == RoundPhase.Playing && DrawPause(boot).Contains(Event.current.mousePosition)) overUi = true;
            if (unlocked && gs.Phase.Value != RoundPhase.Playing && DrawPause(boot).Contains(Event.current.mousePosition)) overUi = true;
            if (Event.current.type == EventType.Repaint) WantsMouse = unlocked && overUi;
        }

        // ------------------------------------------------------------------ menu

        private void DrawMenu(NetBootstrap boot)
        {
            float w = 460f, h = 380f;
            Rect r = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);
            GUI.Box(r, "");
            GUILayout.BeginArea(new Rect(r.x + 20, r.y + 15, w - 40, h - 30));
            GUILayout.Label("MUTUALLY ASSURED", _big);
            GUILayout.Label("Sunnyvale Circle  ·  first playable", _center);
            GUILayout.Space(10);
            GUILayout.Label("Your name");
            _name = GUILayout.TextField(_name, 20);
            PlayerController.PendingName = _name;
            GUILayout.Label("Host address (for Join over LAN / IP)");
            _address = GUILayout.TextField(_address, 64);
            GUILayout.Space(8);

            bool busy = boot == null || boot.IsBusy;
            GUI.enabled = !busy;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Host (LAN / IP)", GUILayout.Height(34))) { Save(); boot.HostLan(); }
            if (GUILayout.Button("Join (LAN / IP)", GUILayout.Height(34))) { Save(); boot.JoinLan(_address); }
            GUILayout.EndHorizontal();
#if MA_STEAM
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Host Steam lobby", GUILayout.Height(34))) { Save(); boot.HostSteam(); }
            GUILayout.Label("Friends join from your Steam invite.", _small);
            GUILayout.EndHorizontal();
#else
            GUILayout.Label("Steam lobbies: add the MA_STEAM define (see README).", _small);
#endif
            GUI.enabled = true;
            GUILayout.Space(6);
            if (boot != null) GUILayout.Label(boot.Status, _small);
            GUILayout.EndArea();
        }

        private void Save()
        {
            PlayerPrefs.SetString("ma_name", _name);
            PlayerPrefs.SetString("ma_addr", _address);
            PlayerPrefs.Save();
        }

        // ------------------------------------------------------------------ in-game

        private void DrawTopBar(GameState gs)
        {
            float w = 420f;
            Rect r = new Rect((Screen.width - w) / 2f, 8f, w, 64f);
            GUI.Box(r, "");
            string phase = gs.Phase.Value == RoundPhase.Lobby ? "Waiting to start"
                : gs.Phase.Value == RoundPhase.RoundOver ? (gs.NuclearWinter.Value ? "NUCLEAR WINTER" : "Round over")
                : $"Round {gs.Round.Value}/{GameConfig.RoundsPerSession}   {Mathf.FloorToInt(gs.TimeLeft / 60f)}:{Mathf.FloorToInt(gs.TimeLeft % 60f):00}";
            GUI.Label(new Rect(r.x, r.y + 2, w, 26), phase, new GUIStyle(_mid) { alignment = TextAnchor.MiddleCenter });

            // Winter meter with its three zones: Fall-Out Advisory, Ash and Static, Doomsday Cap.
            Rect bar = new Rect(r.x + 12, r.y + 34, w - 24, 18);
            Fill(new Rect(bar.x, bar.y, bar.width * 0.5f, bar.height), new Color(0.85f, 0.8f, 0.4f, 0.35f));
            Fill(new Rect(bar.x + bar.width * 0.5f, bar.y, bar.width * 0.35f, bar.height), new Color(0.6f, 0.6f, 0.65f, 0.35f));
            Fill(new Rect(bar.x + bar.width * 0.85f, bar.y, bar.width * 0.15f, bar.height), new Color(0.8f, 0.2f, 0.2f, 0.35f));
            Fill(new Rect(bar.x, bar.y + 4, bar.width * Mathf.Clamp01(gs.Winter.Value / 100f), bar.height - 8), new Color(0.95f, 0.95f, 1f, 0.95f));
            GUI.Label(new Rect(bar.x, bar.y - 1, bar.width, bar.height), $"Nuclear Winter {gs.Winter.Value:0}%", new GUIStyle(_small) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold });
        }

        private void DrawFeed()
        {
            float y = 10f;
            for (int i = 0; i < Feed.Count; i++)
            {
                float age = Time.time - Feed[i].time;
                if (age > 12f) continue;
                Color old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(1.5f - age / 8f));
                GUI.Label(new Rect(12f, y, 420f, 40f), Feed[i].text, _small);
                GUI.color = old;
                y += 22f;
            }
        }

        private void DrawCrosshairAndPrompt(PlayerController me)
        {
            float cx = Screen.width / 2f, cy = Screen.height / 2f;
            Fill(new Rect(cx - 2, cy - 2, 4, 4), Color.white);

            LocalSlingshot s = me.Slingshot;
            if (s != null && s.Draw > 0f)
            {
                Fill(new Rect(cx - 50, cy + 18, 100, 6), new Color(0f, 0f, 0f, 0.5f));
                Fill(new Rect(cx - 50, cy + 18, 100 * s.Draw, 6), new Color(1f, 0.85f, 0.3f));
            }

            if (!string.IsNullOrEmpty(me.Prompt))
                GUI.Label(new Rect(cx - 320, cy + 40, 640, 60), me.Prompt, _center);
        }

        private void DrawHousePanel(GameState gs, PlayerController me)
        {
            int hi = me.HouseId.Value;
            Rect r = new Rect(12f, Screen.height - 150f, 330f, 138f);
            GUI.Box(r, "");
            GUILayout.BeginArea(new Rect(r.x + 10, r.y + 6, r.width - 20, r.height - 12));
            if (hi < 0)
            {
                GUILayout.Label("The street is full: you're spectating.", _small);
            }
            else
            {
                HouseState h = gs.Houses[hi];
                GUILayout.Label($"The {GameConfig.HouseNames[hi]} house  ·  family {h.Population}/{GameConfig.FamilyPerHouse}", _mid);
                GUILayout.Label($"Garage: Lawn Dart x{h.Stock1}  Suburbanite x{h.Stock2}  Megaton x{h.Stock3}", _small);
                GUILayout.Label($"Globe aimed at: {GameConfig.HouseNames[h.AimTarget]}{(h.AimJitter > 0 ? " (nudged off target!)" : "")}", _small);
                GUILayout.Label($"Hatch: {(h.HatchOpen ? "open" : h.HatchLatched ? "shut + latched" : "shut")}   Pellets: {(me.Slingshot != null ? me.Slingshot.Pellets : 0)}/{GameConfig.PouchSize}", _small);
                if (h.RitualTier != 0)
                    GUILayout.Label($"ARMED: {GameConfig.TierNames[h.RitualTier]}  {h.Remaining(NetClock.Now):0.0}s{(h.Paused ? "  (STEAM! paused)" : "")}", _mid);
            }
            GUILayout.EndArea();
        }

        private void DrawNeighborhood(GameState gs, PlayerController me)
        {
            Rect r = new Rect(Screen.width - 300f, 80f, 288f, 140f);
            GUI.Box(r, "");
            GUILayout.BeginArea(new Rect(r.x + 10, r.y + 6, r.width - 20, r.height - 12));
            GUILayout.Label("Sunnyvale Circle", _mid);
            double now = NetClock.Now;
            foreach (int i in GameConfig.ActiveHousesFor4)
            {
                HouseState h = gs.Houses[i];
                string who = h.OwnerClientId >= 0 ? h.OwnerName : "(empty)";
                string status = h.Flattened ? "CRATER" : h.RitualTier == 3 ? $"MEGATON {h.Remaining(now):0}s!" : h.RitualTier == 2 ? $"garage open {h.Remaining(now):0}s" : h.RitualTier == 1 ? "lawn dart" : "";
                Color old = GUI.color;
                GUI.color = Color.Lerp(GameConfig.HouseColors[i], Color.white, 0.3f);
                GUILayout.Label($"{GameConfig.HouseNames[i]}: {who}  ·  {h.Population}  {status}", _small);
                GUI.color = old;
            }
            GUILayout.EndArea();
        }

        private void DrawIncoming(GameState gs, PlayerController me)
        {
            double now = NetClock.Now;
            float y = Screen.height * 0.22f;
            for (int i = 0; i < gs.Missiles.Count; i++)
            {
                MissileState m = gs.Missiles[i];
                float left = Mathf.Max(0f, (float)(m.LaunchTime + m.Duration - now));
                bool mine = m.ToHouse == me.HouseId.Value;
                Color old = GUI.color;
                GUI.color = mine ? new Color(1f, 0.3f, 0.25f) : new Color(1f, 1f, 1f, 0.8f);
                string text = mine
                    ? $"INCOMING {GameConfig.TierNames[m.Tier].ToUpper()} from {GameConfig.HouseNames[m.FromHouse]}!  {left:0.0}s   (HP {m.Hp})"
                    : $"{GameConfig.TierNames[m.Tier]}: {GameConfig.HouseNames[m.FromHouse]} -> {GameConfig.HouseNames[m.ToHouse]}  {left:0}s";
                GUI.Label(new Rect(Screen.width / 2f - 320, y, 640, 28), text, mine ? new GUIStyle(_mid) { alignment = TextAnchor.MiddleCenter } : new GUIStyle(_small) { alignment = TextAnchor.MiddleCenter });
                GUI.color = old;
                y += mine ? 28f : 20f;
            }
        }

        private void DrawPopups()
        {
            Camera cam = PlayerController.Local != null ? PlayerController.Local.Cam : Camera.main;
            if (cam == null) return;
            for (int i = Popups.Count - 1; i >= 0; i--)
            {
                var p = Popups[i];
                if (Time.time > p.until) { Popups.RemoveAt(i); continue; }
                Vector3 sp = cam.WorldToScreenPoint(p.pos);
                if (sp.z <= 0f) continue;
                Color old = GUI.color;
                GUI.color = p.color;
                GUI.Label(new Rect(sp.x - 150, Screen.height - sp.y - 20, 300, 40), p.text, _big);
                GUI.color = old;
            }
        }

        private Rect DrawScoreboard(GameState gs, NetBootstrap boot)
        {
            float w = 460f, h = 280f;
            Rect r = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);
            GUI.Box(r, "");
            GUILayout.BeginArea(new Rect(r.x + 16, r.y + 10, w - 32, h - 20));
            string title = gs.Phase.Value == RoundPhase.Lobby ? "Welcome to Sunnyvale Circle"
                : gs.NuclearWinter.Value ? "NUCLEAR WINTER: everybody loses" : "Scoreboard";
            GUILayout.Label(title, _mid);

            int best = -1, bestScore = -1;
            foreach (int i in GameConfig.ActiveHousesFor4)
            {
                HouseState hs = gs.Houses[i];
                int score = gs.Score(i);
                if (hs.OwnerClientId >= 0 && score > bestScore) { best = i; bestScore = score; }
                string who = hs.OwnerClientId >= 0 ? hs.OwnerName : "(empty)";
                GUILayout.Label($"{GameConfig.HouseNames[i],-10} {who,-16}  family {hs.Population,2}   kills {hs.Kills,2}   score {score,3}", _small);
            }
            if (gs.Phase.Value == RoundPhase.RoundOver && !gs.NuclearWinter.Value && best >= 0)
                GUILayout.Label($"Winner: {gs.Houses[best].OwnerName} ({GameConfig.HouseNames[best]})!", _mid);

            GUILayout.FlexibleSpace();
            if (gs.Phase.Value != RoundPhase.Playing)
            {
                if (boot.IsHost)
                {
                    string label = gs.Phase.Value == RoundPhase.Lobby ? "Start round 1 (Enter)" : gs.Round.Value >= GameConfig.RoundsPerSession ? "Play again from round 1 (Enter)" : $"Start round {gs.Round.Value + 1} (Enter)";
                    if (GUILayout.Button(label, GUILayout.Height(32))) PlayerController.Local.CmdStartRound();
#if MA_STEAM
                    if (GUILayout.Button("Invite Steam friends", GUILayout.Height(26))) boot.InviteSteamFriends();
#endif
                }
                else GUILayout.Label("Waiting for the host to start the round...", _small);
                if (Cursor.lockState == CursorLockMode.Locked) GUILayout.Label("Press Esc to free the mouse.", _small);
            }
            GUILayout.EndArea();
            return r;
        }

        private Rect DrawPause(NetBootstrap boot)
        {
            float w = 320f, h = 150f;
            Rect r = new Rect((Screen.width - w) / 2f, Screen.height - h - 20f, w, h);
            GUI.Box(r, "Paused (click the game to resume)");
            GUILayout.BeginArea(new Rect(r.x + 14, r.y + 26, w - 28, h - 36));
            GUILayout.Label($"Mouse sensitivity: {Settings.MouseSensitivity:0.0}", _small);
            float s = GUILayout.HorizontalSlider(Settings.MouseSensitivity, 0.2f, 8f);
            if (!Mathf.Approximately(s, Settings.MouseSensitivity))
            {
                Settings.MouseSensitivity = s;
                PlayerPrefs.SetFloat("ma_sens", s);
            }
#if MA_STEAM
            if (boot.IsHost && GUILayout.Button("Invite Steam friends")) boot.InviteSteamFriends();
#endif
            if (GUILayout.Button("Quit to desktop")) Application.Quit();
            GUILayout.EndArea();
            return r;
        }

        private static void Fill(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}

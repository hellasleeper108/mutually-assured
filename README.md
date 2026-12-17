# Mutually Assured: first playable

A 1950s cul-de-sac where 4 friends build backyard missiles, lob them at each other's houses, and shoot them down with slingshots. This repo is the **first playable** from the design doc: a networked greybox of Sunnyvale Circle that tests one question: *is launching and dodging slow missiles with friends fun?*

Design doc: https://claude.ai/artifact/LFwJFViWhPTmBwtD3ag9QS

> **Heads up:** this code was written without running Unity, so expect a handful of compile fixes the first time you open it (most likely small FishNet or Vivox API name differences). Paste any red Console errors into the project thread and they'll get fixed.

## What's in Milestone 1

| Feature | Status |
|---|---|
| Greybox Sunnyvale Circle: 8 pastel houses, 4 diagonal ones condemned, clubhouse, hedges, alley | Built from code at scene start (`MapBuilder`) |
| 4 players over FishNet, host-authoritative peer hosting | Tugboat (LAN / IP) and Steam lobbies (FishySteamworks), switchable |
| Pre-built missiles in each garage: 3 Lawn Darts, 2 Suburbanites, 1 Megaton per round | `GameConfig` |
| Globe-crank aiming (neighbors can nudge your globe off target) | |
| Full Tier 1-3 rituals: fuse; garage door + strobe + pump + switch; roof + siren + spotlight + key + coolant valve + lever | Interruptions pause the countdown and vent steam |
| Deterministic arcs, 15 / 22 / 30 s flights, whistles | One synced launch record per missile; every client computes the arc |
| Favor-the-shooter slingshot: 12-pellet pouch, porch refill, swept 0.35 m casts, inflated hitboxes | Instant local CLANG, host trusts the hit |
| Wandering family (10 per house), dinner bell, Grandpa and the runaway kid need carrying, basement hatch (open / shut / latched) | Host-simulated, 5 Hz snapshots |
| Tackles: both players go down, carried relatives drop, the victim's ritual is interrupted | |
| Blast damage by distance, Megaton flattens the house and breaches unlatched basements, relative respawn costs 1 population | |
| Nuclear Winter meter with the 85% Doomsday Cap | |
| 8-minute rounds, 3-round sessions, scoreboard | |
| Vivox proximity voice | Behind the `MA_VIVOX` switch |

Out of scope (per the doc): scavenging, catalog and mailman, DEFCON, treaties, red phones, wiretaps, ghosts, HOA citations, campaigns, the Gazette and final art.

## Setup (Windows, about 20 minutes)

You need **Unity 6.7 LTS** (with Windows Build Support) and **Git for Windows** (Unity needs Git on the PATH to install FishNet).

The repo only holds our own files (`Assets/_Project`), so you start from Unity's URP template, which gives you a correctly configured render pipeline and input system, and then pull the repo into it.

1. **Create the project.** Unity Hub > New project > Unity 6.7 > **Universal 3D** template. Name it `mutually-assured`. Create.
2. **Install FishNet.** In Unity: Window > Package Manager > `+` > *Add package from git URL...* and paste:
   `https://github.com/FirstGearGames/FishNet.git?path=Assets/FishNet`
   Wait for it to finish. If Unity asks to update APIs, choose Yes. Then **close Unity**.
3. **Pull this repo into the project folder.** In Git Bash or PowerShell, inside the project folder:
   ```
   git init
   git remote add origin https://github.com/hellasleeper108/mutually-assured.git
   git fetch origin
   git checkout -t origin/main
   ```
   Your template files stay; this adds `Assets/_Project`, `README.md`, `.gitignore` and `steam_appid.txt`.
4. **Reopen the project** in Unity. Wait for scripts to compile. If the Console shows red errors, send them over.
5. **Run the setup menu:** top menu bar > **Mutually Assured > Set Up Project**. It creates the Greybox material, the `GameState` and `Player` network prefabs, and the scene `Assets/_Project/Scenes/Sunnyvale.unity`, and adds the scene to the build.
6. **Check FishNet sees the prefabs.** Open the Sunnyvale scene, select the (inactive) `NetworkManager` object, and make sure **Spawnable Prefabs** points at `DefaultPrefabObjects` and that it lists `GameState` and `Player`. If not: select `DefaultPrefabObjects` in the Project window and use its refresh/populate option, or use FishNet's *Refresh Default Prefabs* menu under Tools > Fish-Networking.
7. **Commit the project settings** so the repo becomes a complete project for next time:
   ```
   git add -A
   git commit -m "Add Unity project settings and packages"
   git push
   ```

## Playtesting

**Solo smoke test:** open `Sunnyvale.unity`, press Play, click **Host (LAN / IP)**, then press **Enter** to start round 1. Arm a missile at your workbench and launch it at an empty house.

**Several players on one PC:** File > Build Profiles > Windows > Build. Run the editor as host and one or more copies of the .exe clicking **Join** with `127.0.0.1`. (Unity's Multiplayer Play Mode package is another option for virtual players inside the editor.) The game runs in the background, so unfocused windows keep simulating.

**Friends on your network:** they Join your local IP. Allow the game through Windows Firewall when asked.

**Friends over the internet, by IP:** forward **UDP 7770** on your router to the host PC, and friends Join your public IP. Steam (below) avoids this.

### Steam lobbies (optional, recommended for remote friends)

1. Package Manager > `+` > *Add package from git URL*: `https://github.com/rlabrecque/Steamworks.NET.git?path=/com.rlabrecque.steamworks.net`
2. Download the latest **FishySteamworks** `.unitypackage` from https://github.com/FirstGearGames/FishySteamworks/releases and import it (Assets > Import Package > Custom Package).
3. Menu: **Mutually Assured > Toggle Steam lobbies (MA_STEAM)**.
4. `steam_appid.txt` (contains `480`, Valve's Spacewar test app) sits in the project root for the editor. **Copy it next to the built .exe** too.
5. Everyone needs Steam running and signed in. Host clicks **Host Steam lobby**, which opens the Steam invite overlay. Friends must already have the game open at the menu, then accept the invite from Steam chat or the friends list.

Until the game has its own Steam app id, friends will show as playing "Spacewar". That's expected.

### Vivox proximity voice (optional)

1. Edit > Project Settings > Services: link the project to a Unity Cloud project, then enable **Vivox** for it in the Unity Cloud dashboard.
2. Package Manager > Unity Registry: install **Vivox** (`com.unity.services.vivox`).
3. Menu: **Mutually Assured > Toggle Vivox voice (MA_VIVOX)**.

Everyone joins one positional channel named after the host's session code. Full volume within 3 m, silent past 40 m. Red phones and wiretaps come later.

## Controls

| Input | Action |
|---|---|
| WASD, mouse | Move, look |
| Shift / C / Space | Sprint / crouch (hide behind hedges) / jump |
| E | Use what you're looking at. Hold E to pump fuel (Tier 2) or vent coolant (Tier 3) |
| 1 / 2 / 3 at your workbench | Arm a Lawn Dart / Suburbanite / Megaton |
| Hold and release left mouse | Slingshot (dotted arc shows the first part of the shot) |
| F | Tackle (lunge) |
| E on a family member | Pick up / put down. Drop them by your open hatch to stash them in the basement |
| Tab | Scoreboard |
| Enter (host, between rounds) | Start the next round |
| Esc | Free the mouse, sensitivity slider, quit |

### The rituals

- **Tier 1 Lawn Dart (5 s):** arm at the workbench, then E on the launch pad on your driveway to light the fuse. Run.
- **Tier 2 Suburbanite (15 s):** arming opens the garage door and starts the strobe. Hold E on the control panel (right wall) for 5 s to pump fuel. When the countdown hits zero, tap E on the panel to flip the switch.
- **Tier 3 Megaton (30 s):** arming retracts the garage roof, starts the air-raid siren and a spotlight. E on the red console to turn the key, then hold E on the yellow coolant valve **outside** the right garage wall for 5 s, then pull the lever when the countdown ends.
- **Interrupting:** any neighbor pressing E on your launch gear, or tackling you near your garage, pauses the countdown for 4 s and vents steam.
- **Aim:** E on your garage globe cycles the target house. Someone else cranking it knocks it off target until you re-crank.

### Surviving

- Ring your **dinner bell** and the family shuffles to the basement hatch. Grandpa is slow; the kid runs off and has to be carried.
- The basement protects against Tier 1 and 2. Against a **Megaton**, the hatch must be **shut and latched** (E twice) before impact or the basement is breached. Family left down there gets bored and wanders out after about 45 s, if the hatch is open.
- Missiles have HP 1 / 2 / 4. Shot-down Tier 1-2 are harmless. A shot-down Megaton still adds Winter and drops fallout where it bursts.
- Getting caught in a blast puts you back on your porch as the next relative, costing 1 population.

**Scoring:** 10 points per surviving family member. Any Megaton landing at 85% Winter or above triggers Nuclear Winter: everyone scores zero.

**Success test (from the doc):** 4 friends play 3 rounds back to back, at least one Megaton dogpile happens, and someone asks to play again unprompted.

## Tuning

Every number (ritual times, flight times, HP, blast radii, kill caps, Winter amounts, stock, speeds, basement boredom timer) lives in `Assets/_Project/Scripts/Core/GameConfig.cs`.

## How it's built

```
Assets/_Project/
  Scripts/Core/      GameConfig, NetClock (shared clock from FishNet ticks), MissileMath, InputShim, Greybox, Sfx
  Scripts/Map/       MapBuilder (procedural greybox map), HouseRig (per-house visuals), Interactable
  Scripts/Gameplay/  GameState (host-authoritative rules), FamilySystem, PlayerController, LocalSlingshot, MissileRenderer
  Scripts/Net/       NetBootstrap (transport choice, spawning), SteamLobby (MA_STEAM), VoiceChat (MA_VIVOX)
  Scripts/UI/        Hud (IMGUI), Fx (explosions, KAPOW, craters)
  Editor/            ProjectSetup (the Mutually Assured menu)
```

- **One host-owned `GameState`** holds houses, missiles, Winter and the round in FishNet `SyncList`/`SyncVar`s. Players send small ServerRpcs (press, hold, arm, tackle, pellet hit); the host validates and applies them.
- **Missiles are never physics objects on the network.** Each is one record (start, target, arc height, duration, launch time, HP). Every client computes its position from the shared `NetClock`, so arcs are smooth at any frame rate and easy to lead.
- **Slingshot hits favor the shooter:** the shooter's client sweeps each pellet against the analytic missile positions and tells the host, which only sanity-checks range.
- **Movement is client-authoritative** through `NetworkTransform`. Fine for friends; revisit if anyone cheats.
- **Sounds are synthesized** at startup and visuals are primitives, so there are no art assets yet.

using UnityEngine;

namespace MutuallyAssured
{
    /// <summary>
    /// Builds the greybox Sunnyvale Circle from primitives at scene start, identically on every
    /// machine: 8 pastel houses round a cul-de-sac, center island with the HOA clubhouse,
    /// fenced backyards, the utility alley and a ring of perimeter trees.
    /// With 4 players the cardinal houses (0, 2, 4, 6) are active and the diagonals are condemned.
    /// No scene authoring is needed; swap pieces for real art later.
    /// </summary>
    public class MapBuilder : MonoBehaviour
    {
        public static MapBuilder Instance { get; private set; }
        public HouseRig[] Houses { get; private set; }
        public Camera OverviewCamera { get; private set; }

        private static readonly Color Grass = new Color(0.47f, 0.66f, 0.36f);
        private static readonly Color Asphalt = new Color(0.30f, 0.30f, 0.32f);
        private static readonly Color Concrete = new Color(0.72f, 0.71f, 0.68f);
        private static readonly Color Dirt = new Color(0.52f, 0.42f, 0.30f);
        private static readonly Color Hedge = new Color(0.25f, 0.45f, 0.22f);
        private static readonly Color RedPaint = new Color(0.85f, 0.15f, 0.12f);
        private static readonly Color Chrome = new Color(0.8f, 0.82f, 0.85f);

        private void Awake()
        {
            Instance = this;
            Build();
        }

        private void Update()
        {
            if (OverviewCamera != null && OverviewCamera.enabled)
            {
                float a = Time.time * 0.05f;
                OverviewCamera.transform.position = new Vector3(Mathf.Sin(a) * 70f, 45f, Mathf.Cos(a) * 70f);
                OverviewCamera.transform.LookAt(Vector3.zero);
            }
        }

        public static bool IsActiveHouse(int i) => System.Array.IndexOf(GameConfig.ActiveHousesFor4, i) >= 0;

        private void Build()
        {
            Transform root = transform;

            // Ground layers: alley dirt, grass, street ring, center island.
            Greybox.Box(root, "Ground", new Vector3(0f, -0.1f, 0f), new Vector3(240f, 0.2f, 240f), Grass);
            Greybox.Cyl(root, "UtilityAlley", new Vector3(0f, 0.005f, 0f), new Vector3(108f, 0.005f, 108f), Dirt, false);
            Greybox.Cyl(root, "Lawns", new Vector3(0f, 0.01f, 0f), new Vector3(97f, 0.005f, 97f), Grass, false);
            Greybox.Cyl(root, "Street", new Vector3(0f, 0.02f, 0f), new Vector3(48f, 0.005f, 48f), Asphalt, false);
            Greybox.Cyl(root, "CenterIsland", new Vector3(0f, 0.03f, 0f), new Vector3(26f, 0.01f, 26f), Grass, false);
            Greybox.Box(root, "SouthEntryRoad", new Vector3(0f, 0.02f, -50f), new Vector3(8f, 0.01f, 54f), Asphalt, false);

            BuildClubhouse(root);
            BuildTrees(root);

            Houses = new HouseRig[GameConfig.HouseCount];
            for (int i = 0; i < GameConfig.HouseCount; i++)
                Houses[i] = BuildHouse(root, i, !IsActiveHouse(i));

            if (FindAnyObjectByType<Light>() == null)
            {
                GameObject sun = new GameObject("Sun");
                Light l = sun.AddComponent<Light>();
                l.type = LightType.Directional;
                l.intensity = 1.2f;
                l.shadows = LightShadows.Soft;
                sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            }

            GameObject camGo = new GameObject("OverviewCamera");
            OverviewCamera = camGo.AddComponent<Camera>();
            OverviewCamera.clearFlags = CameraClearFlags.SolidColor;
            OverviewCamera.backgroundColor = new Color(0.62f, 0.80f, 0.92f);
            camGo.AddComponent<AudioListener>();
            RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.6f);
        }

        public void SetOverviewActive(bool on)
        {
            if (OverviewCamera == null) return;
            OverviewCamera.enabled = on;
            AudioListener al = OverviewCamera.GetComponent<AudioListener>();
            if (al != null) al.enabled = on;
        }

        private void BuildClubhouse(Transform root)
        {
            Transform club = new GameObject("HOA_Clubhouse").transform;
            club.SetParent(root, false);
            Greybox.Cyl(club, "Pavilion", new Vector3(0f, 1.75f, 0f), new Vector3(10f, 1.75f, 10f), new Color(0.95f, 0.93f, 0.88f));
            Greybox.Cyl(club, "Roof", new Vector3(0f, 3.7f, 0f), new Vector3(12f, 0.2f, 12f), new Color(0.85f, 0.35f, 0.3f));
            Greybox.Cyl(club, "Flagpole", new Vector3(3.5f, 4f, 3.5f), new Vector3(0.15f, 4f, 0.15f), Chrome);
            Greybox.Box(club, "Flag", new Vector3(4.3f, 7.3f, 3.5f), new Vector3(1.5f, 0.9f, 0.05f), RedPaint, false);
            Greybox.Cyl(club, "LoudspeakerTower", new Vector3(-3.5f, 3f, -3.5f), new Vector3(0.3f, 3f, 0.3f), Chrome);
        }

        private void BuildTrees(Transform root)
        {
            for (int i = 0; i < 36; i++)
            {
                float a = i * Mathf.PI * 2f / 36f + 0.05f;
                float r = 58f + (i % 3) * 3f;
                if (Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 180f)) < 6f) continue; // leave the south entry road clear
                Vector3 p = new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r);
                Transform t = new GameObject("Tree").transform;
                t.SetParent(root, false);
                t.localPosition = p;
                Greybox.Cyl(t, "Trunk", new Vector3(0f, 2f, 0f), new Vector3(0.7f, 2f, 0.7f), new Color(0.4f, 0.28f, 0.18f));
                Greybox.Ball(t, "Canopy", new Vector3(0f, 6.5f, 0f), 6f, Hedge, false);
            }
        }

        private HouseRig BuildHouse(Transform root, int index, bool condemned)
        {
            float angle = index * Mathf.PI * 2f / GameConfig.HouseCount;
            Vector3 pos = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * GameConfig.HouseRingRadius;

            GameObject go = new GameObject($"House_{index}_{GameConfig.HouseNames[index]}");
            go.transform.SetParent(root, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(-pos.normalized, Vector3.up); // +z faces the street
            Transform h = go.transform;

            HouseRig rig = go.AddComponent<HouseRig>();
            rig.Index = index;
            rig.Condemned = condemned;
            Color c = condemned ? new Color(0.55f, 0.53f, 0.5f) : GameConfig.HouseColors[index];
            rig.Color = c;

            rig.HouseBody = Greybox.Box(h, "Body", new Vector3(-3f, 2.5f, 0f), new Vector3(10f, 5f, 8f), c).transform;
            rig.HouseRoof = Greybox.Box(h, "Roof", new Vector3(-3f, 5.3f, 0f), new Vector3(11f, 0.6f, 9f), Greybox.Darken(c, 0.7f)).transform;

            // Mailbox with a big house number, and the driveway.
            Greybox.Cyl(h, "MailboxPost", new Vector3(-7f, 0.6f, 11f), new Vector3(0.12f, 0.6f, 0.12f), Chrome);
            Greybox.Box(h, "Mailbox", new Vector3(-7f, 1.3f, 11f), new Vector3(0.5f, 0.45f, 0.8f), Greybox.Darken(c, 0.85f));
            Greybox.Box(h, "Driveway", new Vector3(5f, 0.03f, 9f), new Vector3(5f, 0.02f, 10f), Concrete, false);

            BuildBackyard(h, c);

            if (condemned)
            {
                for (int b = 0; b < 3; b++)
                    Greybox.Box(h, "Boards", new Vector3(-3f + (b - 1) * 2.8f, 2.4f, 4.05f), new Vector3(2.2f, 0.3f, 0.08f), new Color(0.35f, 0.25f, 0.15f), false)
                        .transform.localRotation = Quaternion.Euler(0f, 0f, b % 2 == 0 ? 25f : -25f);
                Greybox.Cyl(h, "SignPost", new Vector3(0f, 0.9f, 10f), new Vector3(0.1f, 0.9f, 0.1f), new Color(0.35f, 0.25f, 0.15f));
                Greybox.Box(h, "ForSaleSign", new Vector3(0f, 1.8f, 10f), new Vector3(1.6f, 0.9f, 0.06f), RedPaint, false);
                // Basic anchors so code can still reference positions safely.
                rig.YardCenter = Anchor(h, "YardCenter", new Vector3(-3f, 0f, 8f));
                rig.BackyardCenter = Anchor(h, "BackyardCenter", new Vector3(-3f, 0f, -9f));
                rig.Porch = Anchor(h, "Porch", new Vector3(-3f, 0f, 6f));
                rig.GarageCenter = Anchor(h, "GarageCenter", new Vector3(5f, 0f, 0.5f));
                rig.LaunchPad = Anchor(h, "LaunchPad", new Vector3(5f, 0f, 9f));
                rig.BasementPoint = Anchor(h, "Basement", new Vector3(-3f, -3f, -7f));
                return rig;
            }

            BuildGarage(h, rig, index, c);
            BuildPorch(h, rig, index, c);
            BuildHatch(h, rig, index);

            rig.YardCenter = Anchor(h, "YardCenter", new Vector3(-3f, 0f, 8f));
            rig.BackyardCenter = Anchor(h, "BackyardCenter", new Vector3(-1f, 0f, -9.5f));
            rig.BasementPoint = Anchor(h, "Basement", new Vector3(-3f, -3f, -7f));

            rig.SirenSource = Sfx.Loop(rig.GarageCenter.gameObject, Sfx.Siren, 0.9f, 220f);
            rig.HissSource = Sfx.Loop(rig.LaunchPad.gameObject, Sfx.Hiss, 0.6f, 30f);

            rig.CacheRestPoses();
            return rig;
        }

        private void BuildGarage(Transform h, HouseRig rig, int index, Color c)
        {
            Color wall = Greybox.Darken(c, 0.9f);
            Greybox.Box(h, "GarageWallL", new Vector3(2.1f, 2f, 0.5f), new Vector3(0.2f, 4f, 7f), wall);
            // Right wall has a person-sized side door gap (z 1.0..2.4) so you can get in while the big door is shut.
            Greybox.Box(h, "GarageWallR_Back", new Vector3(7.9f, 2f, -1f), new Vector3(0.2f, 4f, 4f), wall);
            Greybox.Box(h, "GarageWallR_Front", new Vector3(7.9f, 2f, 3.2f), new Vector3(0.2f, 4f, 1.6f), wall);
            Greybox.Box(h, "GarageWallR_Lintel", new Vector3(7.9f, 3.25f, 1.7f), new Vector3(0.2f, 1.5f, 1.4f), wall);
            Greybox.Box(h, "GarageWallBack", new Vector3(5f, 2f, -3f), new Vector3(6f, 4f, 0.2f), wall);
            Greybox.Box(h, "GarageFloor", new Vector3(5f, 0.02f, 0.5f), new Vector3(5.6f, 0.02f, 7f), Concrete, false);
            rig.GarageRoof = Greybox.Box(h, "GarageRoof", new Vector3(5f, 4.1f, 0.5f), new Vector3(6.2f, 0.2f, 7.2f), Greybox.Darken(c, 0.7f)).transform;
            rig.GarageDoor = Greybox.Box(h, "GarageDoor", new Vector3(5f, 1.9f, 4.0f), new Vector3(5.6f, 3.8f, 0.15f), new Color(0.92f, 0.92f, 0.9f)).transform;
            rig.GarageCenter = Anchor(h, "GarageCenter", new Vector3(5f, 0f, 0.5f));

            rig.Workbench = MakeStation(h, index, Station.Workbench, PrimitiveType.Cube, new Vector3(5f, 0.5f, -2.4f), new Vector3(3f, 1f, 0.8f), new Color(0.55f, 0.4f, 0.25f));

            Greybox.Cyl(h, "GlobeStand", new Vector3(2.9f, 0.5f, -1.2f), new Vector3(0.3f, 0.5f, 0.3f), new Color(0.4f, 0.3f, 0.2f));
            rig.Globe = MakeStation(h, index, Station.Globe, PrimitiveType.Sphere, new Vector3(2.9f, 1.45f, -1.2f), Vector3.one * 0.9f, new Color(0.35f, 0.6f, 0.85f));
            Transform pivot = new GameObject("GlobePointerPivot").transform;
            pivot.SetParent(h, false);
            pivot.localPosition = new Vector3(2.9f, 1.45f, -1.2f);
            Greybox.Box(pivot, "Pointer", new Vector3(0f, 0f, 0.6f), new Vector3(0.08f, 0.08f, 0.5f), RedPaint, false);
            rig.GlobePointer = pivot;

            rig.ControlPanel = MakeStation(h, index, Station.ControlPanel, PrimitiveType.Cube, new Vector3(7.5f, 1.2f, -0.4f), new Vector3(0.5f, 1.2f, 1.1f), new Color(0.3f, 0.35f, 0.3f));
            rig.Lever = MakeStation(h, index, Station.Lever, PrimitiveType.Cube, new Vector3(7.4f, 1.0f, -2.3f), new Vector3(0.6f, 2f, 0.6f), RedPaint);
            rig.CoolantValve = MakeStation(h, index, Station.CoolantValve, PrimitiveType.Cylinder, new Vector3(8.35f, 1.2f, -1.6f), new Vector3(0.6f, 0.15f, 0.6f), new Color(0.95f, 0.8f, 0.1f));
            rig.CoolantValve.localRotation = Quaternion.Euler(0f, 0f, 90f);

            rig.LaunchPad = MakeStation(h, index, Station.LaunchPad, PrimitiveType.Cylinder, new Vector3(5f, 0.06f, 9f), new Vector3(2.6f, 0.06f, 2.6f), new Color(0.2f, 0.2f, 0.2f));

            // Ritual props
            GameObject strobe = Greybox.Cyl(h, "Strobe", new Vector3(5f, 4.45f, 3.6f), new Vector3(0.5f, 0.2f, 0.5f), new Color(1f, 0.75f, 0.1f), false, 3f);
            Light sl = new GameObject("StrobeLight").AddComponent<Light>();
            sl.transform.SetParent(strobe.transform, false);
            sl.transform.localRotation = Quaternion.Euler(10f, 0f, 0f);
            sl.type = LightType.Spot;
            sl.color = new Color(1f, 0.7f, 0.1f);
            sl.range = 25f;
            sl.spotAngle = 40f;
            sl.intensity = 6f;
            rig.Strobe = strobe;
            rig.StrobeLight = sl;
            strobe.SetActive(false);

            GameObject beam = Greybox.Cyl(h, "Spotlight", new Vector3(5f, 30f, 0.5f), new Vector3(1.2f, 26f, 1.2f), new Color(1f, 0.97f, 0.7f), false, 2.5f);
            beam.SetActive(false);
            rig.Spotlight = beam;

            GameObject steam = Greybox.Ball(h, "Steam", new Vector3(5f, 2.5f, 4.6f), 1.5f, new Color(0.95f, 0.95f, 0.95f), false, 0.8f);
            steam.SetActive(false);
            rig.SteamPuff = steam;

            rig.ArmedT1 = Greybox.Cyl(h, "ArmedLawnDart", new Vector3(5f, 0.6f, 9f), new Vector3(0.3f, 0.5f, 0.3f), RedPaint, false);
            rig.ArmedT2 = Greybox.Cyl(h, "ArmedSuburbanite", new Vector3(5f, 0.9f, 9f), new Vector3(0.6f, 0.8f, 0.6f), new Color(0.95f, 0.55f, 0.1f), false);
            rig.ArmedT3 = Greybox.Cyl(h, "ArmedMegaton", new Vector3(5f, 1.4f, 0.5f), new Vector3(1.2f, 1.3f, 1.2f), new Color(0.4f, 0.95f, 0.35f), false, 1.5f);
            rig.ArmedT1.SetActive(false);
            rig.ArmedT2.SetActive(false);
            rig.ArmedT3.SetActive(false);
        }

        private void BuildPorch(Transform h, HouseRig rig, int index, Color c)
        {
            Greybox.Box(h, "Porch", new Vector3(-3f, 0.2f, 5f), new Vector3(5f, 0.4f, 2f), Concrete);
            rig.Porch = Anchor(h, "PorchSpot", new Vector3(-3f, 0.5f, 6.5f));
            rig.AmmoBucket = MakeStation(h, index, Station.AmmoBucket, PrimitiveType.Cylinder, new Vector3(-5f, 0.75f, 5.3f), new Vector3(0.6f, 0.35f, 0.6f), new Color(0.6f, 0.6f, 0.65f));
            Greybox.Cyl(h, "BellPost", new Vector3(-0.8f, 1f, 5.6f), new Vector3(0.1f, 1f, 0.1f), Chrome);
            rig.DinnerBell = MakeStation(h, index, Station.DinnerBell, PrimitiveType.Sphere, new Vector3(-0.8f, 2.1f, 5.6f), Vector3.one * 0.45f, new Color(0.85f, 0.7f, 0.2f));
        }

        private void BuildHatch(Transform h, HouseRig rig, int index)
        {
            rig.Hatch = MakeStation(h, index, Station.Hatch, PrimitiveType.Cube, new Vector3(-3f, 0.12f, -7f), new Vector3(2.2f, 0.24f, 2.2f), new Color(0.3f, 0.3f, 0.3f));
            Transform pivot = new GameObject("HatchLidPivot").transform;
            pivot.SetParent(h, false);
            pivot.localPosition = new Vector3(-3f, 0.3f, -6f);
            Greybox.Box(pivot, "Lid", new Vector3(0f, 0f, -0.95f), new Vector3(1.9f, 0.1f, 1.9f), new Color(0.45f, 0.42f, 0.38f), false);
            rig.HatchLid = pivot;
            rig.LatchBar = Greybox.Box(h, "LatchBar", new Vector3(-3f, 0.42f, -7f), new Vector3(2.3f, 0.12f, 0.25f), RedPaint, false, 1f);
            rig.LatchBar.SetActive(false);
        }

        private void BuildBackyard(Transform h, Color c)
        {
            // Chest-high hedges: crouch to hide, stand to peek. Back gate gap opens onto the utility alley.
            Greybox.Box(h, "HedgeBackL", new Vector3(-6.5f, 0.55f, -14f), new Vector3(7f, 1.1f, 0.8f), Hedge);
            Greybox.Box(h, "HedgeBackR", new Vector3(5.5f, 0.55f, -14f), new Vector3(9f, 1.1f, 0.8f), Hedge);
            Greybox.Box(h, "HedgeSideL", new Vector3(-10f, 0.55f, -9f), new Vector3(0.8f, 1.1f, 10f), Hedge);
            Greybox.Box(h, "HedgeSideR", new Vector3(10f, 0.55f, -9f), new Vector3(0.8f, 1.1f, 10f), Hedge);
            Greybox.Box(h, "Shed", new Vector3(7f, 1.2f, -11.5f), new Vector3(2.5f, 2.4f, 2.5f), Greybox.Darken(c, 0.75f));
            Greybox.Cyl(h, "Grill", new Vector3(-7f, 0.5f, -10f), new Vector3(0.8f, 0.5f, 0.8f), new Color(0.15f, 0.15f, 0.15f));
        }

        private static Transform Anchor(Transform parent, string name, Vector3 localPos)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            return t;
        }

        private static Transform MakeStation(Transform parent, int house, Station kind, PrimitiveType type, Vector3 localPos, Vector3 size, Color color)
        {
            GameObject go = Greybox.Prim(type, parent, kind.ToString(), localPos, size, color, true, 0f);
            Interactable it = go.AddComponent<Interactable>();
            it.House = house;
            it.Kind = kind;
            return go.transform;
        }
    }
}

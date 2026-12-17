using UnityEngine;

namespace MutuallyAssured
{
    /// <summary>
    /// The greybox objects for one house, built by MapBuilder on every machine.
    /// ApplyState() makes the visuals follow the synced HouseState: garage door,
    /// retracting roof, strobe, siren, spotlight, steam, globe pointer, hatch.
    /// </summary>
    public class HouseRig : MonoBehaviour
    {
        public int Index;
        public bool Condemned;
        public Color Color;

        // Anchors (world positions read through transforms)
        public Transform Workbench, Globe, GlobePointer, LaunchPad, ControlPanel, CoolantValve, Lever, AmmoBucket, DinnerBell, Hatch, HatchLid;
        public Transform Porch, YardCenter, BackyardCenter, GarageCenter, BasementPoint;

        // Animated parts
        public Transform GarageDoor, GarageRoof, HouseBody, HouseRoof;
        public GameObject Strobe, Spotlight, SteamPuff, LatchBar;
        public GameObject ArmedT1, ArmedT2, ArmedT3;
        public Light StrobeLight;
        public AudioSource SirenSource, HissSource;

        private Vector3 _doorClosed, _roofClosed, _bodyScale, _bodyPos;
        private bool _flattenedApplied;

        public Vector3 StationPos(Station s)
        {
            Transform t = StationTransform(s);
            return t != null ? t.position : transform.position;
        }

        public Transform StationTransform(Station s)
        {
            switch (s)
            {
                case Station.Workbench: return Workbench;
                case Station.Globe: return Globe;
                case Station.LaunchPad: return LaunchPad;
                case Station.ControlPanel: return ControlPanel;
                case Station.CoolantValve: return CoolantValve;
                case Station.Lever: return Lever;
                case Station.AmmoBucket: return AmmoBucket;
                case Station.DinnerBell: return DinnerBell;
                case Station.Hatch: return Hatch;
                default: return null;
            }
        }

        /// <summary>Where a missile of this tier leaves from.</summary>
        public Vector3 LaunchPoint(int tier) => tier == 3 ? GarageCenter.position + Vector3.up * 3f : LaunchPad.position + Vector3.up * 1f;

        public void CacheRestPoses()
        {
            if (GarageDoor != null) _doorClosed = GarageDoor.localPosition;
            if (GarageRoof != null) _roofClosed = GarageRoof.localPosition;
            if (HouseBody != null) { _bodyScale = HouseBody.localScale; _bodyPos = HouseBody.localPosition; }
        }

        public void ApplyState(in HouseState s, double now, Vector3 aimPoint)
        {
            if (Condemned) return;

            bool doorOpen = s.RitualTier >= 2;
            bool roofOpen = s.RitualTier == 3;
            float k = 1f - Mathf.Exp(-Time.deltaTime * 3f);

            if (GarageDoor != null)
            {
                Vector3 target = doorOpen ? _doorClosed + new Vector3(0f, 3.6f, -0.6f) : _doorClosed;
                GarageDoor.localPosition = Vector3.Lerp(GarageDoor.localPosition, target, k);
            }
            if (GarageRoof != null)
            {
                Vector3 target = roofOpen ? _roofClosed + new Vector3(0f, 0f, -7.5f) : _roofClosed;
                GarageRoof.localPosition = Vector3.Lerp(GarageRoof.localPosition, target, k);
            }

            if (Strobe != null)
            {
                Strobe.SetActive(s.RitualTier == 2);
                if (s.RitualTier == 2) Strobe.transform.Rotate(0f, 540f * Time.deltaTime, 0f, Space.Self);
            }
            if (Spotlight != null) Spotlight.SetActive(s.RitualTier == 3);
            if (SirenSource != null)
            {
                bool siren = s.RitualTier == 3;
                if (siren && !SirenSource.isPlaying) SirenSource.Play();
                if (!siren && SirenSource.isPlaying) SirenSource.Stop();
            }

            bool steaming = s.Paused;
            if (SteamPuff != null)
            {
                SteamPuff.SetActive(steaming);
                if (steaming) SteamPuff.transform.localScale = Vector3.one * (1.5f + Mathf.PingPong(Time.time * 3f, 1f));
            }
            if (HissSource != null)
            {
                bool hiss = steaming || (s.RitualTier == 1 && (s.Steps & Step.FuseLit) != 0);
                if (hiss && !HissSource.isPlaying) HissSource.Play();
                if (!hiss && HissSource.isPlaying) HissSource.Stop();
            }

            if (ArmedT1 != null) ArmedT1.SetActive(s.RitualTier == 1);
            if (ArmedT2 != null) ArmedT2.SetActive(s.RitualTier == 2);
            if (ArmedT3 != null) ArmedT3.SetActive(s.RitualTier == 3);

            if (GlobePointer != null)
            {
                Vector3 dir = aimPoint - Globe.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f)
                {
                    Quaternion want = Quaternion.LookRotation(dir.normalized, Vector3.up);
                    GlobePointer.rotation = Quaternion.Slerp(GlobePointer.rotation, want, k * 2f);
                }
            }

            if (HatchLid != null)
            {
                Quaternion want = s.HatchOpen ? Quaternion.Euler(110f, 0f, 0f) : Quaternion.identity;
                HatchLid.localRotation = Quaternion.Slerp(HatchLid.localRotation, want, k * 2f);
            }
            if (LatchBar != null) LatchBar.SetActive(!s.HatchOpen && s.HatchLatched);

            if (s.Flattened != _flattenedApplied)
            {
                _flattenedApplied = s.Flattened;
                if (HouseBody != null)
                {
                    HouseBody.localScale = s.Flattened ? new Vector3(_bodyScale.x, 0.6f, _bodyScale.z) : _bodyScale;
                    HouseBody.localPosition = s.Flattened ? new Vector3(_bodyPos.x, 0.3f, _bodyPos.z) : _bodyPos;
                    Greybox.Recolor(HouseBody.gameObject, s.Flattened ? new Color(0.2f, 0.18f, 0.16f) : Color);
                }
                if (HouseRoof != null) HouseRoof.gameObject.SetActive(!s.Flattened);
            }
        }
    }
}

using System.IO;
using FishNet.Component.Transforming;
using FishNet.Managing;
using FishNet.Managing.Transporting;
using FishNet.Object;
using FishNet.Transporting.Tugboat;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace MutuallyAssured.EditorTools
{
    /// <summary>
    /// One-click project setup, so nothing has to be hand-built in the editor:
    /// Mutually Assured > Set Up Project creates the Greybox material, the GameState and Player
    /// network prefabs, and the Sunnyvale scene (map builder, bootstrap, inactive NetworkManager
    /// with Tugboat), and adds the scene to the build. Safe to run again: it rebuilds everything.
    /// </summary>
    public static class ProjectSetup
    {
        private const string Root = "Assets/_Project";
        private const string PrefabDir = Root + "/Prefabs";
        private const string SceneDir = Root + "/Scenes";
        private const string ResourcesDir = Root + "/Resources";
        private const string ScenePath = SceneDir + "/Sunnyvale.unity";

        [MenuItem("Mutually Assured/Set Up Project", priority = 0)]
        public static void SetUp()
        {
            Directory.CreateDirectory(PrefabDir);
            Directory.CreateDirectory(SceneDir);
            Directory.CreateDirectory(ResourcesDir);
            AssetDatabase.Refresh();

            if (GraphicsSettings.defaultRenderPipeline == null)
                Debug.LogWarning("[Setup] No render pipeline asset is assigned. This project expects the Universal 3D (URP) template; see README. Falling back to the Built-in Standard shader for greybox.");

            CreateGreyboxMaterial();
            NetworkObject gameState = CreatePrefab("GameState", go =>
            {
                go.AddComponent<NetworkObject>();
                go.AddComponent<GameState>();
                go.AddComponent<FamilySystem>();
            });
            NetworkObject player = CreatePrefab("Player", go =>
            {
                CharacterController cc = go.AddComponent<CharacterController>();
                cc.height = 1.8f;
                cc.radius = 0.35f;
                cc.center = new Vector3(0f, 0.9f, 0f);
                go.AddComponent<NetworkObject>();
                NetworkTransform nt = go.AddComponent<NetworkTransform>();
                SetBool(nt, "_clientAuthoritative", true);
                go.AddComponent<PlayerController>();
            });

            // Ask FishNet to rebuild its spawnable prefab list now that the prefabs exist (no-op if the menu moved).
            EditorApplication.ExecuteMenuItem("Tools/Fish-Networking/Refresh Default Prefabs");

            CreateScene(gameState, player);

            PlayerSettings.runInBackground = true;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.productName = "Mutually Assured";

            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] Done. Open Assets/_Project/Scenes/Sunnyvale.unity and press Play, or build with File > Build Profiles.");
            EditorUtility.DisplayDialog("Mutually Assured", "Setup complete.\n\nScene: Assets/_Project/Scenes/Sunnyvale.unity\n\nCheck the NetworkManager's Spawnable Prefabs includes GameState and Player (see README).", "OK");
        }

        [MenuItem("Mutually Assured/Toggle Steam lobbies (MA_STEAM)", priority = 20)]
        public static void ToggleSteam() => ToggleDefine("MA_STEAM");

        [MenuItem("Mutually Assured/Toggle Vivox voice (MA_VIVOX)", priority = 21)]
        public static void ToggleVivox() => ToggleDefine("MA_VIVOX");

        private static void ToggleDefine(string symbol)
        {
            NamedBuildTarget target = NamedBuildTarget.Standalone;
            string defines = PlayerSettings.GetScriptingDefineSymbols(target);
            var list = new System.Collections.Generic.List<string>(defines.Split(new[] { ';' }, System.StringSplitOptions.RemoveEmptyEntries));
            bool on = list.Remove(symbol);
            if (!on) list.Add(symbol);
            PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", list));
            Debug.Log($"[Setup] {symbol} is now {(on ? "OFF" : "ON")} for Standalone builds and the editor.");
        }

        private static void CreateGreyboxMaterial()
        {
            string path = ResourcesDir + "/Greybox.mat";
            bool urp = GraphicsSettings.defaultRenderPipeline != null;
            Shader shader = Shader.Find(urp ? "Universal Render Pipeline/Lit" : "Standard");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                existing.shader = shader;
                EditorUtility.SetDirty(existing);
                return;
            }
            Material m = new Material(shader) { name = "Greybox", color = Color.white };
            AssetDatabase.CreateAsset(m, path);
        }

        private static NetworkObject CreatePrefab(string name, System.Action<GameObject> build)
        {
            string path = $"{PrefabDir}/{name}.prefab";
            GameObject go = new GameObject(name);
            build(go);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab.GetComponent<NetworkObject>();
        }

        private static void CreateScene(NetworkObject gameState, NetworkObject player)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject sun = new GameObject("Sun");
            Light l = sun.AddComponent<Light>();
            l.type = LightType.Directional;
            l.intensity = 1.3f;
            l.shadows = LightShadows.Soft;
            l.color = new Color(1f, 0.96f, 0.88f);
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            new GameObject("Sunnyvale Circle").AddComponent<MapBuilder>();

            // NetworkManager starts inactive: NetBootstrap picks the transport, then activates it.
            GameObject nmGo = new GameObject("NetworkManager");
            nmGo.SetActive(false);
            nmGo.AddComponent<Tugboat>();
            nmGo.AddComponent<NetworkManager>();
            TransportManager tm = nmGo.GetComponent<TransportManager>();
            if (tm == null) tm = nmGo.AddComponent<TransportManager>();
            AssignSpawnablePrefabs(nmGo.GetComponent<NetworkManager>());

            GameObject bootGo = new GameObject("Bootstrap");
            NetBootstrap boot = bootGo.AddComponent<NetBootstrap>();
            boot.NetworkManagerObject = nmGo;
            boot.GameStatePrefab = gameState;
            boot.PlayerPrefab = player;
            bootGo.AddComponent<Hud>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Selection.activeGameObject = nmGo;
        }

        /// <summary>Point the NetworkManager at FishNet's auto-populated DefaultPrefabObjects asset.</summary>
        private static void AssignSpawnablePrefabs(NetworkManager nm)
        {
            string[] guids = AssetDatabase.FindAssets("t:DefaultPrefabObjects");
            if (guids.Length == 0)
            {
                Debug.LogWarning("[Setup] Couldn't find FishNet's DefaultPrefabObjects asset. Select the NetworkManager and assign Spawnable Prefabs by hand (see README).");
                return;
            }
            Object asset = AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(guids[0]));
            SerializedObject so = new SerializedObject(nm);
            SerializedProperty p = so.FindProperty("_spawnablePrefabs");
            if (p == null) return;
            p.objectReferenceValue = asset;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetBool(Object target, string field, bool value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            if (p == null) return;
            p.boolValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}

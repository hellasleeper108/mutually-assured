using UnityEditor;
using UnityEditor.SceneManagement;

namespace MutuallyAssured.EditorTools
{
    /// <summary>
    /// Pressing Play from any open scene starts the game in Sunnyvale, and Play Mode always reloads
    /// the script domain so static state (material cache, player lists, clocks) starts fresh each run.
    /// </summary>
    [InitializeOnLoad]
    public static class PlaySunnyvale
    {
        private const string ScenePath = "Assets/_Project/Scenes/Sunnyvale.unity";

        static PlaySunnyvale()
        {
            EditorApplication.delayCall += Apply;
        }

        private static void Apply()
        {
            SceneAsset scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            if (scene != null) EditorSceneManager.playModeStartScene = scene;

            if (EditorSettings.enterPlayModeOptionsEnabled)
                EditorSettings.enterPlayModeOptionsEnabled = false;
        }
    }
}

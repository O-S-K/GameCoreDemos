#if UNITY_EDITOR
using System.IO;
using GameCore.Editor.Dashboard;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GameCore.Demos.Editor
{
    /// <summary>
    /// Example game-specific tab registered automatically in GameCore Studio Hub.
    /// Shows how any game project adds custom designer/QA workflows without modifying framework packages.
    /// </summary>
    public sealed class DemoGameDashboardTab : IGameCoreDashboardTab
    {
        public string Id => "game.demos";
        public string Title => "GameCore Demos";
        public GameCoreDashboardCategory Category => GameCoreDashboardCategory.Game;
        public int Order => 0;
        public string BadgeText => "GAME";

        public void OnEnable() { }
        public void OnDisable() { }
        public void OnInspectorUpdate() { }

        public void OnGUI()
        {
            GameCoreDashboardStyles.BeginCard(
                "Quick Demo Scene Switcher",
                "Open any of the 3 reference demos built on GameCoreFramework + Security + Debug + UIAnimation.");

            EditorGUILayout.BeginHorizontal();
            DrawOpenSceneButton("Demo 1: FPS Arena", "Assets/Scenes/Demo1_FPSArena.unity");
            DrawOpenSceneButton("Demo 2: Survivor.io", "Assets/Scenes/Demo2_SurvivorIO.unity");
            DrawOpenSceneButton("Demo 3: Match-3 Puzzle", "Assets/Scenes/Demo3_MatchPuzzle.unity");
            EditorGUILayout.EndHorizontal();

            GameCoreDashboardStyles.EndCard();

            GameCoreDashboardStyles.BeginCard(
                "Project Shortcuts",
                "Quick access to Builds output and local persistent save data.");

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Reveal Builds Folder", GUILayout.Height(26f)))
            {
                string builds = Path.GetFullPath("Builds");
                if (!Directory.Exists(builds)) Directory.CreateDirectory(builds);
                EditorUtility.RevealInFinder(builds);
            }
            if (GUILayout.Button("Reveal Persistent Data (Saves)", GUILayout.Height(26f)))
            {
                EditorUtility.RevealInFinder(Application.persistentDataPath);
            }
            EditorGUILayout.EndHorizontal();

            GameCoreDashboardStyles.EndCard();
        }

        private static void DrawOpenSceneButton(string label, string scenePath)
        {
            bool exists = File.Exists(scenePath);
            using (new EditorGUI.DisabledScope(!exists))
            {
                if (GUILayout.Button(label, GUILayout.Height(28f)))
                {
                    if (!Application.isPlaying && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                        EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                }
            }
        }
    }
}
#endif

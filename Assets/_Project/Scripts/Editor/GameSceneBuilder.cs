using Endless.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Endless.EditorTools
{
    /// <summary>
    /// Creates the game root (the 3D neon play space) used by the intro scene, and a
    /// stand-alone test scene that starts the game directly without the room intro.
    /// </summary>
    public static class GameSceneBuilder
    {
        const string TestScenePath = "Assets/_Project/Scenes/GameTest.unity";
        const string MaterialPath = "Assets/_Project/Materials/Game/Neon.mat";
        const string BgmPath = "Assets/_Project/Audio/BGM.mp3";
        /// <summary>Far below the room so the room never shows in the game camera.</summary>
        static readonly Vector3 GameOrigin = new Vector3(0f, -300f, 0f);

        public static EndlessGame BuildGameRoot(bool playOnStart)
        {
            var go = new GameObject("Endless Game");
            go.transform.position = GameOrigin;
            var game = go.AddComponent<EndlessGame>();
            var so = new SerializedObject(game);
            so.FindProperty("neonMaterial").objectReferenceValue = NeonMaterial();
            so.FindProperty("playOnStart").boolValue = playOnStart;
            so.FindProperty("bgm").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(BgmPath);
            so.ApplyModifiedPropertiesWithoutUndo();
            return game;
        }

        [MenuItem("Endless/Build Game Test Scene")]
        public static void BuildTestScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;
            RenderSettings.skybox = null;
            new GameObject("Audio Listener").AddComponent<AudioListener>();
            BuildGameRoot(true);
            EditorSceneManager.SaveScene(scene, TestScenePath);
            Debug.Log("[GameSceneBuilder] Built " + TestScenePath);
        }

        static Material NeonMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat != null) return mat;
            var dir = System.IO.Path.GetDirectoryName(MaterialPath).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(dir))
                AssetDatabase.CreateFolder("Assets/_Project/Materials", "Game");
            mat = new Material(Shader.Find("Endless/Neon"));
            AssetDatabase.CreateAsset(mat, MaterialPath);
            return mat;
        }
    }
}

using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PsyCurio.ExposureLab.EditorTools
{
    /// <summary>
    /// Generates Assets/ExposureLab/Scenes/ShopScene_ExposureLab.unity: one "ExposureLab" object
    /// with the ExposureModule and its settings (queue spots, customer outfits). The shop itself
    /// is not copied; the module loads the core ShopScene on Play, so the two scenes cannot drift
    /// apart. Tools > PsyCurio > Exposure Lab > Build Lab Scene, or in batch mode:
    /// -executeMethod PsyCurio.ExposureLab.EditorTools.ExposureLabInstaller.Build
    /// Idempotent: objects are found by name and set to absolute values.
    /// </summary>
    public static class ExposureLabInstaller
    {
        public const string LabScenePath = "Assets/ExposureLab/Scenes/ShopScene_ExposureLab.unity";
        public const string OutfitFolder = "Assets/ExposureLab/Art/Characters";
        public const string RulesPath = "Assets/ExposureLab/Settings/ExposureRules.asset";
        private const string RootName = "ExposureLab";

        [MenuItem("Tools/PsyCurio/Exposure Lab/Build Lab Scene")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Directory.CreateDirectory(Path.GetDirectoryName(LabScenePath));
            var scene = File.Exists(LabScenePath)
                ? EditorSceneManager.OpenScene(LabScenePath, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject root = null;
            foreach (GameObject go in scene.GetRootGameObjects())
                if (go.name == RootName) root = go;
            if (root == null) root = new GameObject(RootName);
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.transform.localScale = Vector3.one;
            if (!root.TryGetComponent(out ExposureModule module)) module = root.AddComponent<ExposureModule>();

            var so = new SerializedObject(module);
            SerializedProperty spots = so.FindProperty("queueSpots");
            spots.arraySize = ExposureModule.DefaultQueueSpots.Length;
            for (int i = 0; i < spots.arraySize; i++)
                spots.GetArrayElementAtIndex(i).vector3Value = ExposureModule.DefaultQueueSpots[i];
            so.FindProperty("queueFacePoint").vector3Value = ExposureModule.DefaultQueueFacePoint;
            Texture2D[] outfits = LoadOutfits();
            SerializedProperty prop = so.FindProperty("customerOutfits");
            prop.arraySize = outfits.Length;
            for (int i = 0; i < outfits.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = outfits[i];
            so.FindProperty("rules").objectReferenceValue = LoadOrCreateRules();
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, LabScenePath);
            AddToBuildSettings();
            Debug.Log("[ExposureLab] Lab scene saved: " + LabScenePath);
        }

        /// <summary>Lists the lab scene in Build Settings right after the core ShopScene, which stays
        /// scene 0 (the APK starts the core task). Unchanged if it is already there.</summary>
        public static void AddToBuildSettings()
        {
            const string core = "Assets/Scenes/ShopScene.unity";
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != LabScenePath).ToList();
            int coreIndex = scenes.FindIndex(s => s.path == core);
            if (coreIndex < 0) { scenes.Insert(0, new EditorBuildSettingsScene(core, true)); coreIndex = 0; }
            scenes.Insert(coreIndex + 1, new EditorBuildSettingsScene(LabScenePath, true));
            if (scenes.Select(s => s.path).SequenceEqual(EditorBuildSettings.scenes.Select(s => s.path)) &&
                EditorBuildSettings.scenes.All(s => s.enabled)) return;
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
        }

        /// <summary>The rules asset; created with the placeholder defaults if missing, never overwritten,
        /// so a therapist's own values survive a rebuild.</summary>
        public static ExposureRules LoadOrCreateRules()
        {
            var rules = AssetDatabase.LoadAssetAtPath<ExposureRules>(RulesPath);
            if (rules != null) return rules;
            Directory.CreateDirectory(Path.GetDirectoryName(RulesPath));
            rules = ScriptableObject.CreateInstance<ExposureRules>();
            AssetDatabase.CreateAsset(rules, RulesPath);
            AssetDatabase.SaveAssets();
            return rules;
        }

        /// <summary>Outfit textures from Tools/characters/make_outfits.py, imported as 1024 px colour maps.</summary>
        public static Texture2D[] LoadOutfits()
        {
            var outfits = new Texture2D[3];
            for (int i = 0; i < outfits.Length; i++)
            {
                string path = $"{OutfitFolder}/customer_outfit_{i + 1}.png";
                if (AssetImporter.GetAtPath(path) is TextureImporter ti &&
                    (ti.maxTextureSize != 1024 || !ti.sRGBTexture || ti.textureShape != TextureImporterShape.Texture2D))
                {
                    ti.textureType = TextureImporterType.Default;
                    ti.textureShape = TextureImporterShape.Texture2D;
                    ti.sRGBTexture = true;
                    ti.maxTextureSize = 1024;
                    ti.mipmapEnabled = true;
                    ti.SaveAndReimport();
                }
                outfits[i] = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (outfits[i] == null) Debug.LogWarning("[ExposureLab] Missing " + path);
            }
            return outfits;
        }
    }
}

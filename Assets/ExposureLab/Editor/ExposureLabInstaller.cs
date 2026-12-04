using System.IO;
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
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, LabScenePath);
            Debug.Log("[ExposureLab] Lab scene saved: " + LabScenePath);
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

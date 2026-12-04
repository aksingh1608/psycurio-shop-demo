using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PsyCurio.ExposureLab.EditorTools
{
    /// <summary>
    /// Generates Assets/ExposureLab/Scenes/ShopScene_ExposureLab.unity: one "ExposureLab" object
    /// with the ExposureModule. The shop itself
    /// is not copied; the module loads the core ShopScene on Play, so the two scenes cannot drift
    /// apart. Tools > PsyCurio > Exposure Lab > Build Lab Scene, or in batch mode:
    /// -executeMethod PsyCurio.ExposureLab.EditorTools.ExposureLabInstaller.Build
    /// Idempotent: objects are found by name and set to absolute values.
    /// </summary>
    public static class ExposureLabInstaller
    {
        public const string LabScenePath = "Assets/ExposureLab/Scenes/ShopScene_ExposureLab.unity";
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

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, LabScenePath);
            Debug.Log("[ExposureLab] Lab scene saved: " + LabScenePath);
        }
    }
}

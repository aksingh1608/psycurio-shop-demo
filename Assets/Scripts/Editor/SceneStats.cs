using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Rough performance numbers for a scene, for the README: triangles, renderers and draw-call
/// estimates, and texture memory estimated for Android (ASTC 6x6, about 3.56 bits per pixel,
/// plus a third for mipmaps). Tools > PsyCurio > Log Scene Stats, or in batch mode:
/// -executeMethod SceneStats.Batch [-statsScene Assets/Scenes/Other.unity]
/// </summary>
public static class SceneStats
{
    [MenuItem("Tools/PsyCurio/Log Scene Stats")]
    public static void LogActive() => Log(EditorSceneManager.GetActiveScene().path);

    public static void Batch()
    {
        string[] args = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(args, "-statsScene");
        string path = i >= 0 && i + 1 < args.Length ? args[i + 1] : "Assets/Scenes/ShopScene.unity";
        EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        Log(path);
    }

    private static void Log(string path)
    {
        long tris = 0, characterTris = 0;
        int renderers = 0, submeshes = 0, staticSubmeshes = 0;
        var materials = new HashSet<Material>();
        var staticMaterials = new HashSet<Material>();
        var textures = new HashSet<Texture>();

        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
            Mesh mesh = r switch
            {
                SkinnedMeshRenderer s => s.sharedMesh,
                MeshRenderer => r.TryGetComponent(out MeshFilter mf) ? mf.sharedMesh : null,
                _ => null,
            };
            if (mesh == null) continue; // TMP and UI meshes are generated at runtime
            renderers++;
            long t = 0;
            for (int s = 0; s < mesh.subMeshCount; s++) t += mesh.GetIndexCount(s) / 3;
            tris += t;
            if (r is SkinnedMeshRenderer) characterTris += t;

            bool isStatic = GameObjectUtility.AreStaticEditorFlagsSet(r.gameObject, StaticEditorFlags.BatchingStatic);
            foreach (Material m in r.sharedMaterials)
            {
                if (m == null) continue;
                submeshes++;
                materials.Add(m);
                if (isStatic) { staticSubmeshes++; staticMaterials.Add(m); }
                foreach (string prop in m.GetTexturePropertyNames())
                    if (m.GetTexture(prop) is Texture tex && m.HasProperty(prop)) textures.Add(tex);
            }
        }
        foreach (LightmapData lm in LightmapSettings.lightmaps)
            if (lm.lightmapColor != null) textures.Add(lm.lightmapColor);
        foreach (ReflectionProbe p in Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None))
            if (p.bakedTexture != null) textures.Add(p.bakedTexture);

        // Static batching merges static submeshes per material; the rest is one draw each.
        int drawEstimate = staticMaterials.Count + (submeshes - staticSubmeshes);
        double texBytes = textures.Sum(EstimatedAndroidBytes);

        Debug.Log($"[SceneStats] {path}\n" +
                  $"  triangles in scene: {tris:N0} (characters {characterTris:N0})\n" +
                  $"  renderers: {renderers}, submesh draws before batching: {submeshes}, " +
                  $"after static batching (estimate): {drawEstimate}\n" +
                  $"  materials: {materials.Count}, textures: {textures.Count}, " +
                  $"texture memory (Android ASTC 6x6 estimate): {texBytes / (1024 * 1024):F1} MB");
    }

    private static double EstimatedAndroidBytes(Texture tex)
    {
        double pixels = (double)tex.width * tex.height * (tex is Cubemap ? 6 : 1);
        const double bitsPerPixel = 128.0 / 36.0; // ASTC 6x6
        return pixels * bitsPerPixel / 8.0 * (tex.mipmapCount > 1 ? 4.0 / 3.0 : 1.0);
    }
}

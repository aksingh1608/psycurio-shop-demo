using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Step 6: indoor lighting for a mobile standalone headset. Six baked rectangle lights under
/// the LED panels carry the room; a weak, steep realtime directional light remains only so the
/// characters and moving products get soft shadows. Static decoration is lightmapped (large
/// surfaces) or probe-lit (small props); clickable items, the register and the characters stay
/// dynamic and use the light probe grid. One box-projected reflection probe, trilight ambient,
/// SSAO (cheap settings on the mobile renderer), subtle bloom and vignette, ACES tonemapping.
/// Baking is a separate entry (<see cref="BakeBatch"/>) so Apply stays fast and idempotent.
/// </summary>
public static partial class VisualPass
{
    private const string LightingSettingsPath = "Assets/Scenes/ShopScene_Lighting.lighting";
    private const float AreaIntensity = 26f;
    /// <summary>Cool white like supermarket LED panels (about 6000 K).</summary>
    private const float LightKelvin = 6000f;
    private static Color LightColor => Mathf.CorrelatedColorTemperatureToRGB(LightKelvin);

    [MenuItem("Tools/PsyCurio/Apply Visual Pass and Bake Lighting")]
    public static void ApplyAndBake()
    {
        Apply();
        var scene = EditorSceneManager.GetActiveScene();
        bool ok = Lightmapping.Bake();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"[VisualPass] Bake {(ok ? "finished" : "FAILED")}: {LightmapSettings.lightmaps.Length} lightmap(s).");
    }

    /// <summary>Batch entry: apply, bake, render the preview PNGs.</summary>
    public static void BakeBatch()
    {
        ApplyAndBake();
        PreviewCapture.Capture();
    }

    static partial void IndoorLighting()
    {
        Transform lights = FindOrCreateChild(FindOrCreateChild(Root(), "Room"), "Lights");
        lights.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

        // Ceiling area lights, baked (URP area lights are bake-only).
        for (int i = 0; i < LedPanels.Length; i++)
        {
            Transform t = FindOrCreateChild(lights, $"AreaLight_{i}");
            t.SetPositionAndRotation(new Vector3(LedPanels[i].x, CeilingY - 0.04f, LedPanels[i].y), Quaternion.Euler(90, 0, 0));
            if (!t.TryGetComponent(out Light l)) l = t.gameObject.AddComponent<Light>();
            l.type = LightType.Rectangle;
            l.areaSize = LedPanelSize;
            l.lightmapBakeType = LightmapBakeType.Baked;
            l.color = LightColor;
            l.intensity = AreaIntensity;
            l.range = 8f;
        }

        // Sun reduced to a soft overhead fill for dynamic shadows.
        foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (l.type != LightType.Directional) continue;
            l.intensity = 0.55f;
            l.color = LightColor;
            l.shadows = LightShadows.Soft;
            l.shadowStrength = 0.6f;
            l.lightmapBakeType = LightmapBakeType.Realtime;
            l.transform.rotation = Quaternion.Euler(68f, -25f, 0f);
        }

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.50f, 0.52f, 0.54f);
        RenderSettings.ambientEquatorColor = new Color(0.42f, 0.43f, 0.44f);
        RenderSettings.ambientGroundColor = new Color(0.26f, 0.26f, 0.26f);

        Lightmapping.lightingSettings = LightingSettingsAsset();
        MarkStatic();
        LightProbeGrid(lights);
        ReflectionProbe(lights);
        PostProcessing();
        MobileSsao();
    }

    private static LightingSettings LightingSettingsAsset()
    {
        var ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(LightingSettingsPath);
        if (ls == null)
        {
            ls = new LightingSettings { name = "ShopScene_Lighting" };
            AssetDatabase.CreateAsset(ls, LightingSettingsPath);
        }
        ls.bakedGI = true;
        ls.realtimeGI = false;
        ls.mixedBakeMode = MixedLightingMode.IndirectOnly;
        ls.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
        ls.lightmapResolution = 12f;      // texels per metre: moderate
        ls.lightmapMaxSize = 1024;
        ls.lightmapPadding = 2;
        ls.directionalityMode = LightmapsMode.NonDirectional; // cheaper on mobile
        ls.lightmapCompression = LightmapCompression.NormalQuality;
        ls.maxBounces = 2;
        ls.directSampleCount = 32;
        ls.indirectSampleCount = 256;
        ls.environmentSampleCount = 128;
        ls.ao = false;
        ls.filteringMode = LightingSettings.FilterMode.Auto;
        EditorUtility.SetDirty(ls);
        return ls;
    }

    /// <summary>Static roots: everything here never moves. Items, register and characters are excluded.</summary>
    private static void MarkStatic()
    {
        var roots = new List<GameObject>();
        foreach (string n in new[] { "Gondola", "Checkout", "Room", "PriceStrips", "Floor", "BackWall", "SideWall_Left", "SideWall_Right", "Counter" })
        {
            GameObject go = FindInScene(n);
            if (go != null) roots.Add(go);
        }

        const StaticEditorFlags flags = StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic |
                                        StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;
        foreach (GameObject root in roots)
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                GameObject go = t.gameObject;
                // TMP builds its mesh at runtime; it must not be batched. Lights need no flags.
                bool text = go.TryGetComponent(out TMP_Text _);
                GameObjectUtility.SetStaticEditorFlags(go, text ? 0 : flags);
                if (text || !go.TryGetComponent(out MeshRenderer mr) || !go.TryGetComponent(out MeshFilter mf) || mf.sharedMesh == null) continue;

                // Large meshes with lightmap UVs get lightmaps; small props are lit by probes.
                bool uv2 = mf.sharedMesh.HasVertexAttribute(VertexAttribute.TexCoord1);
                bool large = mr.bounds.size.magnitude > 0.6f;
                mr.receiveGI = uv2 && large ? ReceiveGI.Lightmaps : ReceiveGI.LightProbes;
                mr.scaleInLightmap = 1f;
            }
    }

    private static void LightProbeGrid(Transform parent)
    {
        Transform t = FindOrCreateChild(parent, "LightProbes");
        t.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        if (!t.TryGetComponent(out LightProbeGroup g)) g = t.gameObject.AddComponent<LightProbeGroup>();
        var pos = new List<Vector3>();
        float[] ys = { 0.25f, 1.1f, 2.0f, 3.1f };
        for (float x = -5f; x <= 6.01f; x += 1.1f)
            for (float z = -3.5f; z <= 3.61f; z += 0.9f)
                foreach (float y in ys)
                    pos.Add(new Vector3(Mathf.Round(x * 100) / 100, y, Mathf.Round(z * 100) / 100));
        // Denser in front of the shelf, where products and the user's hands move.
        for (float x = -3.6f; x <= -0.99f; x += 0.65f)
            foreach (float y in new[] { 0.7f, 1.2f, 1.7f })
                pos.Add(new Vector3(Mathf.Round(x * 100) / 100, y, 2.3f));
        g.probePositions = pos.ToArray();
    }

    private static void ReflectionProbe(Transform parent)
    {
        Transform t = FindOrCreateChild(parent, "ReflectionProbe");
        t.SetPositionAndRotation(new Vector3(0.5f, 1.6f, 0.5f), Quaternion.identity);
        if (!t.TryGetComponent(out ReflectionProbe p)) p = t.gameObject.AddComponent<ReflectionProbe>();
        p.mode = ReflectionProbeMode.Baked;
        p.boxProjection = true;
        // Box covers the room interior (x -8..8, y 0..3.4, z -8..4) relative to the probe.
        p.center = new Vector3(-0.5f, 0.1f, -2.5f);
        p.size = new Vector3(16f, 3.4f, 12f);
        p.resolution = 128;
        p.hdr = true;
        p.importance = 1;
    }

    private static void PostProcessing()
    {
        var vol = Object.FindAnyObjectByType<Volume>();
        VolumeProfile profile = vol != null ? vol.sharedProfile : null;
        if (profile == null) { Debug.LogWarning("[VisualPass] No global volume profile"); return; }
        if (profile.TryGet(out Bloom bloom))
        {
            bloom.active = true;
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(0.2f);
            bloom.scatter.Override(0.55f);
        }
        if (profile.TryGet(out Vignette vignette))
        {
            vignette.active = true;
            vignette.intensity.Override(0.2f);
            vignette.smoothness.Override(0.45f);
        }
        if (profile.TryGet(out Tonemapping tone))
        {
            tone.active = true;
            tone.mode.Override(TonemappingMode.ACES);
        }
        EditorUtility.SetDirty(profile);
    }

    /// <summary>Adds SSAO to the mobile renderer with its cheapest settings (the PC renderer already has it).</summary>
    private static void MobileSsao()
    {
        const string path = "Assets/Settings/Mobile_Renderer.asset";
        var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
        if (data == null) { Debug.LogWarning("[VisualPass] Missing " + path); return; }

        ScreenSpaceAmbientOcclusion ssao = null;
        foreach (ScriptableRendererFeature f in data.rendererFeatures)
            if (f is ScreenSpaceAmbientOcclusion s) ssao = s;
        if (ssao == null)
        {
            ssao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
            ssao.name = "ScreenSpaceAmbientOcclusion";
            AssetDatabase.AddObjectToAsset(ssao, data);
            var dso = new SerializedObject(data);
            SerializedProperty list = dso.FindProperty("m_RendererFeatures");
            SerializedProperty map = dso.FindProperty("m_RendererFeatureMap");
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ssao, out _, out long localId);
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = ssao;
            map.arraySize++;
            map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
            dso.ApplyModifiedPropertiesWithoutUndo();
        }

        var so = new SerializedObject(ssao);
        void Set(string name, System.Action<SerializedProperty> set)
        {
            SerializedProperty p = so.FindProperty("m_Settings." + name);
            if (p != null) set(p); else Debug.LogWarning("[VisualPass] SSAO setting not found: " + name);
        }
        Set("Downsample", p => p.boolValue = true);
        Set("AfterOpaque", p => p.boolValue = true);
        Set("Intensity", p => p.floatValue = 0.5f);
        Set("DirectLightingStrength", p => p.floatValue = 0.25f);
        Set("Radius", p => p.floatValue = 0.25f);
        Set("Samples", p => p.enumValueIndex = 2);      // Low
        Set("BlurQuality", p => p.enumValueIndex = 2);  // Low
        so.ApplyModifiedPropertiesWithoutUndo();
        ssao.SetActive(true);
        EditorUtility.SetDirty(data);
    }
}

using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class VRCRainWindowDemoBuilder
{
    private const string RootFolder = "Assets/RainWindow";
    private const string MatFolder = "Assets/RainWindow/Materials";
    private const string TexFolder = "Assets/RainWindow/Textures";
    private const string SceneFolder = "Assets/RainWindow/Scenes";
    private const string V3DemoScenePath = "Assets/RainWindow/Scenes/RainWindow_V3_Demo.unity";

    static VRCRainWindowDemoBuilder()
    {
        if (Application.isBatchMode)
            return;

        EditorApplication.delayCall += TryAutoConfigureAssets;
    }

    private static void TryAutoConfigureAssets()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            return;

        Shader grabShader = Shader.Find("VRChat/RainWindow/TransparentGrabPass");
        if (grabShader == null)
            return;

        string flow2KFull = Path.Combine(Directory.GetCurrentDirectory(), VRCRainWindowShaderGUI.FlowArray2KPath);
        if (!File.Exists(flow2KFull))
            return;

        // Safe silent initialization: configures 2DArray texture importers & preset materials ONLY
        // (never overwrites or closes the user's currently open scene!)
        Texture2DArray nativeArr2K = AssetDatabase.LoadAssetAtPath<Texture2DArray>(VRCRainWindowShaderGUI.FlowArray2KPath);
        Material flutedMat = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "/Mat_V3_L5_FlutedReeded.mat");
        Material rippleMat = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "/Mat_V3_L4_HammeredDichroic.mat");
        bool needsMaterialRefresh = nativeArr2K == null
            || flutedMat == null
            || flutedMat.GetTexture("_FlowRainArray") == null
            || rippleMat == null
            || Mathf.RoundToInt(rippleMat.GetFloat("_Cull")) != 0
            || rippleMat.GetFloat("_IridescenceStrength") > 0.30f;

        if (needsMaterialRefresh)
        {
            RefreshTexturesAndPresetMaterials();
        }
    }

    public static void EnsureTexturesConfigured()
    {
        ConfigureV3NativeFlowArrayImporter(VRCRainWindowShaderGUI.FlowArray2KPath, 1, 5, 2048, 1024);
        ConfigureV3NativeFlowArrayImporter(VRCRainWindowShaderGUI.FlowArray4KPath, 3, 2, 4096, 2048);
        ConfigureV3ImpactImporter(VRCRainWindowShaderGUI.Impact2KPath, 2048, 1024);
        ConfigureV3ImpactImporter(VRCRainWindowShaderGUI.Impact4KPath, 4096, 2048);
    }

    // =========================================================================
    // Menu Commands
    // =========================================================================

    [MenuItem("Tools/VRChat Rain Window/刷新贴图导入与预设材质 (Refresh Materials)", false, 1)]
    public static Material[] RefreshTexturesAndPresetMaterials()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        EnsureFolder("Assets", "RainWindow");
        EnsureFolder(RootFolder, "Materials");
        EnsureFolder(RootFolder, "Textures");
        EnsureFolder(RootFolder, "Scenes");

        EnsureTexturesConfigured();

        Texture2DArray arr2K = AssetDatabase.LoadAssetAtPath<Texture2DArray>(VRCRainWindowShaderGUI.FlowArray2KPath);
        Texture2DArray arr4K = AssetDatabase.LoadAssetAtPath<Texture2DArray>(VRCRainWindowShaderGUI.FlowArray4KPath);
        Texture2D imp2K = AssetDatabase.LoadAssetAtPath<Texture2D>(VRCRainWindowShaderGUI.Impact2KPath);
        Texture2D imp4K = AssetDatabase.LoadAssetAtPath<Texture2D>(VRCRainWindowShaderGUI.Impact4KPath);

        if (arr2K == null && arr4K == null)
        {
            EditorUtility.DisplayDialog(
                "未找到雨水贴图",
                "请确认以下文件存在：\n" + VRCRainWindowShaderGUI.FlowArray2KPath,
                "确定");
            return null;
        }

        Texture2DArray defaultArr = arr2K != null ? arr2K : arr4K;
        Texture2D defaultImp = imp2K != null ? imp2K : imp4K;

        Shader grabShader = Shader.Find("VRChat/RainWindow/TransparentGrabPass");
        Shader liteShader = Shader.Find("VRChat/RainWindow/LiteNoGrab");
        if (grabShader == null) return null;

        Material matDrizzle = CreateOrUpdateV3Material(
            MatFolder + "/Mat_V3_L2_RealisticDrizzle.mat", grabShader, true,
            defaultArr, defaultImp, 2.2f,
            VRCRainWindowShaderGUI.PresetKind.ClearFoggy,
            VRCRainWindowShaderGUI.SplashStyleKind.Realistic);
        matDrizzle.SetFloat("_FogBlur", 0.012f);
        matDrizzle.SetColor("_FogTint", new Color(0.90f, 0.94f, 0.98f, 0.06f));
        matDrizzle.SetFloat("_WindGustStrength", 0.18f);
        EditorUtility.SetDirty(matDrizzle);

        Material matMedium = CreateOrUpdateV3Material(
            MatFolder + "/Mat_V3_L5_MediumBranching.mat", grabShader, true,
            defaultArr, defaultImp, 5.5f,
            VRCRainWindowShaderGUI.PresetKind.ClearFoggy,
            VRCRainWindowShaderGUI.SplashStyleKind.Balanced);

        Material matStorm = CreateOrUpdateV3Material(
            MatFolder + "/Mat_V3_L9_CinematicStorm.mat", grabShader, true,
            defaultArr, defaultImp, 9.2f,
            VRCRainWindowShaderGUI.PresetKind.Stormy,
            VRCRainWindowShaderGUI.SplashStyleKind.Cinematic);

        Material matFrosted = CreateOrUpdateV3Material(
            MatFolder + "/Mat_V3_L4_HeavyFrosted.mat", grabShader, true,
            defaultArr, defaultImp, 4.0f,
            VRCRainWindowShaderGUI.PresetKind.HeavyFrosted,
            VRCRainWindowShaderGUI.SplashStyleKind.Balanced);

        Material matFluted = CreateOrUpdateV3Material(
            MatFolder + "/Mat_V3_L5_FlutedReeded.mat", grabShader, true,
            defaultArr, defaultImp, 5.0f,
            VRCRainWindowShaderGUI.PresetKind.FlutedReeded,
            VRCRainWindowShaderGUI.SplashStyleKind.Balanced);

        Material matDichroic = CreateOrUpdateV3Material(
            MatFolder + "/Mat_V3_L4_HammeredDichroic.mat", grabShader, true,
            defaultArr, defaultImp, 4.5f,
            VRCRainWindowShaderGUI.PresetKind.HammeredDichroic,
            VRCRainWindowShaderGUI.SplashStyleKind.Balanced);

        CreateOrUpdateV3Material(
            MatFolder + "/Mat_V3_L5_HollowGlassBlock.mat", grabShader, true,
            defaultArr, defaultImp, 5.2f,
            VRCRainWindowShaderGUI.PresetKind.HollowGlassBlock,
            VRCRainWindowShaderGUI.SplashStyleKind.Balanced);

        if (liteShader != null)
        {
            CreateOrUpdateV3Material(
                MatFolder + "/Mat_V3_LiteNoGrab.mat", liteShader, false,
                defaultArr, defaultImp, 5.0f,
                VRCRainWindowShaderGUI.PresetKind.ClearFoggy,
                VRCRainWindowShaderGUI.SplashStyleKind.Balanced);
        }

        AssetDatabase.SaveAssets();
        return new Material[] { matDrizzle, matMedium, matStorm, matFrosted, matFluted, matDichroic };
    }

    [MenuItem("Tools/VRChat Rain Window/生成 6 窗对比演示场景 (Build Demo Scene)", false, 2)]
    public static void BuildV3ArraysAndDemo()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        Material[] showcaseMats = RefreshTexturesAndPresetMaterials();
        if (showcaseMats == null) return;

        BuildShowcaseScene(
            V3DemoScenePath,
            "RainWindow_Showcase_6Bay",
            showcaseMats,
            new string[]
            {
                "1. 钢化清玻 · 微雨 (Lv 2.2)\n微滚波 · 斜视青边",
                "2. 钢化清玻 · 中雨 (Lv 5.5)\n表面水雾 · 水痕擦除",
                "3. 狂风暴雨 (Lv 9.2)\n阵风斜痕 · 水珠色散",
                "4. 喷砂毛玻璃 (Lv 4.0)\n近清远糊 · 逆光漫射",
                "5. 长虹竖纹玻璃 (Lv 5.0)\n柱面竖纹 · 竖向拉丝",
                "6. 水波纹玻璃 (Lv 4.5)\n连续水波 · 柔光珠镀"
            });

        Debug.Log("[VRC Rain Window] 已更新演示场景：" + V3DemoScenePath);
    }

    [MenuItem("Tools/VRChat Rain Window/导出 Release 安装包 (.unitypackage)", false, 40)]
    public static void ExportReleaseUnityPackage()
    {
        RefreshTexturesAndPresetMaterials();
        string defaultDir = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "..", "Releases"));
        Directory.CreateDirectory(defaultDir);
        string savePath = EditorUtility.SaveFilePanel(
            "导出 VRC Rain Window Release 安装包",
            defaultDir,
            "VRCRainWindow_v1.0.0",
            "unitypackage");

        if (string.IsNullOrEmpty(savePath))
            return;

        AssetDatabase.ExportPackage(RootFolder, savePath, ExportPackageOptions.Recurse);
        Debug.Log("[VRC Rain Window] 已导出 Release 安装包：" + savePath);
        EditorUtility.RevealInFinder(savePath);
    }

    [MenuItem("Tools/VRChat Rain Window/切换选中材质为 2K 贴图", false, 20)]
    public static void SwitchSelectedMaterialsTo2K()
    {
        SwitchSelectedMaterialsResolution(false);
    }

    [MenuItem("Tools/VRChat Rain Window/切换选中材质为 4K 贴图", false, 21)]
    public static void SwitchSelectedMaterialsTo4K()
    {
        SwitchSelectedMaterialsResolution(true);
    }

    public static void ConfigureV3NativeFlowArrayImporter(
        string assetPath, int cols, int rows, int pcSliceMaxSize, int androidSliceMaxSize)
    {
        if (!File.Exists(Path.Combine(Directory.GetCurrentDirectory(), assetPath)))
            return;

        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
        TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (ti == null) return;

        TextureImporterSettings settings = new TextureImporterSettings();
        ti.ReadTextureSettings(settings);

        bool dirty = false;
        if (settings.textureType != TextureImporterType.Default) { settings.textureType = TextureImporterType.Default; dirty = true; }
        if (settings.textureShape != TextureImporterShape.Texture2DArray) { settings.textureShape = TextureImporterShape.Texture2DArray; dirty = true; }
        if (settings.flipbookColumns != cols) { settings.flipbookColumns = cols; dirty = true; }
        if (settings.flipbookRows != rows) { settings.flipbookRows = rows; dirty = true; }
        if (settings.sRGBTexture) { settings.sRGBTexture = false; dirty = true; }
        if (settings.readable) { settings.readable = false; dirty = true; }
        if (!settings.mipmapEnabled) { settings.mipmapEnabled = true; dirty = true; }
        if (settings.alphaSource != TextureImporterAlphaSource.FromInput) { settings.alphaSource = TextureImporterAlphaSource.FromInput; dirty = true; }
        if (settings.alphaIsTransparency) { settings.alphaIsTransparency = false; dirty = true; }
        if (settings.wrapMode != TextureWrapMode.Repeat) { settings.wrapMode = TextureWrapMode.Repeat; dirty = true; }
        if (settings.filterMode != FilterMode.Bilinear) { settings.filterMode = FilterMode.Bilinear; dirty = true; }
        if (settings.aniso != 4) { settings.aniso = 4; dirty = true; }

        if (dirty)
            ti.SetTextureSettings(settings);

        dirty |= ApplyPlatformOverride(ti, "Standalone", pcSliceMaxSize, TextureImporterFormat.BC7, 50);
        dirty |= ApplyPlatformOverride(ti, "Android", androidSliceMaxSize, TextureImporterFormat.ASTC_6x6, 50);

        if (dirty)
            ti.SaveAndReimport();
    }

    public static void ConfigureV3ImpactImporter(string assetPath, int pcMaxSize, int androidMaxSize = 1024)
    {
        if (!File.Exists(Path.Combine(Directory.GetCurrentDirectory(), assetPath)))
            return;

        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
        TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (ti == null) return;

        bool dirty = false;
        if (ti.textureType != TextureImporterType.Default) { ti.textureType = TextureImporterType.Default; dirty = true; }
        if (ti.sRGBTexture) { ti.sRGBTexture = false; dirty = true; }
        if (ti.isReadable) { ti.isReadable = false; dirty = true; }
        if (ti.alphaSource != TextureImporterAlphaSource.FromInput) { ti.alphaSource = TextureImporterAlphaSource.FromInput; dirty = true; }
        if (ti.alphaIsTransparency) { ti.alphaIsTransparency = false; dirty = true; }
        if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; dirty = true; }
        if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; dirty = true; }
        if (ti.maxTextureSize != pcMaxSize) { ti.maxTextureSize = pcMaxSize; dirty = true; }

        dirty |= ApplyPlatformOverride(ti, "Standalone", pcMaxSize, TextureImporterFormat.BC7, 50);
        dirty |= ApplyPlatformOverride(ti, "Android", androidMaxSize, TextureImporterFormat.ASTC_6x6, 50);

        if (dirty)
            ti.SaveAndReimport();
    }

    private static bool ApplyPlatformOverride(
        TextureImporter ti, string platformName, int maxSize, TextureImporterFormat fmt, int quality)
    {
        TextureImporterPlatformSettings ps = ti.GetPlatformTextureSettings(platformName);
        if (ps.overridden && ps.maxTextureSize == maxSize && ps.format == fmt && ps.compressionQuality == quality)
            return false;

        ps.name = platformName;
        ps.overridden = true;
        ps.maxTextureSize = maxSize;
        ps.format = fmt;
        ps.compressionQuality = quality;
        ti.SetPlatformTextureSettings(ps);
        return true;
    }

    private static void SwitchSelectedMaterialsResolution(bool use4K)
    {
        string arrPath = use4K ? VRCRainWindowShaderGUI.FlowArray4KPath : VRCRainWindowShaderGUI.FlowArray2KPath;
        string impPath = use4K ? VRCRainWindowShaderGUI.Impact4KPath : VRCRainWindowShaderGUI.Impact2KPath;

        ConfigureV3NativeFlowArrayImporter(arrPath, use4K ? 3 : 1, use4K ? 2 : 5, use4K ? 4096 : 2048, use4K ? 2048 : 1024);
        ConfigureV3ImpactImporter(impPath, use4K ? 4096 : 2048, use4K ? 2048 : 1024);

        Texture2DArray arr = AssetDatabase.LoadAssetAtPath<Texture2DArray>(arrPath);
        Texture2D imp = AssetDatabase.LoadAssetAtPath<Texture2D>(impPath);

        if (arr == null)
        {
            EditorUtility.DisplayDialog("切换失败", "未找到对应分辨率的原生 2DArray PNG：" + arrPath, "确定");
            return;
        }

        int count = 0;
        foreach (UnityEngine.Object obj in Selection.objects)
        {
            if (obj is Material m && m.HasProperty("_FlowRainArray"))
            {
                Undo.RecordObject(m, use4K ? "Switch Material to 4K V3 Pack" : "Switch Material to 2K V3 Pack");
                m.SetTexture("_FlowRainArray", arr);
                if (imp != null && m.HasProperty("_ImpactSplashTex"))
                    m.SetTexture("_ImpactSplashTex", imp);
                VRCRainWindowShaderGUI.SyncAllKeywords(m);
                EditorUtility.SetDirty(m);
                count++;
            }
        }

        if (count == 0)
        {
            EditorUtility.DisplayDialog("未选中 V3 材质", "请在 Project 窗口先选中一个或多个 VRChat RainWindow 材质球。", "确定");
        }
        else
        {
            AssetDatabase.SaveAssets();
            Debug.Log($"[VRCRainWindow V3.5] 已将 {count} 个材质球切换为原生 {(use4K ? "4K 电影包" : "2K 轻量包")}。");
        }
    }

    private static Material CreateOrUpdateV3Material(
        string assetPath,
        Shader shader,
        bool isGrabPass,
        Texture2DArray flowArr,
        Texture2D impactTex,
        float rainLevel,
        VRCRainWindowShaderGUI.PresetKind glassPreset,
        VRCRainWindowShaderGUI.SplashStyleKind splashStyle)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, assetPath);
        }
        else
        {
            mat.shader = shader;
        }

        mat.renderQueue = 3050;
        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0.0f); // Always double-sided visible from both indoors & outdoors!
        VRCRainWindowShaderGUI.ApplyPreset(mat, glassPreset, isGrabPass);
        VRCRainWindowShaderGUI.ApplySplashStyle(mat, splashStyle);
        VRCRainWindowShaderGUI.SetCoordKeyword(mat, 1);
        mat.SetFloat("_RainLevel", rainLevel);
        mat.SetFloat("_RainScale", 0.72f);
        mat.SetFloat("_FlowStrength", 1.0f);
        mat.SetFloat("_FlowNormalScale", 1.28f);
        mat.SetFloat("_FlowSpeedScale", 1.0f);
        mat.SetFloat("_FlowLayerBias", 0.0f);
        mat.SetFloat("_FlipbookFrameBlend", 1.0f);

        if (flowArr != null && mat.HasProperty("_FlowRainArray"))
            mat.SetTexture("_FlowRainArray", flowArr);
        if (impactTex != null && mat.HasProperty("_ImpactSplashTex"))
            mat.SetTexture("_ImpactSplashTex", impactTex);

        VRCRainWindowShaderGUI.SyncAllKeywords(mat);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void BuildShowcaseScene(
        string scenePath,
        string windowsRootName,
        Material[] mats,
        string[] labels)
    {
        Texture2D cloudTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexFolder + "/Tex_DemoCloud25D.png");
        if (cloudTex == null) cloudTex = CreateOrUpdateSoftCloudTexture(TexFolder + "/Tex_DemoCloud25D.png");

        Material matRoomWall = CreateStandardMaterial(MatFolder + "/Env_DarkGalleryWall.mat", new Color(0.11f, 0.13f, 0.16f, 1f), 0.1f, 0.35f);
        Material matFrame = CreateStandardMaterial(MatFolder + "/Env_WindowMullion.mat", new Color(0.06f, 0.07f, 0.09f, 1f), 0.6f, 0.55f);
        Material matOutdoorTower = CreateStandardMaterial(MatFolder + "/Env_OutdoorStructure.mat", new Color(0.28f, 0.36f, 0.48f, 1f), 0.15f, 0.45f);
        Material matWarmAccent = CreateEmissiveMaterial(MatFolder + "/Env_WarmStreetLamp.mat", new Color(1.0f, 0.68f, 0.32f, 1f), 2.8f);
        Material matCyanNeon = CreateEmissiveMaterial(MatFolder + "/Env_CyanNeonSign.mat", new Color(0.22f, 0.85f, 1.0f, 1f), 2.6f);
        Material matCloudNear = CreateCloud25DMaterial(MatFolder + "/Env_Cloud25D_Queue2980.mat", cloudTex, new Color(0.92f, 0.95f, 1.0f, 0.78f), 2980);
        Material matCloudMid = CreateCloud25DMaterial(MatFolder + "/Env_Cloud25D_Queue3000.mat", cloudTex, new Color(0.76f, 0.84f, 0.96f, 0.68f), 3000);

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        GameObject sunGO = new GameObject("Directional Light (Dusk Rain)");
        Light sun = sunGO.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(0.88f, 0.92f, 1.0f, 1f);
        sun.intensity = 1.18f;
        sun.shadows = LightShadows.Soft;
        sunGO.transform.rotation = Quaternion.Euler(24f, -26f, 0f);

        GameObject warmPointGO = new GameObject("Indoor_WarmLamp_PointLight");
        Light warmPt = warmPointGO.AddComponent<Light>();
        warmPt.type = LightType.Point;
        warmPt.color = new Color(1.0f, 0.72f, 0.38f, 1f);
        warmPt.range = 10.5f;
        warmPt.intensity = 1.65f;
        warmPointGO.transform.position = new Vector3(0.0f, 2.45f, -1.8f);

        GameObject camGO = new GameObject("Main Camera");
        camGO.tag = "MainCamera";
        Camera cam = camGO.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.backgroundColor = new Color(0.18f, 0.24f, 0.34f, 1f);
        cam.allowHDR = true;
        cam.depthTextureMode = DepthTextureMode.Depth; // Enables near-sharp / far-blur frosted depth bokeh!
        cam.fieldOfView = 60f;
        camGO.transform.position = new Vector3(0f, 1.68f, -4.5f);
        camGO.transform.rotation = Quaternion.Euler(2f, 0f, 0f);

        GameObject roomRoot = new GameObject("Indoor_Gallery");
        // Trim floor & ceiling cleanly at z = 0 window plane so outdoor backside view has no dark roof overhang!
        CreateBox(roomRoot.transform, "Floor", new Vector3(0f, -0.1f, -3.12f), new Vector3(16.5f, 0.2f, 6.28f), matRoomWall);
        CreateBox(roomRoot.transform, "Ceiling", new Vector3(0f, 3.5f, -3.12f), new Vector3(16.5f, 0.2f, 6.28f), matRoomWall);
        CreateBox(roomRoot.transform, "BackWall", new Vector3(0f, 1.7f, -6.2f), new Vector3(16.5f, 3.6f, 0.2f), matRoomWall);
        CreateBox(roomRoot.transform, "WarmIndoorStrip", new Vector3(0f, 3.32f, -3.8f), new Vector3(11.0f, 0.08f, 0.12f), matWarmAccent);

        GameObject probeGO = new GameObject("IndoorOutdoor_BoxReflectionProbe");
        probeGO.transform.SetParent(roomRoot.transform, false);
        probeGO.transform.position = new Vector3(0f, 1.75f, 0.0f);
        ReflectionProbe probe = probeGO.AddComponent<ReflectionProbe>();
        probe.mode = ReflectionProbeMode.Realtime;
        probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
        probe.boxProjection = true;
        probe.size = new Vector3(18.0f, 5.2f, 16.0f);
        probe.hdr = true;

        GameObject windowsRoot = new GameObject(windowsRootName);
        float[] xs = new float[] { -5.75f, -3.45f, -1.15f, 1.15f, 3.45f, 5.75f };
        for (int i = 0; i < mats.Length && i < xs.Length; i++)
        {
            if (mats[i] != null)
            {
                BuildWindowBay(
                    windowsRoot.transform,
                    new Vector3(xs[i], 1.65f, 0f),
                    new Vector2(2.0f, 2.4f),
                    mats[i],
                    matFrame,
                    labels[i]);
            }
        }

        GameObject outdoorRoot = new GameObject("Outdoor_Clouds_And_Objects");
        CreateBox(outdoorRoot.transform, "Outdoor_Ground", new Vector3(0f, -1.5f, 18f), new Vector3(70f, 0.5f, 40f), matOutdoorTower);
        CreateBox(outdoorRoot.transform, "Distant_Tower_L", new Vector3(-6.2f, 3.5f, 15f), new Vector3(2.8f, 10f, 2.8f), matOutdoorTower);
        CreateBox(outdoorRoot.transform, "Distant_Tower_C", new Vector3(-0.8f, 4.8f, 22f), new Vector3(3.4f, 13f, 3.4f), matOutdoorTower);
        CreateBox(outdoorRoot.transform, "Distant_Tower_R", new Vector3(5.2f, 3.2f, 13f), new Vector3(2.6f, 9.5f, 2.6f), matOutdoorTower);

        // Close-up outdoor balcony railing / warm lantern right behind Window 4 (x = +1.15, z = +0.28m)
        // Demonstrates real Frosted Glass Contact Clarity (near object crisp, far clouds melted!)
        CreateBox(outdoorRoot.transform, "NearFrost_BalconyPost", new Vector3(0.85f, 1.25f, 0.26f), new Vector3(0.14f, 1.8f, 0.14f), matOutdoorTower);
        CreateSphere(outdoorRoot.transform, "NearFrost_WarmLantern", new Vector3(1.38f, 1.55f, 0.30f), 0.28f, matWarmAccent);

        // Warm & cyan outdoor neon beacons behind Fluted Reeded & Dichroic windows (spectacular vertical light ribbons!)
        CreateSphere(outdoorRoot.transform, "Warm_Beacon_1", new Vector3(-3.8f, 1.5f, 8.5f), 0.55f, matWarmAccent);
        CreateSphere(outdoorRoot.transform, "Warm_Beacon_2", new Vector3(0.2f, 2.1f, 10.5f), 0.70f, matWarmAccent);
        CreateBox(outdoorRoot.transform, "Fluted_WarmNeonBar", new Vector3(3.35f, 1.75f, 5.8f), new Vector3(1.1f, 0.22f, 0.22f), matWarmAccent);
        CreateBox(outdoorRoot.transform, "Fluted_CyanNeonBar", new Vector3(3.65f, 1.15f, 6.8f), new Vector3(0.22f, 1.3f, 0.22f), matCyanNeon);
        CreateSphere(outdoorRoot.transform, "Dichroic_Beacon", new Vector3(5.8f, 1.65f, 7.2f), 0.65f, matWarmAccent);

        CreateCloudCard(outdoorRoot.transform, "Cloud25D_Layer1_Q2980", new Vector3(-4.5f, 3.8f, 12f), new Vector2(10.5f, 4.2f), matCloudNear);
        CreateCloudCard(outdoorRoot.transform, "Cloud25D_Layer2_Q3000", new Vector3(2.8f, 4.4f, 15f), new Vector2(12.5f, 4.8f), matCloudMid);
        CreateCloudCard(outdoorRoot.transform, "Cloud25D_Layer3_Q2980", new Vector3(-0.5f, 2.5f, 18.5f), new Vector2(15.0f, 5.2f), matCloudNear);
        CreateCloudCard(outdoorRoot.transform, "Cloud25D_Layer4_Q3000", new Vector3(5.6f, 3.2f, 11.2f), new Vector2(9.5f, 3.8f), matCloudMid);

        EditorSceneManager.SaveScene(scene, scenePath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private static void BuildWindowBay(
        Transform parent,
        Vector3 center,
        Vector2 size,
        Material glassMat,
        Material frameMat,
        string labelText)
    {
        GameObject bay = new GameObject("Bay_" + glassMat.name);
        bay.transform.SetParent(parent, false);
        bay.transform.position = center;

        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "WindowGlass";
        quad.transform.SetParent(bay.transform, false);
        quad.transform.localScale = new Vector3(size.x, size.y, 1f);
        UnityEngine.Object.DestroyImmediate(quad.GetComponent<Collider>());
        MeshRenderer mr = quad.GetComponent<MeshRenderer>();
        mr.sharedMaterial = glassMat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;

        float border = 0.08f;
        CreateBox(bay.transform, "Frame_Top", new Vector3(0f, size.y * 0.5f + border * 0.5f, 0f), new Vector3(size.x + border * 2f, border, 0.14f), frameMat);
        CreateBox(bay.transform, "Frame_Bottom", new Vector3(0f, -size.y * 0.5f - border * 0.5f, 0f), new Vector3(size.x + border * 2f, border, 0.14f), frameMat);
        CreateBox(bay.transform, "Frame_Left", new Vector3(-size.x * 0.5f - border * 0.5f, 0f, 0f), new Vector3(border, size.y, 0.14f), frameMat);
        CreateBox(bay.transform, "Frame_Right", new Vector3(size.x * 0.5f + border * 0.5f, 0f, 0f), new Vector3(border, size.y, 0.14f), frameMat);

        GameObject labelGO = new GameObject("Label_Indoor");
        labelGO.transform.SetParent(bay.transform, false);
        labelGO.transform.localPosition = new Vector3(0f, size.y * 0.5f + 0.26f, -0.08f);
        labelGO.transform.localScale = Vector3.one * 0.035f;
        TextMesh tm = labelGO.AddComponent<TextMesh>();
        tm.text = labelText;
        tm.fontSize = 36;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = new Color(0.90f, 0.95f, 1.0f, 1f);

        // Readable outdoor label when inspecting windows from the backside!
        GameObject labelBackGO = new GameObject("Label_Outdoor");
        labelBackGO.transform.SetParent(bay.transform, false);
        labelBackGO.transform.localPosition = new Vector3(0f, size.y * 0.5f + 0.26f, 0.08f);
        labelBackGO.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        labelBackGO.transform.localScale = Vector3.one * 0.035f;
        TextMesh tmBack = labelBackGO.AddComponent<TextMesh>();
        tmBack.text = labelText;
        tmBack.fontSize = 36;
        tmBack.anchor = TextAnchor.MiddleCenter;
        tmBack.alignment = TextAlignment.Center;
        tmBack.color = new Color(0.90f, 0.95f, 1.0f, 1f);
    }

    private static Material CreateStandardMaterial(string path, Color albedo, float metallic, float smoothness)
    {
        Shader std = Shader.Find("Standard");
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(std);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.color = albedo;
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Glossiness", smoothness);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material CreateEmissiveMaterial(string path, Color color, float intensity)
    {
        Material mat = CreateStandardMaterial(path, color, 0f, 0.8f);
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", color * intensity);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material CreateCloud25DMaterial(string path, Texture2D tex, Color tint, int renderQueue)
    {
        Shader shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null)
            shader = Shader.Find("Legacy Shaders/Particles/Alpha Blended");

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.shader = shader;
        }

        mat.mainTexture = tex;
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
        if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", tint * 0.5f);

        if (mat.HasProperty("_Mode"))
        {
            mat.SetFloat("_Mode", 2f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_ALPHABLEND_ON");
        }

        mat.renderQueue = renderQueue;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Texture2D CreateOrUpdateSoftCloudTexture(string assetPath)
    {
        const int W = 256;
        const int H = 128;
        Texture2D tex = new Texture2D(W, H, TextureFormat.RGBA32, true);
        Color[] pixels = new Color[W * H];

        for (int y = 0; y < H; y++)
        {
            float ny = (y / (float)(H - 1)) * 2f - 1f;
            for (int x = 0; x < W; x++)
            {
                float nx = (x / (float)(W - 1)) * 2f - 1f;
                float d1 = Vector2.Distance(new Vector2(nx * 1.1f, ny * 1.4f), new Vector2(0.0f, -0.05f));
                float d2 = Vector2.Distance(new Vector2(nx * 1.3f, ny * 1.5f), new Vector2(-0.42f, -0.15f));
                float d3 = Vector2.Distance(new Vector2(nx * 1.3f, ny * 1.5f), new Vector2(0.45f, -0.12f));

                float puff = Mathf.Max(
                    Mathf.SmoothStep(0.95f, 0.15f, d1),
                    Mathf.Max(Mathf.SmoothStep(0.85f, 0.15f, d2), Mathf.SmoothStep(0.85f, 0.15f, d3)));

                float fbm = Mathf.PerlinNoise(x * 0.045f + 3.1f, y * 0.045f + 7.4f) * 0.55f
                          + Mathf.PerlinNoise(x * 0.11f + 13.7f, y * 0.11f + 2.9f) * 0.30f
                          + 0.25f;

                float alpha = Mathf.Clamp01(puff * fbm * 1.25f - 0.12f);
                float topShade = Mathf.Lerp(0.72f, 1.0f, Mathf.Clamp01(ny * 0.5f + 0.55f));
                pixels[y * W + x] = new Color(topShade * 0.96f, topShade * 0.98f, Mathf.Min(1f, topShade * 1.03f), alpha);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();

        string fullPath = Path.Combine(Directory.GetCurrentDirectory(), assetPath);
        File.WriteAllBytes(fullPath, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
        TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (ti != null)
        {
            ti.alphaIsTransparency = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
    }

    private static void CreateBox(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
    }

    private static void CreateSphere(Transform parent, string name, Vector3 pos, float diameter, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = Vector3.one * diameter;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
    }

    private static void CreateCloudCard(Transform parent, string name, Vector3 pos, Vector2 size, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = new Vector3(size.x, size.y, 1f);
        UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    private static void EnsureFolder(string parent, string child)
    {
        string path = parent + "/" + child;
        if (!AssetDatabase.IsValidFolder(path))
        {
            AssetDatabase.CreateFolder(parent, child);
        }
    }
}

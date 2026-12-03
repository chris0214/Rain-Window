using System.IO;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class VRCRainWindowDemoBuilder
{
    private const string RootFolder = "Assets/RainWindow";
    private const string MatFolder = "Assets/RainWindow/Materials";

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

        Texture2DArray nativeArr2K = AssetDatabase.LoadAssetAtPath<Texture2DArray>(VRCRainWindowShaderGUI.FlowArray2KPath);
        string motion1KFull = Path.Combine(Directory.GetCurrentDirectory(), VRCRainWindowShaderGUI.FlowMotion1KPath);
        bool motionMissing = File.Exists(motion1KFull)
            && AssetDatabase.LoadAssetAtPath<Texture2DArray>(VRCRainWindowShaderGUI.FlowMotion1KPath) == null;
        Material flutedMat = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "/Mat_V3_L5_FlutedReeded.mat");
        bool matMissingTex = flutedMat != null && (
            flutedMat.GetTexture("_FlowRainArray") == null
            || (File.Exists(motion1KFull) && flutedMat.HasProperty("_FlowMotionArray") && flutedMat.GetTexture("_FlowMotionArray") == null));
        if (nativeArr2K == null || motionMissing || matMissingTex)
        {
            RefreshTexturesAndPresetMaterials();
        }
    }

    public static void EnsureTexturesConfigured()
    {
        ConfigureV3NativeFlowArrayImporter(VRCRainWindowShaderGUI.FlowArray2KPath, 1, 5, 2048, 1024);
        ConfigureV3NativeFlowArrayImporter(VRCRainWindowShaderGUI.FlowArray4KPath, 3, 2, 4096, 2048);
        ConfigureV3NativeFlowArrayImporter(VRCRainWindowShaderGUI.FlowMotion1KPath, 1, 5, 1024, 512);
        ConfigureV3ImpactImporter(VRCRainWindowShaderGUI.Impact2KPath, 2048, 1024);
        ConfigureV3ImpactImporter(VRCRainWindowShaderGUI.Impact4KPath, 4096, 2048);
    }

    // =========================================================================
    // Menu Commands
    // =========================================================================

    [MenuItem("Tools/VRChat Rain Window/刷新贴图导入与预设材质 (Refresh Assets)", false, 1)]
    public static void RefreshTexturesAndPresetMaterials()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        EnsureFolder("Assets", "RainWindow");
        EnsureFolder(RootFolder, "Materials");

        EnsureTexturesConfigured();

        Texture2DArray arr2K = AssetDatabase.LoadAssetAtPath<Texture2DArray>(VRCRainWindowShaderGUI.FlowArray2KPath);
        Texture2DArray arr4K = AssetDatabase.LoadAssetAtPath<Texture2DArray>(VRCRainWindowShaderGUI.FlowArray4KPath);
        Texture2DArray motion1K = AssetDatabase.LoadAssetAtPath<Texture2DArray>(VRCRainWindowShaderGUI.FlowMotion1KPath);
        Texture2D imp2K = AssetDatabase.LoadAssetAtPath<Texture2D>(VRCRainWindowShaderGUI.Impact2KPath);
        Texture2D imp4K = AssetDatabase.LoadAssetAtPath<Texture2D>(VRCRainWindowShaderGUI.Impact4KPath);

        if (arr2K == null && arr4K == null)
        {
            EditorUtility.DisplayDialog(
                "未找到雨水贴图",
                "请确认以下文件存在：\n" + VRCRainWindowShaderGUI.FlowArray2KPath,
                "确定");
            return;
        }

        Texture2DArray defaultArr = arr2K != null ? arr2K : arr4K;
        Texture2D defaultImp = imp2K != null ? imp2K : imp4K;

        Shader grabShader = Shader.Find("VRChat/RainWindow/TransparentGrabPass");
        Shader liteShader = Shader.Find("VRChat/RainWindow/LiteNoGrab");
        if (grabShader == null) return;

        Material matDrizzle = CreateOrUpdatePresetMaterial(
            MatFolder + "/Mat_V3_L2_RealisticDrizzle.mat", grabShader, true,
            defaultArr, motion1K, defaultImp, 2.2f,
            VRCRainWindowShaderGUI.PresetKind.ClearFoggy,
            VRCRainWindowShaderGUI.SplashStyleKind.Realistic);
        matDrizzle.SetFloat("_FogBlur", 0.012f);
        matDrizzle.SetColor("_FogTint", new Color(0.90f, 0.94f, 0.98f, 0.06f));
        matDrizzle.SetFloat("_WindGustStrength", 0.18f);
        EditorUtility.SetDirty(matDrizzle);

        CreateOrUpdatePresetMaterial(
            MatFolder + "/Mat_V3_L5_MediumBranching.mat", grabShader, true,
            defaultArr, motion1K, defaultImp, 5.5f,
            VRCRainWindowShaderGUI.PresetKind.ClearFoggy,
            VRCRainWindowShaderGUI.SplashStyleKind.Balanced);

        CreateOrUpdatePresetMaterial(
            MatFolder + "/Mat_V3_L9_CinematicStorm.mat", grabShader, true,
            defaultArr, motion1K, defaultImp, 9.2f,
            VRCRainWindowShaderGUI.PresetKind.Stormy,
            VRCRainWindowShaderGUI.SplashStyleKind.Cinematic);

        CreateOrUpdatePresetMaterial(
            MatFolder + "/Mat_V3_L4_HeavyFrosted.mat", grabShader, true,
            defaultArr, motion1K, defaultImp, 4.0f,
            VRCRainWindowShaderGUI.PresetKind.HeavyFrosted,
            VRCRainWindowShaderGUI.SplashStyleKind.Balanced);

        CreateOrUpdatePresetMaterial(
            MatFolder + "/Mat_V3_L5_FlutedReeded.mat", grabShader, true,
            defaultArr, motion1K, defaultImp, 5.0f,
            VRCRainWindowShaderGUI.PresetKind.FlutedReeded,
            VRCRainWindowShaderGUI.SplashStyleKind.Balanced);

        CreateOrUpdatePresetMaterial(
            MatFolder + "/Mat_V3_L4_HammeredDichroic.mat", grabShader, true,
            defaultArr, motion1K, defaultImp, 4.5f,
            VRCRainWindowShaderGUI.PresetKind.HammeredDichroic,
            VRCRainWindowShaderGUI.SplashStyleKind.Balanced);

        CreateOrUpdatePresetMaterial(
            MatFolder + "/Mat_V3_L5_HollowGlassBlock.mat", grabShader, true,
            defaultArr, motion1K, defaultImp, 5.2f,
            VRCRainWindowShaderGUI.PresetKind.HollowGlassBlock,
            VRCRainWindowShaderGUI.SplashStyleKind.Balanced);

        if (liteShader != null)
        {
            CreateOrUpdatePresetMaterial(
                MatFolder + "/Mat_V3_LiteNoGrab.mat", liteShader, false,
                defaultArr, motion1K, defaultImp, 5.0f,
                VRCRainWindowShaderGUI.PresetKind.ClearFoggy,
                VRCRainWindowShaderGUI.SplashStyleKind.Balanced);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("[VRC Rain Window] 贴图导入设置与预设材质已刷新。");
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

    [MenuItem("Tools/VRChat Rain Window/导出 Release 安装包 (.unitypackage)", false, 40)]
    public static void ExportReleaseUnityPackage()
    {
        RefreshTexturesAndPresetMaterials();
        string defaultDir = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "..", "Releases"));
        Directory.CreateDirectory(defaultDir);
        string savePath = EditorUtility.SaveFilePanel(
            "导出 VRC Rain Window Release 安装包",
            defaultDir,
            "VRCRainWindow_v1.0.2",
            "unitypackage");

        if (string.IsNullOrEmpty(savePath))
            return;

        AssetDatabase.ExportPackage(RootFolder, savePath, ExportPackageOptions.Recurse);
        Debug.Log("[VRC Rain Window] 已导出 Release 安装包：" + savePath);
        EditorUtility.RevealInFinder(savePath);
    }

    // =========================================================================
    // Texture Importers & Helpers
    // =========================================================================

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
        ConfigureV3NativeFlowArrayImporter(VRCRainWindowShaderGUI.FlowMotion1KPath, 1, 5, 1024, 512);
        ConfigureV3ImpactImporter(impPath, use4K ? 4096 : 2048, use4K ? 2048 : 1024);

        Texture2DArray arr = AssetDatabase.LoadAssetAtPath<Texture2DArray>(arrPath);
        Texture2DArray motionArr = AssetDatabase.LoadAssetAtPath<Texture2DArray>(VRCRainWindowShaderGUI.FlowMotion1KPath);
        Texture2D imp = AssetDatabase.LoadAssetAtPath<Texture2D>(impPath);

        if (arr == null)
        {
            EditorUtility.DisplayDialog("切换失败", "未找到对应分辨率的贴图：" + arrPath, "确定");
            return;
        }

        int count = 0;
        foreach (Object obj in Selection.objects)
        {
            if (obj is Material m && m.HasProperty("_FlowRainArray"))
            {
                Undo.RecordObject(m, use4K ? "Switch Material to 4K" : "Switch Material to 2K");
                m.SetTexture("_FlowRainArray", arr);
                if (motionArr != null && m.HasProperty("_FlowMotionArray") && m.GetTexture("_FlowMotionArray") == null)
                    m.SetTexture("_FlowMotionArray", motionArr);
                if (imp != null && m.HasProperty("_ImpactSplashTex"))
                    m.SetTexture("_ImpactSplashTex", imp);
                VRCRainWindowShaderGUI.SyncAllKeywords(m);
                EditorUtility.SetDirty(m);
                count++;
            }
        }

        if (count == 0)
        {
            EditorUtility.DisplayDialog("未选中雨窗材质", "请在 Project 窗口先选中一个或多个 VRC Rain Window 材质球。", "确定");
        }
        else
        {
            AssetDatabase.SaveAssets();
            Debug.Log($"[VRC Rain Window] 已将 {count} 个材质球切换为 {(use4K ? "4K" : "2K")} 贴图。");
        }
    }

    private static Material CreateOrUpdatePresetMaterial(
        string assetPath,
        Shader shader,
        bool isGrabPass,
        Texture2DArray flowArr,
        Texture2DArray motionArr,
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
        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0.0f);
        VRCRainWindowShaderGUI.ApplyPreset(mat, glassPreset, isGrabPass);
        VRCRainWindowShaderGUI.ApplySplashStyle(mat, splashStyle);
        VRCRainWindowShaderGUI.SetCoordKeyword(mat, 2);
        mat.SetFloat("_RainLevel", rainLevel);
        mat.SetFloat("_RainScale", 0.72f);
        mat.SetFloat("_FlowStrength", 1.0f);
        mat.SetFloat("_FlowNormalScale", 1.28f);
        mat.SetFloat("_FlowSpeedScale", 1.0f);
        mat.SetFloat("_FlowLayerBias", 0.0f);
        mat.SetFloat("_FlipbookFrameBlend", 1.0f);
        if (mat.HasProperty("_FlowOpticalFlow")) mat.SetFloat("_FlowOpticalFlow", 1.0f);
        if (mat.HasProperty("_FlowMotionScale")) mat.SetFloat("_FlowMotionScale", 1.0f);

        if (flowArr != null && mat.HasProperty("_FlowRainArray"))
            mat.SetTexture("_FlowRainArray", flowArr);
        if (motionArr != null && mat.HasProperty("_FlowMotionArray"))
            mat.SetTexture("_FlowMotionArray", motionArr);
        if (impactTex != null && mat.HasProperty("_ImpactSplashTex"))
            mat.SetTexture("_ImpactSplashTex", impactTex);

        VRCRainWindowShaderGUI.SyncAllKeywords(mat);
        EditorUtility.SetDirty(mat);
        return mat;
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

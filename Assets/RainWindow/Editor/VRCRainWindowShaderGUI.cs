using System.IO;
using UnityEditor;
using UnityEngine;

public class VRCRainWindowShaderGUI : ShaderGUI
{
    public const string V3TextureRoot = "Assets/RainWindow/Textures/HoudiniRain_V3";
    public const string FlowArray2KPath = V3TextureRoot + "/2K/Tex_FlowRainArray_2K.png";
    public const string FlowArray4KPath = V3TextureRoot + "/4K/Tex_FlowRainArray_4K.png";
    public const string FlowMotion1KPath = V3TextureRoot + "/Tex_FlowMotionArray_1K.png";
    public const string Impact2KPath = V3TextureRoot + "/2K/Tex_ImpactSplash_2K.png";
    public const string Impact4KPath = V3TextureRoot + "/4K/Tex_ImpactSplash_4K.png";

    private static readonly string[] kFlowTierNames =
    {
        "L1 微雨", "L2 小雨", "L3 中雨", "L4 大雨", "L5 暴雨"
    };

    private static readonly float[] kFlowIntrinsicFPS = { 11.0f, 14.0f, 17.5f, 21.5f, 25.5f };

    private static readonly string[] kGlassPatternLabels =
    {
        "纯平玻璃 (Flat)",
        "钢化微纹 (Tempered)",
        "长虹竖纹 (Fluted)",
        "十字方格 (Cross Ribbed)",
        "水波纹 (Water Ripple)",
        "空心玻璃砖 (Glass Block)"
    };

    private static readonly string[] kCoordModeLabels =
    {
        "模型 UV (Mesh UV)",
        "按物体缩放自适应 (ObjectScale UV)",
        "世界坐标投影 (推荐 · 自动对齐重力)"
    };

    private static readonly string[] kBlurQualityLabels =
    {
        "关闭", "4-Tap (轻量)", "8-Tap (均衡)", "16-Tap (细腻)"
    };

    private static readonly string[] kImpactQualityLabels =
    {
        "单层 (轻量)", "双层 (推荐)", "三层 (密集)"
    };

    public enum PresetKind
    {
        ClearFoggy,
        HeavyFrosted,
        Stormy,
        FlutedReeded,
        HammeredDichroic,
        HollowGlassBlock
    }

    public enum SplashStyleKind
    {
        Realistic,
        Balanced,
        Cinematic
    }

    public override void AssignNewShaderToMaterial(Material material, Shader oldShader, Shader newShader)
    {
        base.AssignNewShaderToMaterial(material, oldShader, newShader);
        if (material == null) return;

        material.renderQueue = 3050;
        if (material.HasProperty("_Cull"))
            material.SetFloat("_Cull", 0.0f);
        if (material.HasProperty("_COORD_MODE"))
            material.SetFloat("_COORD_MODE", 2.0f);

        TryAutoAssignDefaultTextures(material);
        SyncAllKeywords(material);
    }

    public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] props)
    {
        Material mat = materialEditor.target as Material;
        if (mat == null)
        {
            base.OnGUI(materialEditor, props);
            return;
        }

        bool isGrabPass = mat.shader != null && mat.shader.name.Contains("GrabPass");

        EditorGUI.BeginChangeCheck();

        DrawTopToolbar(materialEditor, mat, isGrabPass);
        DrawRainLevelBar(materialEditor, props, mat);

        EditorGUILayout.Space(4);

        // 1. 玻璃表面
        if (DrawSectionHeader("GlassSurface", "玻璃表面", true))
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            DrawPopupProp(materialEditor, props, "_GLASS_PATTERN", "表面类型", kGlassPatternLabels,
                "选择玻璃几何表面：纯平、钢化微滚波、长虹竖纹、十字方格、连续水波纹或空心玻璃砖。");

            int patMode = mat.HasProperty("_GLASS_PATTERN") ? Mathf.RoundToInt(mat.GetFloat("_GLASS_PATTERN")) : 0;
            if (patMode > 0)
            {
                EditorGUI.indentLevel++;
                DrawProp(materialEditor, props, "_GlassPatternStrength", "纹路深度", "控制压花或波浪法线折射幅度；普通钢化清玻建议 0.08~0.16。");
                DrawProp(materialEditor, props, "_GlassPatternScale", "纹路密度", "每米重复密度倍率。");
                DrawProp(materialEditor, props, "_GlassPatternAngle", "旋转角度", "0° 为竖向条纹，90° 为横向条纹。");
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.Space(2);
            DrawSingleLineTexColor(materialEditor, props, "_MainTex", "_GlassTint", "底色与贴图", "玻璃透射滤光底色与可选脏迹贴图。");
            EditorGUI.indentLevel++;
            MaterialProperty mainTexProp = FindProperty("_MainTex", props, false);
            if (mainTexProp != null && mainTexProp.textureValue != null)
                materialEditor.TextureScaleOffsetProperty(mainTexProp);
            DrawProp(materialEditor, props, "_GlassAlpha", "底色浓度", "玻璃底色遮盖比例。");
            DrawProp(materialEditor, props, "_GlassRoughness", "基础粗糙度", "影响玻璃表面环境反射的模糊度。");
            EditorGUI.indentLevel--;

            DrawProp(materialEditor, props, "_GlassEdgeTint", "斜视厚边体色", "模拟厚玻璃掠射角下的青碧色/茶色体吸收（Alpha 控制强度）。");
            if (mat.HasProperty("_GlassEdgeTint") && mat.GetColor("_GlassEdgeTint").a > 0.005f)
            {
                EditorGUI.indentLevel++;
                DrawProp(materialEditor, props, "_GlassEdgePower", "斜视衰减指数", "数值越大，体色越集中在侧面掠射角。");
                EditorGUI.indentLevel--;
            }

            DrawProp(materialEditor, props, "_DoublePaneOffset", "双层内壁重影", "模拟双层中空玻璃内侧的第二道微弱错位反射。");
            DrawProp(materialEditor, props, "_IridescenceStrength", "珠光镀膜强度", "掠射角下的低饱和薄膜干涉珠光反射。");
            if (mat.HasProperty("_IridescenceStrength") && mat.GetFloat("_IridescenceStrength") > 0.005f)
            {
                EditorGUI.indentLevel++;
                DrawProp(materialEditor, props, "_IridescenceScale", "镀膜色相偏移", "调整干涉光谱色相位置。");
                EditorGUI.indentLevel--;
            }

            DrawProp(materialEditor, props, "_CornerGrime", "窗框边缘微垢", "窗框四角与底边的轻微粗糙旧化，雨水滑过处会减弱。");
            EditorGUILayout.EndVertical();
        }

        // 2. 磨砂与水雾
        if (DrawSectionHeader("FrostAndFog", "磨砂与水雾", true))
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            if (isGrabPass)
            {
                DrawPopupProp(materialEditor, props, "_BLUR_QUALITY", "模糊采样档位", kBlurQualityLabels,
                    "磨砂与水雾共用的圆盘散景采样点数。");
            }

            DrawProp(materialEditor, props, "_FrostBlur", isGrabPass ? "常驻磨砂强度" : "常驻磨砂雾度", "不会被雨水擦除的喷砂毛玻璃模糊半径。");
            bool hasFrost = (mat.HasProperty("_FrostBlur") && mat.GetFloat("_FrostBlur") > 0.0005f)
                         || (mat.HasProperty("_GLASS_PATTERN") && Mathf.RoundToInt(mat.GetFloat("_GLASS_PATTERN")) == 5);
            if (hasFrost)
            {
                EditorGUI.indentLevel++;
                DrawProp(materialEditor, props, "_FrostGrain", "喷砂细颗粒", "为磨砂表面叠加细腻颗粒折射。");
                if (isGrabPass)
                {
                    DrawProp(materialEditor, props, "_BlurAnisotropy", "拉丝方向", "-1 为横向拉丝模糊，0 为均匀圆散景，+1 为竖向拉丝光柱。");
                }
                DrawProp(materialEditor, props, "_WetClearFactor", "落水浸润通透", "水珠覆盖在毛玻璃上时恢复清晰透光的比例。");
                DrawProp(materialEditor, props, "_FrostBacklightGlow", "逆光漫射亮度", "背对主光源时，干磨砂区域的透光柔化亮度。");
                if (isGrabPass)
                {
                    DrawProp(materialEditor, props, "_DepthGuard", "深度防渗色与景深", "需相机提供深度图。开启后可阻挡前景渗色，并实现近处清晰、远处模糊。");
                    if (mat.HasProperty("_DepthGuard") && mat.GetFloat("_DepthGuard") > 0.5f)
                    {
                        EditorGUI.indentLevel++;
                        DrawProp(materialEditor, props, "_BlurDepthScale", "远近虚实对比", "紧贴玻璃后方的物体保持清晰，越远越模糊。");
                        EditorGUI.indentLevel--;
                    }
                }
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.Space(2);
            DrawProp(materialEditor, props, "_FogBlur", isGrabPass ? "表面水雾强度" : "表面水雾浓度", "凝结在玻璃表面的水汽，会被滑落水珠擦出清晰轨迹。");
            if (mat.HasProperty("_FogBlur") && mat.GetFloat("_FogBlur") > 0.0005f)
            {
                EditorGUI.indentLevel++;
                DrawProp(materialEditor, props, "_FogTint", "水雾散射色", "水雾与磨砂散射色调；GrabPass 下建议保持较低 Alpha（0.05~0.14）。");
                DrawProp(materialEditor, props, "_WipeStrength", "水痕擦除比例", "水流滑过处清除水雾的程度。");
                DrawProp(materialEditor, props, "_WipeWetReflectBoost", "湿痕反光补偿", "提亮刚擦过水痕处的镜面反射，避免水痕发灰。");
                DrawProp(materialEditor, props, "_RainFogLink", "随雨势起雾", "让水雾浓度随雨势等级自动增减。");
                DrawProp(materialEditor, props, "_EdgeFog", "窗框四周结雾", "在 UV 边缘自动加重冷凝水汽。");
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.Space(2);
            DrawSingleLineTex(materialEditor, props, "_FrostMask", "局部磨砂/水雾遮罩 (R)", "R 通道控制局部起雾或磨砂区域。");
            EditorGUILayout.EndVertical();
        }

        // 3. 雨水与水花
        if (DrawSectionHeader("RainAndSplash", "雨水与水花", true))
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            DrawPopupProp(materialEditor, props, "_COORD_MODE", "坐标方式", kCoordModeLabels,
                "默认推荐世界坐标投影，不受模型 UV 旋转、图集裁切或 Plane 缩放影响；移动载具车窗可切回 UV 模式。");

            DrawProp(materialEditor, props, "_RainSpeed", "全局速度", "整体雨水播放速度倍率。");
            DrawProp(materialEditor, props, "_RainScale", "整体缩放", "数值越大，玻璃上的水滴分布越细密。");
            DrawProp(materialEditor, props, "_RainAspect", "横向比例", "手动微调水平宽窄比例。");
            DrawProp(materialEditor, props, "_RainAngle", "重力倾角", "适用于倾斜天窗或常驻斜风。");

            DrawProp(materialEditor, props, "_WindGustStrength", "阵风偏摆", "随时间起伏的阵风斜吹幅度，已有水痕不会跟随晃动。");
            if (mat.HasProperty("_WindGustStrength") && mat.GetFloat("_WindGustStrength") > 0.005f)
            {
                EditorGUI.indentLevel++;
                DrawProp(materialEditor, props, "_WindGustSpeed", "阵风频率", "阵风强弱交替的节奏快慢。");
                EditorGUI.indentLevel--;
            }

            DrawFadeRangeRow(materialEditor, props);

            EditorGUILayout.Space(4);
            DrawV3FlowAndImpactSubsections(materialEditor, props, mat);
            EditorGUILayout.EndVertical();
        }

        // 4. 折射与光照
        if (DrawSectionHeader("OpticsAndLight", "折射与光照", true))
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            if (isGrabPass)
            {
                DrawProp(materialEditor, props, "_Refraction", "折射强度", "水滴与压花玻璃对背景画面的折射偏移量。");
                DrawProp(materialEditor, props, "_DistanceRefractScale", "远距折射收敛", "防止远处观看时折射幅度过大产生噪点。");
                DrawProp(materialEditor, props, "_ChromaticToggle", "水珠色散", "在水滴折射边缘分离微弱红蓝光谱。");
                if (mat.HasProperty("_ChromaticToggle") && mat.GetFloat("_ChromaticToggle") > 0.5f)
                {
                    EditorGUI.indentLevel++;
                    DrawProp(materialEditor, props, "_ChromaticAberration", "色散幅度", "红蓝通道偏移比例，建议 0.04~0.10。");
                    EditorGUI.indentLevel--;
                }
                EditorGUILayout.Space(2);
            }

            DrawProp(materialEditor, props, "_DropEdgeDarken", "水珠外缘暗环", "水滴接触角暗边，增强在明亮天空背景前的轮廓感。");
            DrawProp(materialEditor, props, "_DropInnerGlint", "下缘内反光", "水滴底部因重力和全内反射汇聚的亮弧。");
            DrawProp(materialEditor, props, "_DropRimBoost", "环境光亮边", "无直射光时由场景球谐环境光提供的水珠光泽。");

            EditorGUILayout.Space(2);
            DrawProp(materialEditor, props, "_ReflectionStrength", "环境反射强度", "采样场景 Reflection Probe（支持盒投影 Box Projection）。");
            DrawProp(materialEditor, props, "_FresnelPower", "菲涅尔指数", "控制正视与斜视反射强弱过渡。");
            DrawProp(materialEditor, props, "_FresnelBias", "正面基础反射", "垂直正视玻璃时的最低反射率。");

            EditorGUILayout.Space(2);
            DrawProp(materialEditor, props, "_DropSpecular", "直接光高光", "平行光及点光源/聚光灯在水滴上的高光强度。");
            DrawProp(materialEditor, props, "_DropSpecPower", "高光锐度", "水滴高光点的聚拢程度。");
            EditorGUILayout.EndVertical();
        }

        // 5. 渲染状态
        if (DrawSectionHeader("RenderStates", "渲染状态与排序", false))
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            DrawProp(materialEditor, props, "_Cull", "剔除模式", "Off 为正反双面可见；Back 为仅正面可见。");
            DrawProp(materialEditor, props, "_ZWrite", "深度写入", "半透明窗户通常保持 Off。");
            if (isGrabPass)
            {
                DrawProp(materialEditor, props, "_MaxGrabHDR", "抓屏 HDR 上限", "限制窗外超高亮体积云或发光体的采样峰值，防止闪烁与黑块。");
            }

            EditorGUILayout.Space(2);
            materialEditor.RenderQueueField();
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel("常用队列");
            if (GUILayout.Button("3000 标准透明", EditorStyles.miniButtonLeft))
                SetRenderQueue(materialEditor, 3000);
            if (GUILayout.Button("3050 云层之后 (默认)", EditorStyles.miniButtonMid))
                SetRenderQueue(materialEditor, 3050);
            if (GUILayout.Button("3150 高层透明", EditorStyles.miniButtonRight))
                SetRenderQueue(materialEditor, 3150);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(2);
            materialEditor.EnableInstancingField();
            EditorGUILayout.EndVertical();
        }

        if (EditorGUI.EndChangeCheck())
        {
            foreach (Object obj in materialEditor.targets)
            {
                if (obj is Material m)
                {
                    SyncAllKeywords(m);
                    EditorUtility.SetDirty(m);
                }
            }
        }
    }

    // =========================================================================
    // Sub-drawers
    // =========================================================================

    private static void DrawTopToolbar(MaterialEditor editor, Material mat, bool isGrabPass)
    {
        EditorGUILayout.BeginHorizontal();
        GUILayout.Label(isGrabPass ? "VRC Rain Window · GrabPass" : "VRC Rain Window · Lite", EditorStyles.boldLabel);
        GUILayout.FlexibleSpace();

        Texture curArr = mat.HasProperty("_FlowRainArray") ? mat.GetTexture("_FlowRainArray") : null;
        bool is4K = curArr != null && curArr.name.Contains("4K");

        if (GUILayout.Toggle(!is4K, new GUIContent("2K", "切换为 2K 水流与水花贴图（省显存，推荐常规场景）"), EditorStyles.miniButtonLeft, GUILayout.Width(32)) && is4K)
            AssignV3ResolutionPack(editor, false);
        if (GUILayout.Toggle(is4K, new GUIContent("4K", "切换为 4K 水流与水花贴图（适合近景落地窗特写）"), EditorStyles.miniButtonRight, GUILayout.Width(32)) && !is4K)
            AssignV3ResolutionPack(editor, true);

        GUILayout.Space(4);

        if (EditorGUILayout.DropdownButton(new GUIContent("快速预设"), FocusType.Passive, EditorStyles.miniPullDown, GUILayout.Width(72)))
        {
            GenericMenu menu = new GenericMenu();
            menu.AddItem(new GUIContent("钢化清玻 · 微雾"), false, () => ApplyPresetAll(editor, PresetKind.ClearFoggy, isGrabPass));
            menu.AddItem(new GUIContent("喷砂毛玻璃 · 景深柔光"), false, () => ApplyPresetAll(editor, PresetKind.HeavyFrosted, isGrabPass));
            menu.AddItem(new GUIContent("狂风暴雨 · 色散急流"), false, () => ApplyPresetAll(editor, PresetKind.Stormy, isGrabPass));
            menu.AddSeparator("");
            menu.AddItem(new GUIContent("艺术玻璃/长虹竖纹"), false, () => ApplyPresetAll(editor, PresetKind.FlutedReeded, isGrabPass));
            menu.AddItem(new GUIContent("艺术玻璃/流光水波纹"), false, () => ApplyPresetAll(editor, PresetKind.HammeredDichroic, isGrabPass));
            menu.AddItem(new GUIContent("艺术玻璃/空心玻璃砖"), false, () => ApplyPresetAll(editor, PresetKind.HollowGlassBlock, isGrabPass));
            menu.ShowAsContext();
        }
        EditorGUILayout.EndHorizontal();
    }

    private static void DrawRainLevelBar(MaterialEditor editor, MaterialProperty[] props, Material mat)
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        DrawProp(editor, props, "_LinkVRCRainWeather", "跟随心雨", "心雨控制器启用时，雨滴与水雾跟随全局雨量。");
        bool linked = mat.HasProperty("_LinkVRCRainWeather") && mat.GetFloat("_LinkVRCRainWeather") > 0.5f;
        DrawProp(editor, props, "_RainLevel", linked ? "无心雨时的雨势 (0 - 10)" : "雨势等级 (0 - 10)", "0 为晴天无雨，10 为暴雨。");
            if (linked)
                EditorGUILayout.HelpBox("请将玻璃物体放到 TransparentFX 层，避免雨雪系统的屋顶相机拍到它。玻璃顶需要另设遮挡网格。", MessageType.Info);

        if (!linked && mat.HasProperty("_RainLevel"))
        {
            float lvl = Mathf.Clamp(mat.GetFloat("_RainLevel"), 0f, 10f);
            string status;
            if (lvl <= 0.01f)
            {
                status = "当前状态：晴天（雨水采样已休眠）";
            }
            else
            {
                float bias = mat.HasProperty("_FlowLayerBias") ? mat.GetFloat("_FlowLayerBias") : 0f;
                float speedMult = mat.HasProperty("_FlowSpeedScale") ? mat.GetFloat("_FlowSpeedScale") : 1f;
                float globalSpeed = mat.HasProperty("_RainSpeed") ? mat.GetFloat("_RainSpeed") : 1f;

                float normLvl = Mathf.Clamp01((lvl - 0.5f) / 9.5f);
                float layerPos = Mathf.Clamp(normLvl * 4.0f + bias, 0.0f, 4.0f);
                int sliceA = Mathf.FloorToInt(layerPos);
                int sliceB = Mathf.Min(sliceA + 1, 4);
                float w = layerPos - sliceA;
                float fps = Mathf.Lerp(kFlowIntrinsicFPS[sliceA], kFlowIntrinsicFPS[sliceB], w) * speedMult * globalSpeed;

                if (w < 0.01f || sliceA == sliceB)
                {
                    status = $"水流层：{kFlowTierNames[sliceA]}  ·  {fps:F1} FPS";
                }
                else
                {
                    int pctA = Mathf.RoundToInt((1f - w) * 100f);
                    status = $"水流层：{kFlowTierNames[sliceA]} {pctA}% + {kFlowTierNames[sliceB]} {100 - pctA}%  ·  {fps:F1} FPS";
                }
            }
            EditorGUILayout.LabelField(status, EditorStyles.miniLabel);
        }
        EditorGUILayout.EndVertical();
    }

    private static void DrawV3FlowAndImpactSubsections(MaterialEditor editor, MaterialProperty[] props, Material mat)
    {
        // 水流层
        EditorGUILayout.LabelField("连续水流层 (5-Slice 2DArray)", EditorStyles.boldLabel);
        Texture flowArr = mat.HasProperty("_FlowRainArray") ? mat.GetTexture("_FlowRainArray") : null;
        if (flowArr == null)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.HelpBox("未指定水流数组贴图。", MessageType.Warning);
            if (GUILayout.Button("自动绑定 2K", GUILayout.Width(84), GUILayout.Height(38)))
            {
                VRCRainWindowDemoBuilder.EnsureTexturesConfigured();
                AssignV3ResolutionPack(editor, false);
            }
            EditorGUILayout.EndHorizontal();
        }

        DrawSingleLineTex(editor, props, "_FlowRainArray", "水流数组贴图", "5 层循环水流贴图（R/G=法线，B=擦雾轨迹，A=水滴高度）。");
        EditorGUI.indentLevel++;
        DrawProp(editor, props, "_FlowStrength", "水流强度", "控制连续水流的可见度与凹凸权重。");
        DrawProp(editor, props, "_FlowNormalScale", "法线深度", "水流折射与高光的立体厚度。");
        DrawProp(editor, props, "_FlowSpeedScale", "流速倍率", "单独调整水流播放快慢。");
        DrawProp(editor, props, "_FlowLayerBias", "流态偏移", "在不改变雨量的前提下向稀疏(-4)或密集(+4)层级偏移。");
        DrawProp(editor, props, "_FlowWipeFeather", "水痕羽化", "柔化水流擦除雾气的边缘过渡。");
        DrawProp(editor, props, "_FlipbookEdgeSharpness", "水滴边缘锐度", "调整水流轮廓的清晰度。");
        DrawProp(editor, props, "_FlipbookFrameBlend", "帧间插值", "慢速播放时平滑相邻序列帧。");
        bool frameBlendOn = !mat.HasProperty("_FlipbookFrameBlend") || mat.GetFloat("_FlipbookFrameBlend") > 0.5f;
        if (frameBlendOn && mat.HasProperty("_FlowOpticalFlow"))
        {
            DrawProp(editor, props, "_FlowOpticalFlow", "光流慢放补帧", "采样 Houdini 烘焙的运动矢量数组对相邻帧做位移补偿，调低流速慢放时消除重影与跳帧。");
            if (mat.GetFloat("_FlowOpticalFlow") > 0.5f)
            {
                EditorGUI.indentLevel++;
                Texture motionArr = mat.HasProperty("_FlowMotionArray") ? mat.GetTexture("_FlowMotionArray") : null;
                if (motionArr == null)
                {
                    EditorGUILayout.BeginHorizontal();
                    EditorGUILayout.HelpBox("未指定光流数组贴图（不指定将自动退回普通帧混合）。", MessageType.Info);
                    if (GUILayout.Button("自动绑定", GUILayout.Width(68), GUILayout.Height(36)))
                    {
                        VRCRainWindowDemoBuilder.EnsureTexturesConfigured();
                        Texture2DArray mvArr = AssetDatabase.LoadAssetAtPath<Texture2DArray>(FlowMotion1KPath);
                        if (mvArr != null)
                        {
                            Undo.RecordObjects(editor.targets, "Assign Optical Flow Array");
                            foreach (Object obj in editor.targets)
                            {
                                if (obj is Material m && m.HasProperty("_FlowMotionArray"))
                                {
                                    m.SetTexture("_FlowMotionArray", mvArr);
                                    SyncAllKeywords(m);
                                    EditorUtility.SetDirty(m);
                                }
                            }
                        }
                    }
                    EditorGUILayout.EndHorizontal();
                }
                DrawSingleLineTex(editor, props, "_FlowMotionArray", "光流数组贴图", "5 层 1K 运动矢量贴图（R/G=逐帧位移，B=动态水滴掩码，2K/4K 通用）。");
                DrawProp(editor, props, "_FlowMotionScale", "光流补偿强度", "默认 1.0 精确匹配烘焙物理位移；可按需微调。");
                EditorGUI.indentLevel--;
            }
        }
        EditorGUI.indentLevel--;

        EditorGUILayout.Space(4);

        // 拍打水花层
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("随机拍打与滑落层", EditorStyles.boldLabel);
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("克制写实", EditorStyles.miniButtonLeft, GUILayout.Width(58)))
            ApplySplashStyleAll(editor, SplashStyleKind.Realistic);
        if (GUILayout.Button("均衡", EditorStyles.miniButtonMid, GUILayout.Width(42)))
            ApplySplashStyleAll(editor, SplashStyleKind.Balanced);
        if (GUILayout.Button("强水花", EditorStyles.miniButtonRight, GUILayout.Width(50)))
            ApplySplashStyleAll(editor, SplashStyleKind.Cinematic);
        EditorGUILayout.EndHorizontal();

        DrawPopupProp(editor, props, "_IMPACT_QUALITY", "叠加层数", kImpactQualityLabels, "控制同时叠算的随机拍打网格层数。");
        DrawSingleLineTex(editor, props, "_ImpactSplashTex", "拍打水花图集", "4 变体 × 16 帧微距水滴撞击贴图。");

        EditorGUI.indentLevel++;
        DrawProp(editor, props, "_ImpactStrength", "拍打层强度", "控制撞击水花与新增挂珠的总体权重。");
        DrawProp(editor, props, "_ImpactDensity", "分布密度", "单位面积内落点的密集程度。");
        DrawProp(editor, props, "_ImpactScale", "水滴尺寸", "单颗撞击雨滴与水花的大小。");
        DrawProp(editor, props, "_ImpactRate", "拍打频率", "新雨滴落到玻璃上的快慢。");
        DrawProp(editor, props, "_ImpactSlideChance", "拍打后滑落率", "雨滴撞击后继续向下滑行的概率（天窗可设为 0）。");
        if (mat.HasProperty("_ImpactSlideChance") && mat.GetFloat("_ImpactSlideChance") > 0.01f)
        {
            EditorGUI.indentLevel++;
            DrawProp(editor, props, "_ImpactSlideLength", "滑落行程", "单颗水滴向下滑行的距离倍率。");
            EditorGUI.indentLevel--;
        }

        bool showAdv = SessionState.GetBool("VRCRainWindow_FoldImpactAdv", false);
        bool nextAdv = EditorGUILayout.Foldout(showAdv, "细分水花参数", true);
        if (nextAdv != showAdv)
            SessionState.SetBool("VRCRainWindow_FoldImpactAdv", nextAdv);

        if (nextAdv)
        {
            EditorGUI.indentLevel++;
            DrawProp(editor, props, "_ImpactSplashBoost", "水花溅射幅度", "控制撞击瞬间的放射水花明显程度。");
            DrawProp(editor, props, "_ImpactRippleRefract", "瞬间冲击折射", "撞击炸开瞬间的额外折射倍率。");
            DrawProp(editor, props, "_ImpactSplashDuration", "水花持续占比", "数值越小拍打越干脆，越大越接近慢动作。");
            DrawProp(editor, props, "_ImpactHoldRatio", "挂珠停留时长", "水滴落定后在玻璃上停留的时间比例。");
            DrawProp(editor, props, "_ImpactCluster", "分布疏密留白", "模拟阵雨在玻璃表面自然成片聚集的留白感。");
            DrawProp(editor, props, "_FlowEatImpact", "水流冲刷旧珠", "连续水流经过时带走旧挂珠的比例。");
            EditorGUI.indentLevel--;
        }
        EditorGUI.indentLevel--;
    }

    private static void DrawFadeRangeRow(MaterialEditor editor, MaterialProperty[] props)
    {
        MaterialProperty pStart = FindProperty("_RainFadeStart", props, false);
        MaterialProperty pEnd = FindProperty("_RainFadeEnd", props, false);
        if (pStart == null || pEnd == null) return;

        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.PrefixLabel(new GUIContent("远距淡出 (m)", "超出结束距离后自动跳过雨水贴图与水花计算。"));
        float prevLabelW = EditorGUIUtility.labelWidth;
        EditorGUIUtility.labelWidth = 30f;
        EditorGUI.BeginChangeCheck();
        float startVal = EditorGUILayout.FloatField("起始", pStart.floatValue);
        float endVal = EditorGUILayout.FloatField("结束", pEnd.floatValue);
        if (EditorGUI.EndChangeCheck())
        {
            pStart.floatValue = Mathf.Max(0f, startVal);
            pEnd.floatValue = Mathf.Max(pStart.floatValue + 0.5f, endVal);
        }
        EditorGUIUtility.labelWidth = prevLabelW;
        EditorGUILayout.EndHorizontal();
    }

    private static bool DrawSectionHeader(string stateKey, string title, bool defaultOpen)
    {
        string fullKey = "VRCRainWindow_Sec_" + stateKey;
        bool isOpen = SessionState.GetBool(fullKey, defaultOpen);

        EditorGUILayout.Space(2);
        Rect rect = GUILayoutUtility.GetRect(16f, 22f, GUILayout.ExpandWidth(true));
        Color bg = EditorGUIUtility.isProSkin
            ? new Color(0.18f, 0.19f, 0.21f, 1.0f)
            : new Color(0.82f, 0.84f, 0.86f, 1.0f);
        Color line = EditorGUIUtility.isProSkin
            ? new Color(0.30f, 0.32f, 0.35f, 1.0f)
            : new Color(0.65f, 0.67f, 0.70f, 1.0f);

        EditorGUI.DrawRect(rect, bg);
        EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, 1f), line);

        Rect foldRect = new Rect(rect.x + 4f, rect.y + 2f, rect.width - 8f, rect.height - 4f);
        bool nextOpen = EditorGUI.Foldout(foldRect, isOpen, title, true, EditorStyles.boldLabel);
        if (nextOpen != isOpen)
            SessionState.SetBool(fullKey, nextOpen);

        return nextOpen;
    }

    private static void DrawProp(MaterialEditor editor, MaterialProperty[] props, string name, string label, string tooltip = "")
    {
        MaterialProperty p = FindProperty(name, props, false);
        if (p != null)
            editor.ShaderProperty(p, new GUIContent(label, tooltip));
    }

    private static void DrawPopupProp(MaterialEditor editor, MaterialProperty[] props, string name, string label, string[] options, string tooltip = "")
    {
        MaterialProperty p = FindProperty(name, props, false);
        if (p == null) return;

        int cur = Mathf.Clamp(Mathf.RoundToInt(p.floatValue), 0, options.Length - 1);
        EditorGUI.BeginChangeCheck();
        EditorGUI.showMixedValue = p.hasMixedValue;
        int next = EditorGUILayout.Popup(new GUIContent(label, tooltip), cur, options);
        EditorGUI.showMixedValue = false;
        if (EditorGUI.EndChangeCheck())
            p.floatValue = next;
    }

    private static void DrawSingleLineTex(MaterialEditor editor, MaterialProperty[] props, string texName, string label, string tooltip = "")
    {
        MaterialProperty texProp = FindProperty(texName, props, false);
        if (texProp != null)
            editor.TexturePropertySingleLine(new GUIContent(label, tooltip), texProp);
    }

    private static void DrawSingleLineTexColor(MaterialEditor editor, MaterialProperty[] props, string texName, string colorName, string label, string tooltip = "")
    {
        MaterialProperty texProp = FindProperty(texName, props, false);
        MaterialProperty colProp = FindProperty(colorName, props, false);
        if (texProp != null && colProp != null)
            editor.TexturePropertySingleLine(new GUIContent(label, tooltip), texProp, colProp);
        else if (texProp != null)
            editor.TexturePropertySingleLine(new GUIContent(label, tooltip), texProp);
    }

    // =========================================================================
    // Presets & Keyword Synchronization
    // =========================================================================

    private static void TryAutoAssignDefaultTextures(Material mat)
    {
        if (mat == null) return;
        if (mat.HasProperty("_FlowRainArray") && mat.GetTexture("_FlowRainArray") == null)
        {
            Texture2DArray arr = AssetDatabase.LoadAssetAtPath<Texture2DArray>(FlowArray2KPath);
            if (arr != null) mat.SetTexture("_FlowRainArray", arr);
        }
        if (mat.HasProperty("_FlowMotionArray") && mat.GetTexture("_FlowMotionArray") == null)
        {
            Texture2DArray mvArr = AssetDatabase.LoadAssetAtPath<Texture2DArray>(FlowMotion1KPath);
            if (mvArr != null) mat.SetTexture("_FlowMotionArray", mvArr);
        }
        if (mat.HasProperty("_ImpactSplashTex") && mat.GetTexture("_ImpactSplashTex") == null)
        {
            Texture2D imp = AssetDatabase.LoadAssetAtPath<Texture2D>(Impact2KPath);
            if (imp != null) mat.SetTexture("_ImpactSplashTex", imp);
        }
    }

    private static void ApplyPresetAll(MaterialEditor editor, PresetKind kind, bool isGrabPass)
    {
        Undo.RecordObjects(editor.targets, "Apply Rain Window Preset");
        foreach (Object obj in editor.targets)
        {
            ApplyPreset(obj as Material, kind, isGrabPass);
        }
    }

    public static void ApplySplashStyleAll(MaterialEditor editor, SplashStyleKind style)
    {
        Undo.RecordObjects(editor.targets, "Apply Rain Splash Style");
        foreach (Object obj in editor.targets)
        {
            ApplySplashStyle(obj as Material, style);
        }
    }

    public static void ApplySplashStyle(Material mat, SplashStyleKind style)
    {
        if (mat == null) return;
        switch (style)
        {
            case SplashStyleKind.Realistic:
                SetImpactQualityKeyword(mat, 1);
                mat.SetFloat("_ImpactStrength", 1.05f);
                mat.SetFloat("_ImpactDensity", 0.92f);
                mat.SetFloat("_ImpactScale", 0.90f);
                mat.SetFloat("_ImpactRate", 1.05f);
                mat.SetFloat("_ImpactSplashBoost", 0.72f);
                mat.SetFloat("_ImpactRippleRefract", 0.72f);
                mat.SetFloat("_ImpactSplashDuration", 0.075f);
                mat.SetFloat("_ImpactHoldRatio", 1.05f);
                mat.SetFloat("_ImpactCluster", 0.62f);
                mat.SetFloat("_FlowEatImpact", 0.85f);
                mat.SetFloat("_ImpactSlideChance", 0.42f);
                mat.SetFloat("_ImpactSlideLength", 0.92f);
                mat.SetFloat("_DropInnerGlint", 0.50f);
                break;

            case SplashStyleKind.Balanced:
                SetImpactQualityKeyword(mat, 1);
                mat.SetFloat("_ImpactStrength", 1.20f);
                mat.SetFloat("_ImpactDensity", 1.08f);
                mat.SetFloat("_ImpactScale", 1.02f);
                mat.SetFloat("_ImpactRate", 1.15f);
                mat.SetFloat("_ImpactSplashBoost", 1.20f);
                mat.SetFloat("_ImpactRippleRefract", 1.00f);
                mat.SetFloat("_ImpactSplashDuration", 0.095f);
                mat.SetFloat("_ImpactHoldRatio", 0.95f);
                mat.SetFloat("_ImpactCluster", 0.55f);
                mat.SetFloat("_FlowEatImpact", 0.80f);
                mat.SetFloat("_ImpactSlideChance", 0.56f);
                mat.SetFloat("_ImpactSlideLength", 1.05f);
                mat.SetFloat("_DropInnerGlint", 0.62f);
                break;

            case SplashStyleKind.Cinematic:
                SetImpactQualityKeyword(mat, 2);
                mat.SetFloat("_ImpactStrength", 1.40f);
                mat.SetFloat("_ImpactDensity", 1.28f);
                mat.SetFloat("_ImpactScale", 1.16f);
                mat.SetFloat("_ImpactRate", 1.32f);
                mat.SetFloat("_ImpactSplashBoost", 1.80f);
                mat.SetFloat("_ImpactRippleRefract", 1.40f);
                mat.SetFloat("_ImpactSplashDuration", 0.125f);
                mat.SetFloat("_ImpactHoldRatio", 0.82f);
                mat.SetFloat("_ImpactCluster", 0.46f);
                mat.SetFloat("_FlowEatImpact", 0.75f);
                mat.SetFloat("_ImpactSlideChance", 0.72f);
                mat.SetFloat("_ImpactSlideLength", 1.25f);
                mat.SetFloat("_DropInnerGlint", 0.85f);
                break;
        }
        EditorUtility.SetDirty(mat);
    }

    public static void ApplyPreset(Material mat, PresetKind kind, bool isGrabPass)
    {
        if (mat == null) return;

        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0.0f);
        mat.SetFloat("_DropEdgeDarken", 0.28f);
        mat.SetFloat("_DropInnerGlint", 0.58f);
        mat.SetFloat("_FlowWipeFeather", 0.68f);
        mat.SetColor("_GlassEdgeTint", new Color(0.48f, 0.82f, 0.78f, 0.36f));
        mat.SetFloat("_GlassEdgePower", 3.4f);
        mat.SetFloat("_DoublePaneOffset", 0.20f);
        mat.SetFloat("_IridescenceStrength", 0.0f);
        mat.SetFloat("_IridescenceScale", 0.35f);
        mat.SetFloat("_CornerGrime", 0.06f);
        mat.SetFloat("_FrostBacklightGlow", 0.65f);
        mat.SetFloat("_GlassPatternScale", 1.0f);
        mat.SetFloat("_GlassPatternAngle", 0.0f);
        if (mat.HasProperty("_BlurAnisotropy")) mat.SetFloat("_BlurAnisotropy", 0.0f);
        if (mat.HasProperty("_BlurDepthScale")) mat.SetFloat("_BlurDepthScale", 0.55f);
        if (mat.HasProperty("_DepthGuard"))
        {
            mat.SetFloat("_DepthGuard", 0.0f);
            SetKeyword(mat, "_DEPTH_GUARD_ON", false);
        }

        switch (kind)
        {
            case PresetKind.ClearFoggy:
                SetGlassPatternKeyword(mat, 1);
                mat.SetFloat("_GlassPatternStrength", 0.12f);
                mat.SetFloat("_FrostBlur", 0.0f);
                mat.SetFloat("_FrostGrain", 0.0f);
                mat.SetFloat("_WetClearFactor", 0.92f);
                mat.SetFloat("_FogBlur", 0.015f);
                mat.SetColor("_FogTint", new Color(0.90f, 0.94f, 0.98f, isGrabPass ? 0.07f : 0.28f));
                mat.SetFloat("_WipeStrength", 0.94f);
                mat.SetFloat("_WipeWetReflectBoost", 0.48f);
                mat.SetFloat("_RainLevel", 5.5f);
                mat.SetFloat("_RainSpeed", 1.0f);
                mat.SetFloat("_WindGustStrength", 0.28f);
                mat.SetFloat("_WindGustSpeed", 1.0f);
                if (isGrabPass)
                {
                    mat.SetFloat("_Refraction", 0.080f);
                    SetBlurKeyword(mat, 2);
                    SetChromaticKeyword(mat, false);
                }
                ApplySplashStyle(mat, SplashStyleKind.Balanced);
                break;

            case PresetKind.HeavyFrosted:
                SetGlassPatternKeyword(mat, 1);
                mat.SetFloat("_GlassPatternStrength", 0.08f);
                mat.SetFloat("_FrostBlur", 0.044f);
                mat.SetFloat("_FrostGrain", 0.26f);
                mat.SetFloat("_FrostBacklightGlow", 0.92f);
                mat.SetFloat("_WetClearFactor", 0.92f);
                mat.SetFloat("_FogBlur", 0.012f);
                mat.SetColor("_FogTint", new Color(0.92f, 0.95f, 0.99f, isGrabPass ? 0.13f : 0.44f));
                mat.SetFloat("_WipeStrength", 0.88f);
                mat.SetFloat("_WipeWetReflectBoost", 0.42f);
                mat.SetFloat("_RainLevel", 4.0f);
                mat.SetFloat("_RainSpeed", 0.90f);
                mat.SetFloat("_WindGustStrength", 0.22f);
                if (isGrabPass)
                {
                    mat.SetFloat("_Refraction", 0.084f);
                    mat.SetFloat("_DepthGuard", 1.0f);
                    SetKeyword(mat, "_DEPTH_GUARD_ON", true);
                    mat.SetFloat("_BlurDepthScale", 0.72f);
                    SetBlurKeyword(mat, 3);
                    SetChromaticKeyword(mat, false);
                }
                ApplySplashStyle(mat, SplashStyleKind.Balanced);
                mat.SetFloat("_ImpactHoldRatio", 1.25f);
                break;

            case PresetKind.Stormy:
                SetGlassPatternKeyword(mat, 1);
                mat.SetFloat("_GlassPatternStrength", 0.14f);
                mat.SetFloat("_FrostBlur", 0.0f);
                mat.SetFloat("_FrostGrain", 0.0f);
                mat.SetFloat("_WetClearFactor", 0.95f);
                mat.SetFloat("_FogBlur", 0.018f);
                mat.SetColor("_FogTint", new Color(0.84f, 0.90f, 0.96f, isGrabPass ? 0.08f : 0.34f));
                mat.SetFloat("_WipeStrength", 0.95f);
                mat.SetFloat("_WipeWetReflectBoost", 0.58f);
                mat.SetFloat("_RainLevel", 9.2f);
                mat.SetFloat("_RainSpeed", 1.15f);
                mat.SetFloat("_WindGustStrength", 0.80f);
                mat.SetFloat("_WindGustSpeed", 1.25f);
                if (isGrabPass)
                {
                    mat.SetFloat("_Refraction", 0.088f);
                    SetBlurKeyword(mat, 2);
                    SetChromaticKeyword(mat, true);
                    mat.SetFloat("_ChromaticAberration", 0.065f);
                }
                ApplySplashStyle(mat, SplashStyleKind.Cinematic);
                break;

            case PresetKind.FlutedReeded:
                SetGlassPatternKeyword(mat, 2);
                mat.SetFloat("_GlassPatternStrength", 0.46f);
                mat.SetFloat("_GlassPatternScale", 1.0f);
                mat.SetFloat("_GlassPatternAngle", 0.0f);
                mat.SetFloat("_FrostBlur", 0.014f);
                mat.SetFloat("_FrostGrain", 0.05f);
                mat.SetFloat("_WetClearFactor", 0.80f);
                mat.SetFloat("_FogBlur", 0.010f);
                mat.SetColor("_FogTint", new Color(0.92f, 0.96f, 0.99f, isGrabPass ? 0.06f : 0.28f));
                mat.SetFloat("_RainLevel", 5.0f);
                mat.SetFloat("_WindGustStrength", 0.26f);
                if (isGrabPass)
                {
                    mat.SetFloat("_BlurAnisotropy", 0.80f);
                    mat.SetFloat("_Refraction", 0.072f);
                    SetBlurKeyword(mat, 2);
                    SetChromaticKeyword(mat, false);
                }
                ApplySplashStyle(mat, SplashStyleKind.Balanced);
                break;

            case PresetKind.HammeredDichroic:
                SetGlassPatternKeyword(mat, 4);
                mat.SetFloat("_GlassPatternStrength", 0.44f);
                mat.SetFloat("_GlassPatternScale", 1.0f);
                mat.SetFloat("_IridescenceStrength", 0.16f);
                mat.SetFloat("_IridescenceScale", 0.35f);
                mat.SetColor("_GlassEdgeTint", new Color(0.58f, 0.86f, 0.94f, 0.34f));
                mat.SetFloat("_FrostBlur", 0.007f);
                mat.SetFloat("_FrostGrain", 0.0f);
                mat.SetFloat("_FogBlur", 0.010f);
                mat.SetColor("_FogTint", new Color(0.92f, 0.96f, 1.0f, isGrabPass ? 0.05f : 0.24f));
                mat.SetFloat("_RainLevel", 4.5f);
                mat.SetFloat("_WindGustStrength", 0.24f);
                if (isGrabPass)
                {
                    mat.SetFloat("_Refraction", 0.074f);
                    SetBlurKeyword(mat, 2);
                    SetChromaticKeyword(mat, false);
                }
                ApplySplashStyle(mat, SplashStyleKind.Balanced);
                break;

            case PresetKind.HollowGlassBlock:
                SetGlassPatternKeyword(mat, 5);
                mat.SetFloat("_GlassPatternStrength", 0.62f);
                mat.SetFloat("_GlassPatternScale", 1.0f);
                mat.SetFloat("_DoublePaneOffset", 0.45f);
                mat.SetColor("_GlassEdgeTint", new Color(0.50f, 0.85f, 0.80f, 0.42f));
                mat.SetFloat("_FrostBlur", 0.005f);
                mat.SetFloat("_FogBlur", 0.012f);
                mat.SetFloat("_RainLevel", 5.2f);
                if (isGrabPass)
                {
                    mat.SetFloat("_Refraction", 0.078f);
                    SetBlurKeyword(mat, 2);
                    SetChromaticKeyword(mat, false);
                }
                ApplySplashStyle(mat, SplashStyleKind.Balanced);
                break;
        }

        TryAutoAssignDefaultTextures(mat);
        SyncAllKeywords(mat);
        EditorUtility.SetDirty(mat);
    }

    public static bool AssignV3ResolutionPack(MaterialEditor editor, bool use4K)
    {
        string arrPath = use4K ? FlowArray4KPath : FlowArray2KPath;
        string impPath = use4K ? Impact4KPath : Impact2KPath;

        Texture2DArray arr = AssetDatabase.LoadAssetAtPath<Texture2DArray>(arrPath);
        if (arr == null && File.Exists(Path.Combine(Directory.GetCurrentDirectory(), arrPath)))
        {
            VRCRainWindowDemoBuilder.ConfigureV3NativeFlowArrayImporter(
                arrPath, use4K ? 3 : 1, use4K ? 2 : 5, use4K ? 4096 : 2048, use4K ? 2048 : 1024);
            arr = AssetDatabase.LoadAssetAtPath<Texture2DArray>(arrPath);
        }

        if (arr == null)
        {
            EditorUtility.DisplayDialog("未找到贴图", "未找到 " + arrPath + "。", "确定");
            return false;
        }

        Texture2D imp = AssetDatabase.LoadAssetAtPath<Texture2D>(impPath);
        if (imp == null && File.Exists(Path.Combine(Directory.GetCurrentDirectory(), impPath)))
        {
            VRCRainWindowDemoBuilder.ConfigureV3ImpactImporter(impPath, use4K ? 4096 : 2048, use4K ? 2048 : 1024);
            imp = AssetDatabase.LoadAssetAtPath<Texture2D>(impPath);
        }

        Texture2DArray mvArr = AssetDatabase.LoadAssetAtPath<Texture2DArray>(FlowMotion1KPath);
        if (mvArr == null && File.Exists(Path.Combine(Directory.GetCurrentDirectory(), FlowMotion1KPath)))
        {
            VRCRainWindowDemoBuilder.ConfigureV3NativeFlowArrayImporter(FlowMotion1KPath, 1, 5, 1024, 512);
            mvArr = AssetDatabase.LoadAssetAtPath<Texture2DArray>(FlowMotion1KPath);
        }

        Undo.RecordObjects(editor.targets, use4K ? "Switch Rain Textures to 4K" : "Switch Rain Textures to 2K");
        foreach (Object obj in editor.targets)
        {
            if (obj is Material m)
            {
                if (m.HasProperty("_FlowRainArray")) m.SetTexture("_FlowRainArray", arr);
                if (mvArr != null && m.HasProperty("_FlowMotionArray") && m.GetTexture("_FlowMotionArray") == null)
                    m.SetTexture("_FlowMotionArray", mvArr);
                if (imp != null && m.HasProperty("_ImpactSplashTex")) m.SetTexture("_ImpactSplashTex", imp);
                SyncAllKeywords(m);
                EditorUtility.SetDirty(m);
            }
        }
        return true;
    }

    public static void SyncAllKeywords(Material mat)
    {
        if (mat == null) return;

        // Clean up any retired keywords from older versions
        mat.DisableKeyword("_RAIN_SOURCE_FLIPBOOK");
        mat.DisableKeyword("_RAIN_SOURCE_HYBRID");
        mat.DisableKeyword("_RAIN_SOURCE_V3_ARRAYIMPACT");
        mat.DisableKeyword("_RAIN_SOURCE_PROCEDURAL");
        mat.DisableKeyword("_RAIN_SOURCE_LEGACYFLIPBOOK");
        mat.DisableKeyword("_FLIPBOOK_DUALPHASE_ON");
        mat.DisableKeyword("_STATIC_DROPS_ON");
        mat.DisableKeyword("_DYNAMIC_LAYERS_OFF");
        mat.DisableKeyword("_DYNAMIC_LAYERS_SINGLE");
        mat.DisableKeyword("_DYNAMIC_LAYERS_DUAL");

        if (mat.HasProperty("_GLASS_PATTERN"))
            SetGlassPatternKeyword(mat, Mathf.RoundToInt(mat.GetFloat("_GLASS_PATTERN")));
        if (mat.HasProperty("_IMPACT_QUALITY"))
            SetImpactQualityKeyword(mat, Mathf.RoundToInt(mat.GetFloat("_IMPACT_QUALITY")));
        if (mat.HasProperty("_FlipbookFrameBlend"))
            SetKeyword(mat, "_FLIPBOOK_FRAMEBLEND_ON", mat.GetFloat("_FlipbookFrameBlend") > 0.5f);
        if (mat.HasProperty("_FlowOpticalFlow"))
            SetKeyword(mat, "_FLOW_OPTICALFLOW_ON", mat.GetFloat("_FlowOpticalFlow") > 0.5f);
        if (mat.HasProperty("_BLUR_QUALITY"))
            SetBlurKeyword(mat, Mathf.RoundToInt(mat.GetFloat("_BLUR_QUALITY")));
        if (mat.HasProperty("_DepthGuard"))
            SetKeyword(mat, "_DEPTH_GUARD_ON", mat.GetFloat("_DepthGuard") > 0.5f);
        if (mat.HasProperty("_COORD_MODE"))
            SetCoordKeyword(mat, Mathf.RoundToInt(mat.GetFloat("_COORD_MODE")));
        if (mat.HasProperty("_ChromaticToggle"))
            SetChromaticKeyword(mat, mat.GetFloat("_ChromaticToggle") > 0.5f);
    }

    public static void SetGlassPatternKeyword(Material mat, int mode)
    {
        if (!mat.HasProperty("_GLASS_PATTERN")) return;
        mat.SetFloat("_GLASS_PATTERN", mode);
        mat.DisableKeyword("_GLASS_PATTERN_FLATCLEAR");
        mat.DisableKeyword("_GLASS_PATTERN_TEMPEREDWAVE");
        mat.DisableKeyword("_GLASS_PATTERN_FLUTEDREEDED");
        mat.DisableKeyword("_GLASS_PATTERN_CROSSRIBBED");
        mat.DisableKeyword("_GLASS_PATTERN_HAMMEREDRIPPLE");
        mat.DisableKeyword("_GLASS_PATTERN_GLASSBLOCK");
        switch (mode)
        {
            case 0: mat.EnableKeyword("_GLASS_PATTERN_FLATCLEAR"); break;
            case 2: mat.EnableKeyword("_GLASS_PATTERN_FLUTEDREEDED"); break;
            case 3: mat.EnableKeyword("_GLASS_PATTERN_CROSSRIBBED"); break;
            case 4: mat.EnableKeyword("_GLASS_PATTERN_HAMMEREDRIPPLE"); break;
            case 5: mat.EnableKeyword("_GLASS_PATTERN_GLASSBLOCK"); break;
            default: mat.EnableKeyword("_GLASS_PATTERN_TEMPEREDWAVE"); break;
        }
    }

    public static void SetImpactQualityKeyword(Material mat, int mode)
    {
        if (!mat.HasProperty("_IMPACT_QUALITY")) return;
        mat.SetFloat("_IMPACT_QUALITY", mode);
        mat.DisableKeyword("_IMPACT_QUALITY_FAST_1LAYER");
        mat.DisableKeyword("_IMPACT_QUALITY_BALANCED_2LAYER");
        mat.DisableKeyword("_IMPACT_QUALITY_ULTRA_3LAYER");
        switch (mode)
        {
            case 0: mat.EnableKeyword("_IMPACT_QUALITY_FAST_1LAYER"); break;
            case 2: mat.EnableKeyword("_IMPACT_QUALITY_ULTRA_3LAYER"); break;
            default: mat.EnableKeyword("_IMPACT_QUALITY_BALANCED_2LAYER"); break;
        }
    }

    public static void SetBlurKeyword(Material mat, int mode)
    {
        mat.SetFloat("_BLUR_QUALITY", mode);
        mat.DisableKeyword("_BLUR_QUALITY_OFF");
        mat.DisableKeyword("_BLUR_QUALITY_FAST_4TAP");
        mat.DisableKeyword("_BLUR_QUALITY_BALANCED_8TAP");
        mat.DisableKeyword("_BLUR_QUALITY_HIGH_16TAP");
        switch (mode)
        {
            case 0: mat.EnableKeyword("_BLUR_QUALITY_OFF"); break;
            case 1: mat.EnableKeyword("_BLUR_QUALITY_FAST_4TAP"); break;
            case 3: mat.EnableKeyword("_BLUR_QUALITY_HIGH_16TAP"); break;
            default: mat.EnableKeyword("_BLUR_QUALITY_BALANCED_8TAP"); break;
        }
    }

    public static void SetCoordKeyword(Material mat, int mode)
    {
        mat.SetFloat("_COORD_MODE", mode);
        mat.DisableKeyword("_COORD_MODE_MESHUV");
        mat.DisableKeyword("_COORD_MODE_OBJECTSCALEUV");
        mat.DisableKeyword("_COORD_MODE_WORLDPROJECTION");
        switch (mode)
        {
            case 0: mat.EnableKeyword("_COORD_MODE_MESHUV"); break;
            case 1: mat.EnableKeyword("_COORD_MODE_OBJECTSCALEUV"); break;
            default: mat.EnableKeyword("_COORD_MODE_WORLDPROJECTION"); break;
        }
    }

    public static void SetChromaticKeyword(Material mat, bool on)
    {
        mat.SetFloat("_ChromaticToggle", on ? 1f : 0f);
        SetKeyword(mat, "_CHROMATIC_ON", on);
    }

    private static void SetKeyword(Material mat, string kw, bool on)
    {
        if (on) mat.EnableKeyword(kw);
        else mat.DisableKeyword(kw);
    }

    private static void SetRenderQueue(MaterialEditor editor, int queue)
    {
        Undo.RecordObjects(editor.targets, "Set Render Queue");
        foreach (Object obj in editor.targets)
        {
            if (obj is Material m)
            {
                m.renderQueue = queue;
                EditorUtility.SetDirty(m);
            }
        }
    }
}

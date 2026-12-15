Shader "VRChat/RainWindow/LiteNoGrab"
{
    Properties
    {
        [Header(Render States)]
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull Mode", Float) = 0
        [Enum(Off, 0, On, 1)] _ZWrite ("Depth Write (ZWrite)", Float) = 0

        [Header(Architectural and Shadertoy Glass Material)]
        _MainTex ("Glass Tint / Dirt Texture (RGB) Alpha (A)", 2D) = "white" {}
        _GlassTint ("Glass Body Tint", Color) = (0.86, 0.92, 0.97, 1.0)
        _GlassAlpha ("Base Glass Opacity", Range(0.0, 1.0)) = 0.12
        _GlassRoughness ("Base Glass Roughness", Range(0.0, 1.0)) = 0.05
        _GlassEdgeTint ("Thick Glass Grazing Tint (RGB) Strength (A)", Color) = (0.42, 0.78, 0.72, 0.45)
        _GlassEdgePower ("Grazing Thickness Falloff", Range(1.0, 8.0)) = 3.2
        [KeywordEnum(FlatClear, TemperedWave, FlutedReeded, CrossRibbed, HammeredRipple, GlassBlock)] _GLASS_PATTERN ("Glass Surface Style", Float) = 1
        _GlassPatternStrength ("Surface Pattern Depth / Waviness", Range(0.0, 2.0)) = 0.14
        _GlassPatternScale ("Pattern Density Scale", Range(0.2, 5.0)) = 1.0
        _GlassPatternAngle ("Pattern Angle (Degrees)", Range(-90.0, 90.0)) = 0.0
        _DoublePaneOffset ("Double-Pane Ghost Reflection", Range(0.0, 1.0)) = 0.22
        _IridescenceStrength ("Dichroic Thin-Film Iridescence", Range(0.0, 1.0)) = 0.0
        _IridescenceScale ("Iridescence Color Phase", Range(0.0, 2.0)) = 0.65
        _CornerGrime ("Frame Corner & Sill Subtle Wear", Range(0.0, 1.0)) = 0.16

        [Header(Frosted Glass and Surface Fog)]
        _FrostBlur ("Permanent Frosted Haze", Range(0.0, 0.08)) = 0.0
        _FrostGrain ("Frosted Sandblast Grain", Range(0.0, 1.0)) = 0.0
        _FrostBacklightGlow ("Frosted Backlight Mie Translucency", Range(0.0, 2.0)) = 0.65
        _WetClearFactor ("Droplet Wet-Clear on Frost", Range(0.0, 1.0)) = 0.92
        _FogBlur ("Wipeable Surface Fog Haze", Range(0.0, 0.08)) = 0.015
        _FogTint ("Fog / Frost Haze Color (RGB) Opacity (A)", Color) = (0.88, 0.92, 0.98, 0.28)
        _WipeStrength ("Rain Trail Fog Wipe", Range(0.0, 1.0)) = 0.94
        _WipeWetReflectBoost ("Wet Trail Gloss Boost", Range(0.0, 1.5)) = 0.55
        _RainFogLink ("Link Fog to Rain Level", Range(0.0, 1.0)) = 0.30
        _EdgeFog ("Procedural Frame Edge Fog", Range(0.0, 1.0)) = 0.20
        _FrostMask ("Frost / Fog Mask (R)", 2D) = "white" {}

        [Header(Master 0 to 10 Weather Level and Coords)]
        _RainLevel ("Master Rain and Flow Level (0-10)", Range(0.0, 10.0)) = 5.5
        [ToggleUI] _LinkVRCRainWeather ("Follow XinYu Rain", Float) = 0
        _RainSpeed ("Global Time Speed", Range(0.0, 3.0)) = 1.0
        [KeywordEnum(MeshUV, ObjectScaleUV, WorldProjection)] _COORD_MODE ("Rain Coordinate Mode", Float) = 2
        _RainScale ("Rain Overall Scale", Float) = 0.72
        _RainAspect ("Horizontal Aspect Tweak", Range(0.2, 5.0)) = 1.0
        _RainAngle ("Gravity Angle (Degrees)", Range(-180.0, 180.0)) = 0.0
        _WindGustStrength ("Storm Wind Gust Sway", Range(0.0, 1.5)) = 0.35
        _WindGustSpeed ("Wind Gust Cadence", Range(0.2, 3.0)) = 1.0
        _RainFadeStart ("Rain Distance Fade Start (m)", Float) = 8.0
        _RainFadeEnd ("Rain Distance Fade End (m)", Float) = 18.0

        [Header(V3 Five Layer Seamless Flow Array)]
        [NoScaleOffset] _FlowRainArray ("5-Layer Flow Texture2DArray (RGBA Packed)", 2DArray) = "" {}
        [NoScaleOffset] _FlowMotionArray ("5-Layer Optical Flow Motion Array (1K)", 2DArray) = "" {}
        _FlowStrength ("Flow Layer Strength", Range(0.0, 2.0)) = 1.0
        _FlowNormalScale ("Flow Normal Depth", Range(0.0, 3.0)) = 1.28
        _FlowSpeedScale ("Flow Speed Multiplier (Decoupled)", Range(0.1, 3.0)) = 1.0
        _FlowLayerBias ("Flow Tier Manual Offset (-4 to +4)", Range(-4.0, 4.0)) = 0.0
        _FlowWipeFeather ("Wipe Track Edge Softness", Range(0.0, 1.0)) = 0.68
        _FlipbookEdgeSharpness ("Droplet Edge Sharpness", Range(0.0, 1.0)) = 0.72
        [Toggle(_FLIPBOOK_FRAMEBLEND_ON)] _FlipbookFrameBlend ("Smooth Frame Interpolation", Float) = 1
        [Toggle(_FLOW_OPTICALFLOW_ON)] _FlowOpticalFlow ("Optical Flow Slow-Mo Blending", Float) = 1
        _FlowMotionScale ("Optical Flow Warp Strength", Range(0.0, 1.5)) = 1.0

        [Header(V3 Independent Macro Impact Splash Layer)]
        [KeywordEnum(Fast_1Layer, Balanced_2Layer, Ultra_3Layer)] _IMPACT_QUALITY ("Impact Layers Quality Tier", Float) = 1
        [NoScaleOffset] _ImpactSplashTex ("Macro Impact Splash Atlas (RGBA Packed)", 2D) = "black" {}
        _ImpactStrength ("Impact Layer Strength", Range(0.0, 2.0)) = 1.20
        _ImpactDensity ("Impact Raindrop Density", Range(0.0, 2.5)) = 1.08
        _ImpactScale ("Impact Droplet Size", Range(0.3, 2.5)) = 1.02
        _ImpactRate ("Impact Slap Frequency", Range(0.1, 3.0)) = 1.15
        _ImpactSplashBoost ("Splash Style (0.3=Real 1.0=Bal 2.0=Cinema)", Range(0.0, 2.5)) = 1.20
        _ImpactRippleRefract ("Impact Splash Refraction Kick", Range(0.0, 2.0)) = 1.00
        _ImpactSplashDuration ("Splash Burst Duration", Range(0.02, 0.24)) = 0.095
        _ImpactHoldRatio ("Settled Bead Cling Time", Range(0.3, 3.0)) = 0.95
        _ImpactCluster ("Natural Patchy Breathing Space", Range(0.0, 1.0)) = 0.55
        _FlowEatImpact ("Flowing Streams Wipe Old Landed Beads", Range(0.0, 1.0)) = 0.80
        _ImpactSlideChance ("Post-Impact Slide Probability", Range(0.0, 1.0)) = 0.52
        _ImpactSlideLength ("Post-Impact Slide Travel Length", Range(0.2, 2.0)) = 1.00

        [Header(Optics Meniscus Crystal Glint and Reflections)]
        _DropEdgeDarken ("Outer Meniscus Dark Rim", Range(0.0, 0.85)) = 0.30
        _DropInnerGlint ("Inner TIR Crystal Glint", Range(0.0, 2.0)) = 0.65
        _ReflectionStrength ("Environment Reflection", Range(0.0, 2.0)) = 0.82
        _FresnelPower ("Fresnel Power", Range(0.5, 8.0)) = 4.0
        _FresnelBias ("Front Reflection Bias", Range(0.0, 0.5)) = 0.06
        _DropSpecular ("Directional and Point Light Specular", Range(0.0, 3.0)) = 1.40
        _DropSpecPower ("Specular Sharpness", Range(0.0, 1.0)) = 0.84
        _DropRimBoost ("Ambient Water Bead Sheen", Range(0.0, 2.0)) = 0.50
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+50"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "ForceNoShadowCasting" = "True"
        }

        Pass
        {
            Name "FORWARD_LITE_NOGRAB_V35"
            Tags { "LightMode" = "ForwardBase" }

            Cull [_Cull]
            ZWrite [_ZWrite]
            ZTest LEqual
            Blend One OneMinusSrcAlpha

            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vertRainCommon
            #pragma fragment fragLiteRain
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ VERTEXLIGHT_ON

            #pragma shader_feature_local _GLASS_PATTERN_FLATCLEAR _GLASS_PATTERN_TEMPEREDWAVE _GLASS_PATTERN_FLUTEDREEDED _GLASS_PATTERN_CROSSRIBBED _GLASS_PATTERN_HAMMEREDRIPPLE _GLASS_PATTERN_GLASSBLOCK
            #pragma shader_feature_local _IMPACT_QUALITY_FAST_1LAYER _IMPACT_QUALITY_BALANCED_2LAYER _IMPACT_QUALITY_ULTRA_3LAYER
            #pragma shader_feature_local _FLIPBOOK_FRAMEBLEND_ON
            #pragma shader_feature_local _FLOW_OPTICALFLOW_ON
            #pragma shader_feature_local _COORD_MODE_MESHUV _COORD_MODE_OBJECTSCALEUV _COORD_MODE_WORLDPROJECTION

            #include "VRCRainWindowCommon.cginc"

            half4 fragLiteRain(RainV2F i, half vface : VFACE) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float2 rainUV;
                float3 rainTangentW, rainBinormW, geomNormalW;
                BuildRainCoordinates(i, rainUV, rainTangentW, rainBinormW, geomNormalW);

                float camDist = max(i.worldPosDist.w, 0.05);
                float3 viewDirW = normalize(_WorldSpaceCameraPos - i.worldPosDist.xyz);

                GlassPatternData gp = EvaluateGlassSurfacePattern(rainUV, i.uvPack.xy);
                RainSurfaceData rain = EvaluateRainSystem(rainUV, i.worldPosDist.x, camDist);

                half effectiveFrost, effectiveFog, cornerGrime;
                ComputeFrostAndFogFactors(
                    i.uvPack.zw, i.uvPack.xy, max(rain.dropMask, rain.splashMask * 0.5h), rain.wipeMask,
                    gp.extraFrost, effectiveFrost, effectiveFog, cornerGrime);

                if (effectiveFrost > 0.0001h && _FrostGrain > 0.001h)
                {
                    float2 gCoord = rainUV * 240.0;
                    float2 smoothGrain = float2(ValueNoise2D(gCoord), ValueNoise2D(gCoord + float2(37.1, 91.7))) - 0.5;
                    rain.normalXY += smoothGrain * (effectiveFrost * _FrostGrain * 10.0);
                }

                half4 baseTex = tex2D(_MainTex, i.uvPack.xy) * _GlassTint * i.vertColor;
                float absNdotV = saturate(abs(dot(geomNormalW, viewDirW)));
                half grazingThick = pow(1.0h - (half)absNdotV, max(_GlassEdgePower, 0.5h)) * _GlassEdgeTint.a;
                half3 tintedBody = lerp(baseTex.rgb, _GlassEdgeTint.rgb, grazingThick);

                half hazeFactor = saturate((effectiveFrost * 14.0h + effectiveFog * 16.0h + cornerGrime * 0.25h)) * _FogTint.a;
                float3 faceNormalForSH = (vface >= 0.0) ? geomNormalW : -geomNormalW;
                half3 ambientRef = max(half3(0.22, 0.24, 0.28), ShadeSH9(half4(faceNormalForSH, 1.0)));
                half3 hazeColor = _FogTint.rgb * lerp(half3(1.0, 1.0, 1.0), ambientRef * 1.25h, 0.45h);

                half rimAlpha = rain.edgeRim * _DropEdgeDarken * 0.72h + gp.grooveDarken * 0.45h;
                half alpha = saturate((_GlassAlpha + grazingThick * 0.35h) * baseTex.a + hazeFactor * (1.0h - rain.wipeMask * 0.75h));
                alpha = lerp(alpha, max(alpha * 0.28h, 0.03h), rain.wipeMask * _WipeStrength);

                half fresnel;
                half3 backlightGlow;
                half3 reflAndSpec = ComputeGlassAndDropLighting(
                    i.worldPosDist.xyz, viewDirW, geomNormalW, rainTangentW, rainBinormW,
                    gp, rain, effectiveFrost, effectiveFog, cornerGrime, vface, fresnel, backlightGlow);

                half3 bodyPremul = lerp(tintedBody, hazeColor, saturate(hazeFactor * 1.35h)) * alpha;
                half3 outPremul = bodyPremul + backlightGlow + reflAndSpec;
                half outAlpha = saturate(alpha + rimAlpha + fresnel * _ReflectionStrength * 0.45h + max(rain.dropMask, rain.splashMask) * 0.10h);

                UNITY_APPLY_FOG_COLOR(i.fogCoord, outPremul, fixed4(0, 0, 0, 0));
                return half4(outPremul, outAlpha);
            }
            ENDCG
        }

        // Ultra-Lean Additive Specular Pass for Realtime Point / Spot Lights
        Pass
        {
            Name "FORWARD_ADD_DROP_SPEC"
            Tags { "LightMode" = "ForwardAdd" }

            Cull [_Cull]
            ZWrite Off
            ZTest LEqual
            Blend One One

            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vertRainAdd
            #pragma fragment fragRainAdd
            #pragma multi_compile_instancing
            #pragma multi_compile_fwdadd

            #pragma shader_feature_local _GLASS_PATTERN_FLATCLEAR _GLASS_PATTERN_TEMPEREDWAVE _GLASS_PATTERN_FLUTEDREEDED _GLASS_PATTERN_CROSSRIBBED _GLASS_PATTERN_HAMMEREDRIPPLE _GLASS_PATTERN_GLASSBLOCK
            #pragma shader_feature_local _IMPACT_QUALITY_FAST_1LAYER _IMPACT_QUALITY_BALANCED_2LAYER _IMPACT_QUALITY_ULTRA_3LAYER
            #pragma shader_feature_local _FLIPBOOK_FRAMEBLEND_ON
            #pragma shader_feature_local _FLOW_OPTICALFLOW_ON
            #pragma shader_feature_local _COORD_MODE_MESHUV _COORD_MODE_OBJECTSCALEUV _COORD_MODE_WORLDPROJECTION

            #define VRC_RAIN_FORWARD_ADD 1
            #include "AutoLight.cginc"
            #include "VRCRainWindowCommon.cginc"
            ENDCG
        }
    }

    CustomEditor "VRCRainWindowShaderGUI"
}

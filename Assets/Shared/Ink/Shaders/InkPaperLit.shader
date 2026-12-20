// Общий материал рисованного мира ChangingCard: заливка «тушью по старой бумаге» со ступенчатым светом,
// штриховкой в тени, чернильной кромкой и бумажным зерном. Контуры по силуэтам дорисовывает эффект InkOutline.
Shader "ChangingCard/Ink Paper Lit"
{
    Properties
    {
        [MainTexture] _BaseMap("Рисунок / заливка", 2D) = "white" {}
        [MainColor] _BaseColor("Цвет", Color) = (1, 1, 1, 1)
        [Toggle(_ALPHATEST_ON)] _AlphaClip("Срез по альфе", Float) = 0
        _Cutoff("Порог альфы", Range(0, 1)) = 0.5

        [Header(Ink)]
        _InkColor("Тушь", Color) = (0.13, 0.09, 0.07, 1)
        _ShadeColor("Размывка в тени", Color) = (0.62, 0.50, 0.44, 1)

        [Header(Light)]
        _LightBands("Ступени света", Range(1, 8)) = 3
        _BandSoftness("Мягкость ступеней", Range(0.01, 0.5)) = 0.18
        _LightWrap("Обхват света", Range(0, 1)) = 0.35
        _LightGain("Сила ламп", Range(0, 3)) = 1
        _AmbientGain("Сила рассеянного", Range(0, 3)) = 1

        [Header(Paper)]
        [NoScaleOffset] _PaperMap("Бумага (R зерно, G пятна, B волокна)", 2D) = "gray" {}
        _PaperScale("Масштаб бумаги, 1/м", Float) = 1.6
        _PaperStrength("Зерно бумаги", Range(0, 1)) = 0.35
        _StainStrength("Пятна старости", Range(0, 1)) = 0.3

        [Header(Hatching)]
        [NoScaleOffset] _HatchMap("Штриховка (R, G — перекрёстная)", 2D) = "black" {}
        _HatchScale("Масштаб штриховки, 1/м", Float) = 2.2
        _HatchStrength("Сила штриховки", Range(0, 1)) = 0.45
        _HatchThreshold("Порог штриховки", Range(0, 1)) = 0.45

        [Header(Contour and highlight)]
        _RimInk("Чернильная кромка", Range(0, 1)) = 0
        _RimWidth("Ширина кромки", Range(0.05, 1)) = 0.35
        _SpecTint("Цвет блика", Color) = (1, 0.92, 0.75, 1)
        _SpecSize("Размер блика", Range(0, 0.5)) = 0.04
        _SpecStrength("Сила блика", Range(0, 2)) = 0

        [Header(Flat illustration)]
        _Flatness("Плоская иллюстрация", Range(0, 1)) = 0
        _FlatTint("Оттенок иллюстрации", Color) = (1, 1, 1, 1)
        _BottomFade("Растворение нижнего края (доля высоты)", Range(0, 0.3)) = 0

        [HDR] _EmissionColor("Свечение", Color) = (0, 0, 0, 1)

        [Header(Render state)]
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Отсечение граней", Float) = 2
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend("Src Blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend("Dst Blend", Float) = 0
        [ToggleUI] _ZWrite("Запись глубины", Float) = 1
        [ToggleUI] _AlphaToMask("Alpha to coverage", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "InkForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull [_Cull]
            AlphaToMask [_AlphaToMask]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex InkLitVertex
            #pragma fragment InkLitFragment

            #pragma shader_feature_local _ALPHATEST_ON

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing

            #include "InkPaperInput.hlsl"
            #include "InkPaperLitPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex InkShadowVertex
            #pragma fragment InkDepthFragment
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "InkPaperInput.hlsl"
            #include "InkPaperDepthPasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex InkDepthVertex
            #pragma fragment InkDepthFragment
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing

            #include "InkPaperInput.hlsl"
            #include "InkPaperDepthPasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex InkDepthVertex
            #pragma fragment InkDepthNormalsFragment
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            #include "InkPaperInput.hlsl"
            #include "InkPaperDepthPasses.hlsl"
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}

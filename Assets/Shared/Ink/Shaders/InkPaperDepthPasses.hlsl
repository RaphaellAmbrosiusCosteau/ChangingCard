#ifndef CHANGINGCARD_INK_PAPER_DEPTH_PASSES_INCLUDED
#define CHANGINGCARD_INK_PAPER_DEPTH_PASSES_INCLUDED

// Тени, глубина и нормали для материала «чернила на бумаге» (с учётом среза по альфе — силуэт иллюстрации).
// Нормали нужны эффекту InkOutline: по ним рисуются чернильные линии на изломах формы.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

float3 _LightDirection;
float3 _LightPosition;

struct InkDepthAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float2 uv : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct InkDepthVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv : TEXCOORD0;
    half3 normalWS : TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

InkDepthVaryings InkDepthVertex(InkDepthAttributes input)
{
    InkDepthVaryings output = (InkDepthVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
    output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
    output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    output.normalWS = TransformObjectToWorldNormal(input.normalOS);
    return output;
}

InkDepthVaryings InkShadowVertex(InkDepthAttributes input)
{
    InkDepthVaryings output = (InkDepthVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
    float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
    #if _CASTING_PUNCTUAL_LIGHT_SHADOW
        float3 lightDirectionWS = normalize(_LightPosition - positionWS);
    #else
        float3 lightDirectionWS = _LightDirection;
    #endif
    output.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS)));
    output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    return output;
}

half4 InkDepthFragment(InkDepthVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    InkAlpha(input.uv);
    return input.positionCS.z;
}

void InkDepthNormalsFragment(InkDepthVaryings input, half facing : VFACE
    , out half4 outNormalWS : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
    , out uint outRenderingLayers : SV_Target1
#endif
)
{
    UNITY_SETUP_INSTANCE_ID(input);
    InkAlpha(input.uv);
    float3 normalWS = normalize(input.normalWS) * (facing >= 0 ? 1.0 : -1.0);
    #if defined(_GBUFFER_NORMALS_OCT)
        float2 oct = saturate(PackNormalOctQuadEncode(normalWS) * 0.5 + 0.5);
        outNormalWS = half4(PackFloat2To888(oct), 0.0);
    #else
        outNormalWS = half4(normalWS, 0.0);
    #endif
    #ifdef _WRITE_RENDERING_LAYERS
        outRenderingLayers = EncodeMeshRenderingLayer();
    #endif
}

#endif

#ifndef CHANGINGCARD_INK_PAPER_LIT_PASS_INCLUDED
#define CHANGINGCARD_INK_PAPER_LIT_PASS_INCLUDED

// Освещение «рисунка»: свет ламп собирается как обычно (тени, затухание), затем яркость раскладывается на несколько
// мягких ступеней, неосвещённые места окрашиваются тёплой «размывкой туши», в полутени проступает штриховка,
// по краям округлых предметов — чернильный контур, блик — резкое пятно. Поверх альбедо — зерно и волокна бумаги.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

struct InkAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float2 uv : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct InkVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv : TEXCOORD0;
    float3 positionWS : TEXCOORD1;
    half3 normalWS : TEXCOORD2;
    half fogFactor : TEXCOORD3;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

InkVaryings InkLitVertex(InkAttributes input)
{
    InkVaryings output = (InkVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    VertexPositionInputs positions = GetVertexPositionInputs(input.positionOS.xyz);
    output.positionCS = positions.positionCS;
    output.positionWS = positions.positionWS;
    output.normalWS = TransformObjectToWorldNormal(input.normalOS);
    output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    output.fogFactor = ComputeFogFactor(positions.positionCS.z);
    return output;
}

// Ступени яркости с мягкими переходами (как заливка, положенная в несколько слоёв).
half InkSteps(half value, half bands, half softness)
{
    half v = max(value, 0.0h) * bands;
    half band = floor(v);
    half f = v - band;
    return (band + smoothstep(0.5h - softness, 0.5h + softness, f)) / bands;
}

void InkAccumulate(Light light, half3 normalWS, half3 viewWS, inout half3 diffuse, inout half specular)
{
    half attenuation = light.distanceAttenuation * light.shadowAttenuation;
    half ndl = saturate((dot(normalWS, light.direction) + _LightWrap) / (1.0h + _LightWrap));
    diffuse += light.color * (ndl * attenuation);
    half3 halfDir = SafeNormalize(light.direction + viewWS);
    half nh = saturate(dot(normalWS, halfDir));
    half threshold = 1.0h - _SpecSize;
    specular += smoothstep(threshold, threshold + 0.012h, nh) * attenuation * Luminance(light.color);
}

half4 InkLitFragment(InkVaryings input, half facing : VFACE) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    half4 texel = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
    half alpha = texel.a * _BaseColor.a * InkBottomFade(input.uv);
    #if defined(_ALPHATEST_ON)
        clip(alpha - _Cutoff);
    #endif

    half3 normalWS = normalize(input.normalWS) * (facing >= 0 ? 1.0h : -1.0h);
    half3 viewWS = SafeNormalize(GetWorldSpaceViewDir(input.positionWS));

    // Бумага: мелкое зерно и волокна осветляют/затемняют заливку, крупные пятна — старость листа.
    half4 paper = InkTriplanar(TEXTURE2D_ARGS(_PaperMap, sampler_PaperMap), input.positionWS, normalWS, _PaperScale);
    half grain = (paper.r - 0.5h) + (paper.b - 0.5h) * 0.6h;
    half3 albedo = texel.rgb * _BaseColor.rgb;
    albedo *= 1.0h + grain * _PaperStrength;
    albedo *= 1.0h - saturate(paper.g - 0.5h) * _StainStrength;

    // Свет ламп.
    InputData inputData = (InputData)0;
    inputData.positionWS = input.positionWS;
    inputData.normalWS = normalWS;
    inputData.viewDirectionWS = viewWS;
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
    half4 shadowMask = half4(1, 1, 1, 1);

    half3 diffuse = 0;
    half specular = 0;
    Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS), input.positionWS, shadowMask);
    InkAccumulate(mainLight, normalWS, viewWS, diffuse, specular);

    #if defined(_ADDITIONAL_LIGHTS)
        uint lightCount = GetAdditionalLightsCount();
        #if USE_CLUSTER_LIGHT_LOOP
            [loop] for (uint li = 0; li < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); li++)
            {
                Light dirLight = GetAdditionalLight(li, input.positionWS, shadowMask);
                InkAccumulate(dirLight, normalWS, viewWS, diffuse, specular);
            }
        #endif
        LIGHT_LOOP_BEGIN(lightCount)
            Light light = GetAdditionalLight(lightIndex, input.positionWS, shadowMask);
            InkAccumulate(light, normalWS, viewWS, diffuse, specular);
        LIGHT_LOOP_END
    #endif

    diffuse *= _LightGain;
    half luminance = max(Luminance(diffuse), 1e-4h);
    half stepped = InkSteps(luminance, _LightBands, _BandSoftness);
    half3 litColor = diffuse * (stepped / luminance);

    half3 ambient = SampleSH(normalWS) * _AmbientGain;
    half3 color = albedo * (ambient * _ShadeColor.rgb + litColor);

    // Штриховка проступает там, где света мало; перекрёстная — в глубокой тени.
    half4 hatch = InkTriplanar(TEXTURE2D_ARGS(_HatchMap, sampler_HatchMap), input.positionWS, normalWS, _HatchScale);
    half light01 = saturate(stepped);
    half single = hatch.r * (1.0h - smoothstep(_HatchThreshold - 0.08h, _HatchThreshold + 0.08h, light01));
    half cross = hatch.g * (1.0h - smoothstep(_HatchThreshold * 0.45h - 0.06h, _HatchThreshold * 0.45h + 0.06h, light01));
    // Тушь всегда темнее заливки под ней — штрихи видны и на тёмном дереве, а не сливаются с ним.
    half3 inkOver = min(color * 0.28h, _InkColor.rgb);
    color = lerp(color, inkOver, saturate(max(single, cross)) * _HatchStrength);

    // Резкий блик (металл, стекло).
    color += _SpecTint.rgb * (InkSteps(specular, 1.0h, 0.08h) * _SpecStrength);

    // Чернильный контур по краю округлых предметов.
    half fresnel = 1.0h - saturate(dot(normalWS, viewWS));
    half rim = smoothstep(1.0h - _RimWidth, 1.0h - _RimWidth * 0.6h, fresnel);
    color = lerp(color, min(color * 0.28h, _InkColor.rgb), rim * _RimInk);

    // Плоская иллюстрация (портрет босса): рисунок почти не перекрашивается светом, только чуть темнеет в тени.
    half3 flat = albedo * _FlatTint.rgb * lerp(0.62h, 1.0h, saturate(stepped * 1.6h));
    color = lerp(color, flat, _Flatness);

    color += _EmissionColor.rgb;
    color = MixFog(color, input.fogFactor);
    return half4(color, alpha);
}

#endif

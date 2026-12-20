#ifndef CHANGINGCARD_INK_PAPER_INPUT_INCLUDED
#define CHANGINGCARD_INK_PAPER_INPUT_INCLUDED

// Общие свойства материала «чернила на бумаге»: одинаковый буфер во всех проходах (совместимость с SRP Batcher).

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

TEXTURE2D(_BaseMap);    SAMPLER(sampler_BaseMap);
TEXTURE2D(_PaperMap);   SAMPLER(sampler_PaperMap);
TEXTURE2D(_HatchMap);   SAMPLER(sampler_HatchMap);

CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    half4 _BaseColor;
    half _Cutoff;
    half4 _InkColor;
    half4 _ShadeColor;
    half _LightBands;
    half _BandSoftness;
    half _LightWrap;
    half _LightGain;
    half _AmbientGain;
    float _PaperScale;
    half _PaperStrength;
    half _StainStrength;
    float _HatchScale;
    half _HatchStrength;
    half _HatchThreshold;
    half _RimInk;
    half _RimWidth;
    half4 _SpecTint;
    half _SpecSize;
    half _SpecStrength;
    half4 _EmissionColor;
    half _Flatness;
    half4 _FlatTint;
    half _BottomFade;
CBUFFER_END

// Треплоскостная выборка в мировых координатах: бумага и штриховка одного масштаба на всех предметах сцены.
half4 InkTriplanar(TEXTURE2D_PARAM(tex, samp), float3 positionWS, half3 normalWS, float scale)
{
    half3 w = pow(abs(normalWS), 4.0h);
    w /= max(w.x + w.y + w.z, 1e-3h);
    float3 p = positionWS * scale;
    half4 x = SAMPLE_TEXTURE2D(tex, samp, p.zy);
    half4 y = SAMPLE_TEXTURE2D(tex, samp, p.xz);
    half4 z = SAMPLE_TEXTURE2D(tex, samp, p.xy);
    return x * w.x + y * w.y + z * w.z;
}

// Нижний край иллюстрации растворяется в туши неровной кистью (виден только сверху, из-за стойки).
half InkBottomFade(float2 uv)
{
    half brush = SAMPLE_TEXTURE2D(_PaperMap, sampler_PaperMap, uv * float2(3.0, 0.6)).g - 0.5h;
    return _BottomFade > 0.0h ? saturate((uv.y + brush * _BottomFade * 0.8h) / _BottomFade) : 1.0h;
}

half InkAlpha(float2 uv)
{
    half alpha = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a * _BaseColor.a * InkBottomFade(uv);
    #if defined(_ALPHATEST_ON)
        clip(alpha - _Cutoff);
    #endif
    return alpha;
}

#endif

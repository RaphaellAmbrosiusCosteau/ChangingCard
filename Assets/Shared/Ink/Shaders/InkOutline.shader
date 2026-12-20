// Чернильные линии по изломам и силуэтам (глубина + нормали) с лёгким «дрожанием» руки и бумагой листа.
// Используется эффектом InkOutlineFeature; включается только там, где в Volume есть InkOutlineVolume.
Shader "Hidden/ChangingCard/InkOutline"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend Off

        Pass
        {
            Name "InkOutline"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment InkOutlineFragment
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            TEXTURE2D(_InkPaperMap);
            SAMPLER(sampler_InkPaperMap);

            float4 _InkParams;      // x — сила линий, y — толщина (пиксели), z — чувствительность к глубине, w — к нормалям
            float4 _InkParams2;     // x — дрожание (пиксели), y — бумага поверх кадра, z — дальность затухания линий (м), w — масштаб бумаги
            half4 _InkLineColor;

            float EyeDepth(float2 uv)
            {
                return LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
            }

            half4 InkOutlineFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 color = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);

                float2 texel = _CameraDepthTexture_TexelSize.xy;
                float aspect = texel.y / texel.x;
                half4 paper = SAMPLE_TEXTURE2D(_InkPaperMap, sampler_InkPaperMap, uv * float2(aspect, 1.0) * _InkParams2.w);
                half4 paperCoarse = SAMPLE_TEXTURE2D(_InkPaperMap, sampler_InkPaperMap, uv * float2(aspect, 1.0) * _InkParams2.w * 0.23 + 0.37);

                // Дрожание руки: линия слегка гуляет и меняет толщину.
                float2 wobble = (paperCoarse.rg - 0.5) * 2.0 * _InkParams2.x * texel;
                float thickness = _InkParams.y * lerp(0.7, 1.3, paperCoarse.b);
                float2 o = texel * thickness;
                float2 c = uv + wobble;

                float d0 = EyeDepth(c);
                float d1 = EyeDepth(c + float2(o.x, o.y));
                float d2 = EyeDepth(c + float2(-o.x, -o.y));
                float d3 = EyeDepth(c + float2(-o.x, o.y));
                float d4 = EyeDepth(c + float2(o.x, -o.y));
                float depthDelta = (abs(d1 - d2) + abs(d3 - d4)) / max(d0, 1e-3);
                float depthEdge = smoothstep(0.04, 0.09, depthDelta * _InkParams.z);

                half3 n1 = SampleSceneNormals(c + float2(o.x, o.y));
                half3 n2 = SampleSceneNormals(c + float2(-o.x, -o.y));
                half3 n3 = SampleSceneNormals(c + float2(-o.x, o.y));
                half3 n4 = SampleSceneNormals(c + float2(o.x, -o.y));
                half normalDelta = length(n1 - n2) + length(n3 - n4);
                half normalEdge = smoothstep(0.45, 0.8, normalDelta * _InkParams.w);

                half edge = saturate(max(depthEdge, normalEdge));
                // Сухая кисть: тушь ложится неравномерно; вдали линии тоньше и бледнее.
                edge *= lerp(0.65, 1.0, saturate(paper.b * 1.6));
                edge *= saturate(1.0 - d0 / max(_InkParams2.z, 0.01));

                // Тушь только затемняет: на тёмном фоне линия не превращается в светлый ореол.
                half3 lineColor = min(color.rgb * 0.3, _InkLineColor.rgb);
                half3 inked = lerp(color.rgb, lineColor, edge * _InkParams.x);

                // Лист бумаги поверх всего кадра: слабое зерно и волокна, без размытия.
                half grain = (paper.r - 0.5) + (paper.b - 0.5) * 0.5;
                inked *= 1.0 + grain * _InkParams2.y;
                return half4(inked, color.a);
            }
            ENDHLSL
        }
    }
}

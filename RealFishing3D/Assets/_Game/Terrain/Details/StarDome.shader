// Звёздный купол: unlit, аддитивный (чёрный фон не виден, звёзды добавляют свет),
// смотрим ИЗНУТРИ сферы (Cull Front), глубину не пишем и не читаем — рисуется как
// бесконечный фон поверх неба. Яркость _Brightness гасит звёзды днём (ведёт NightSky).
Shader "Game/StarDome"
{
    Properties
    {
        _BaseMap ("Stars", 2D) = "black" {}
        _Brightness ("Brightness", Float) = 0
        _Tint ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-100" "RenderPipeline"="UniversalPipeline" }
        Cull Front
        ZWrite Off
        ZTest Always
        Blend One One   // аддитив

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float _Brightness;
                float4 _Tint;
            CBUFFER_END

            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 positionHCS : SV_POSITION; float2 uv : TEXCOORD0; };

            V vert (A IN)
            {
                V o;
                o.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                o.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return o;
            }

            half4 frag (V IN) : SV_Target
            {
                half3 stars = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).rgb;
                return half4(stars * _Tint.rgb * _Brightness, 1);
            }
            ENDHLSL
        }
    }
}

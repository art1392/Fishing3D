// Трава с колыханием на ветру для GPU-инстансинга (GrassField).
// URP, вершинный изгиб верхушки по синусу от мировой позиции + _Time, маска по локальной
// высоте (низ неподвижен, верх качается). Alpha-clip по текстуре, двусторонний, поддержка
// instancing (DrawMeshInstanced пишет per-instance матрицу в UNITY_MATRIX_M).
Shader "Game/GrassWind"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Color", Color) = (0.52, 0.72, 0.32, 1)
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.35
        _WindStrength ("Wind Strength", Float) = 0.12
        _WindFreq ("Wind Frequency", Float) = 2.0
        _WindDirX ("Wind Dir X", Float) = 1
        _WindDirZ ("Wind Dir Z", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }
        Cull Off

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float _Cutoff;
                float _WindStrength;
                float _WindFreq;
                float _WindDirX;
                float _WindDirZ;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float3 tint        : TEXCOORD2;
            };

            Varyings vert (Attributes IN)
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                // Начало кустика в мире (одно на инстанс) — для стабильного хэша вариации.
                float3 origin = mul(UNITY_MATRIX_M, float4(0,0,0,1)).xyz;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);

                // Колыхание: верх травинки (locY в [0,1]) гуляет, основание стоит.
                float locY = saturate(IN.positionOS.y);
                float phase = _Time.y * _WindFreq + origin.x * 0.35 + origin.z * 0.35;
                float sway = (sin(phase) + 0.3 * sin(phase * 2.3)) * _WindStrength * locY * locY;
                posWS.x += sway * _WindDirX;
                posWS.z += sway * _WindDirZ;

                // Вариация цвета по кустику: тёплый жёлто-зелёный ↔ прохладный сочный.
                float hsh = frac(sin(dot(origin.xz, float2(12.9898, 78.233))) * 43758.5453);
                float3 warm = float3(0.66, 0.70, 0.30);
                float3 cool = float3(0.36, 0.66, 0.30);
                // верхушки чуть светлее основания
                float3 tint = lerp(warm, cool, hsh) * lerp(0.78, 1.12, locY);

                Varyings OUT;
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.tint = tint;
                return OUT;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                clip(tex.a - _Cutoff);

                half3 baseCol = tex.rgb * _BaseColor.rgb * IN.tint;
                Light mainLight = GetMainLight();
                float3 n = normalize(IN.normalWS);
                float ndl = saturate(dot(n, mainLight.direction)) * 0.5 + 0.5; // half-lambert — мягко
                half3 lit = baseCol * (mainLight.color * ndl + SampleSH(n));
                return half4(lit, 1);
            }
            ENDHLSL
        }
    }
    Fallback "Universal Render Pipeline/Lit"
}

// Листва деревьев/кустов с колыханием на ветру. Непрозрачный URP-Lit + вершинный сдвиг
// кроны по синусу (фаза от мировой позиции — деревья качаются вразнобой). Ветер берётся
// из ГЛОБАЛЬНОГО параметра _GameWind (xy=направление, z=сила, w=частота), который каждый
// кадр выставляет GrassField от погоды — трава и деревья качаются согласованно.
// Ствол на этот шейдер НЕ переводим (остаётся неподвижным основанием).
Shader "Game/FoliageWind"
{
    Properties
    {
        _BaseColor ("Color", Color) = (0.2,0.4,0.2,1)
        _Smoothness ("Smoothness", Range(0,1)) = 0.1
        _SwayScale ("Sway Scale", Float) = 1.4
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float4 _GameWind; // глобальный: xy=dir, z=strength, w=freq

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float _Smoothness;
                float _SwayScale;
            CBUFFER_END

            struct A { float4 positionOS:POSITION; float3 normalOS:NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionHCS:SV_POSITION; float3 normalWS:TEXCOORD0; float3 positionWS:TEXCOORD1; };

            V vert (A IN)
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                // Крона целиком плавно гуляет (фаза от мировых координат → деревья вразнобой).
                float phase = _Time.y * _GameWind.w + posWS.x * 0.22 + posWS.z * 0.22;
                float sway = (sin(phase) + 0.35 * sin(phase * 1.9)) * _GameWind.z * _SwayScale;
                posWS.x += sway * _GameWind.x;
                posWS.z += sway * _GameWind.y;

                V o;
                o.positionWS = posWS;
                o.positionHCS = TransformWorldToHClip(posWS);
                o.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return o;
            }

            half4 frag (V IN) : SV_Target
            {
                float3 n = normalize(IN.normalWS);
                Light mainLight = GetMainLight();
                float ndl = saturate(dot(n, mainLight.direction)) * 0.6 + 0.4;
                half3 col = _BaseColor.rgb * (mainLight.color * ndl + SampleSH(n));
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    Fallback "Universal Render Pipeline/Lit"
}

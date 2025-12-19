Shader "Custom/AbstractBackground"
{
    Properties
    {
        _BaseColor("Base Color", Color) = (0.1, 0.1, 0.3, 1)
        _WaveColor("Wave Color", Color) = (0.5, 0.8, 1, 1)
        _WaveSpeed("Wave Speed", Float) = 0.5
        _WaveScale("Wave Scale", Float) = 10
        _CircleDensity("Circle Density", Float) = 5
        _GlowIntensity("Glow Intensity", Float) = 1.5
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalRenderPipeline" }

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float2 uv : TEXCOORD0;
                float4 positionHCS : SV_POSITION;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _WaveColor;
                float _WaveSpeed;
                float _WaveScale;
                float _CircleDensity;
                float _GlowIntensity;
            CBUFFER_END

            // Функция для создания круговых паттернов
            float circle(float2 uv, float2 center, float radius, float softness)
            {
                float dist = distance(uv, center);
                return smoothstep(radius, radius + softness, dist);
            }

            // Функция для шума/волн
            float noise(float2 p)
            {
                return sin(p.x * _WaveScale + _Time.y * _WaveSpeed) * 
                       cos(p.y * _WaveScale * 0.7 + _Time.y * _WaveSpeed * 0.7);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv * 2 - 1; // Преобразуем UV в [-1,1] для симметричного отображения
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;
                
                // Создаем волны
                float wavePattern = noise(uv * 2) * 0.5 + 0.5;
                wavePattern = pow(wavePattern, 3);
                
                // Создаем круги
                float circlePattern = 0;
                for (int i = 0; i < 3; i++)
                {
                    float2 offset = float2(sin(_Time.y * 0.3 + i), cos(_Time.y * 0.4 + i)) * 0.3;
                    circlePattern += circle(uv, offset, 0.2 + i * 0.1, 0.1);
                }
                
                // Комбинируем паттерны
                float finalPattern = saturate(wavePattern * 0.7 + circlePattern * 0.3);
                
                // Цвет
                half3 col = lerp(_BaseColor.rgb, _WaveColor.rgb, finalPattern);
                col *= _GlowIntensity * (1 + finalPattern * 0.5);
                
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
// Disco de los portales: su imagen gira y late, sin niebla, y se ve por las dos caras.
Shader "Submarine/PortalDisc"
{
    Properties
    {
        [NoScaleOffset] [MainTexture] _BaseMap("Imagen", 2D) = "black" {}
        _Brightness("Brillo", Float) = 1.3
        _FullRange("Entero hasta (m)", Float) = 125
        _Range("Deja de verse a (m)", Float) = 150
        _SpinSpeed("Giro (vueltas/s)", Float) = 0.05
        _PulsePeriod("Latido (s)", Float) = 3
        _PulseDepth("Parte que baja el latido", Range(0, 1)) = 0.25
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Brightness;
                float _FullRange;
                float _Range;
                float _SpinSpeed;
                float _PulsePeriod;
                half _PulseDepth;
            CBUFFER_END

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            // Los publica WaterView. Sin casco, el medio tamaño es cero.
            float4x4 _HullWorldToLocal;
            float4 _HullHalfSize;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half2 pulseAndAlpha : TEXCOORD2;
            };

            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);

                float turn, across;
                sincos(TWO_PI * frac(_SpinSpeed * _Time.y), turn, across);
                output.uv = mul(float2x2(across, -turn, turn, across), uv - 0.5) + 0.5;

                float toCamera = distance(TransformObjectToWorld(float3(0, 0, 0)), GetCameraPositionWS());
                output.pulseAndAlpha.x = 1 - _PulseDepth * (0.5 - 0.5 * cos(TWO_PI * _Time.y / _PulsePeriod));
                output.pulseAndAlpha.y = saturate((_Range - toCamera) / (_Range - _FullRange));
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // La proa entra antes que el centro del casco: sin esto cruzaría la cabina.
                float3 fromHull = abs(mul(_HullWorldToLocal, float4(input.positionWS, 1)).xyz);
                clip(all(fromHull < _HullHalfSize.xyz) ? -1 : 1);

                half3 color = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                return half4(color * _Brightness * input.pulseAndAlpha.x, input.pulseAndAlpha.y);
            }
            ENDHLSL
        }
    }
}

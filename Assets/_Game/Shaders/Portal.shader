// Portal: esfera que gira y late, sumada al fondo y sin niebla. Se ve igual por fuera que por dentro.
Shader "Submarine/Portal"
{
    Properties
    {
        [HDR] _Color("Color", Color) = (0.7, 0.2, 1.6, 1)
        _FullRange("Entera hasta (m)", Float) = 125
        _Range("Deja de verse a (m)", Float) = 150
        _Arms("Brazos de la espiral, entero", Float) = 5
        _Twist("Inclinación de los brazos", Float) = 7
        _SpinSpeed("Giro (vueltas/s)", Float) = 0.08
        _PulsePeriod("Latido (s)", Float) = 3
        _PulseDepth("Parte que baja el latido", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "DisableBatching" = "True" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _FullRange;
                float _Range;
                float _Arms;
                float _Twist;
                float _SpinSpeed;
                float _PulsePeriod;
                half _PulseDepth;
            CBUFFER_END

            // Los publica WaterView. Sin casco, el medio tamaño es cero.
            float4x4 _HullWorldToLocal;
            float4 _HullHalfSize;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 directionOS : TEXCOORD1;
                half3 color : TEXCOORD2;
            };

            bool IsInHull(float3 positionWS)
            {
                float3 fromHull = abs(mul(_HullWorldToLocal, float4(positionWS, 1)).xyz);
                return all(fromHull < _HullHalfSize.xyz);
            }

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.directionOS = positionOS;

                float toCamera = distance(TransformObjectToWorld(float3(0, 0, 0)), GetCameraPositionWS());
                half visible = saturate((_Range - toCamera) / (_Range - _FullRange));
                half pulse = 1 - _PulseDepth * (0.5 - 0.5 * cos(TWO_PI * _Time.y / _PulsePeriod));
                output.color = _Color.rgb * visible * pulse;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // La proa entra antes que el centro del casco: sin esto cruzaría la cabina.
                clip(IsInHull(input.positionWS) ? -1 : 1);

                float3 direction = normalize(input.directionOS);
                float angle = atan2(direction.z, direction.x) + TWO_PI * _SpinSpeed * _Time.y;
                half arms = 0.5 + 0.5 * sin(_Arms * angle + _Twist * direction.y);

                // En los polos los brazos se juntarían en un punto.
                arms = arms * arms * (1 - direction.y * direction.y);

                // La esfera no está deformada: su normal es la dirección desde el centro.
                half rim = 1 - abs(dot(TransformObjectToWorldDir(direction), GetWorldSpaceNormalizeViewDir(input.positionWS)));
                return half4(input.color * (0.12 + 0.5 * arms + 0.6 * rim * rim), 1);
            }
            ENDHLSL
        }
    }
}

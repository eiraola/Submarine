// Luz que se ve de lejos: un cuadrado que mira a la cámara, sumado al fondo y sin niebla.
// Su tamaño es la escala X del objeto.
Shader "Submarine/BeaconUnlit"
{
    Properties
    {
        [HDR] _Color("Color", Color) = (1, 1, 1, 1)
        _Range("Alcance (m)", Float) = 100
        _BlinkPeriod("Parpadeo (s). 0, fija", Float) = 0
        _NearFade("Se apaga al acercarse a menos de (m). 0, nunca", Float) = 0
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

            // Metros. Para que no la tape lo que la sostiene.
            #define TOWARDS_CAMERA 0.5

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Range;
                float _BlinkPeriod;
                float _NearFade;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 corner : TEXCOORD0;
                half3 color : TEXCOORD1;
            };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings output;
                float3 centerWS = TransformObjectToWorld(float3(0, 0, 0));
                float size = length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20));
                float3 positionVS = TransformWorldToView(centerWS) + float3(positionOS.xy * size, TOWARDS_CAMERA);
                output.positionCS = TransformWViewToHClip(positionVS);
                output.corner = positionOS.xy * 2;

                // Entera hasta el alcance, y se apaga en el quinto siguiente.
                float toCamera = distance(centerWS, GetCameraPositionWS());
                half visible = saturate(1 - (toCamera / _Range - 1) * 5);
                if (_NearFade > 0)
                {
                    // Al cuadrado: de cerca llena la vista y tiene que bajar deprisa.
                    half near = saturate(toCamera / _NearFade);
                    visible *= near * near;
                }

                half blink = _BlinkPeriod > 0 ? 0.5 - 0.5 * cos(TWO_PI * _Time.y / _BlinkPeriod) : 1;
                output.color = _Color.rgb * visible * blink;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half glow = saturate(1 - length(input.corner));
                return half4(input.color * glow * glow, 1);
            }
            ENDHLSL
        }
    }
}

// Haz de una brecha: láminas que suben y miran a la cámara, sumadas al fondo y sin niebla.
// La malla trae los cuatro vértices de cada lámina en su centro. Se mueven aquí, sin CPU.
Shader "Submarine/BreachBeam"
{
    Properties
    {
        [HDR] _Color("Color", Color) = (0.2, 1, 0.8, 1)
        _Size("Tamaño de lámina (m)", Float) = 0.4
        _Speed("Velocidad de subida (m/s)", Float) = 2
        _Length("Largo del haz (m), el de la malla", Float) = 100
        _Range("Empieza a verse (m)", Float) = 100
        _FullRange("Al máximo desde (m)", Float) = 20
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

            // Metros en los que aparecen y desaparecen en los extremos, para que no salten.
            #define END_FADE 5

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Size;
                float _Speed;
                float _Length;
                float _Range;
                float _FullRange;
            CBUFFER_END

            // Los publica WaterView. Sin casco, el medio tamaño es cero.
            float4x4 _HullWorldToLocal;
            float4 _HullHalfSize;

            struct Attributes
            {
                float3 centerOS : POSITION;
                float2 corner : TEXCOORD0;
                float2 variation : TEXCOORD1; // tamaño y velocidad
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 corner : TEXCOORD0;
                half3 color : TEXCOORD1;
            };

            bool IsInHull(float3 positionWS, float size)
            {
                float3 fromHull = abs(mul(_HullWorldToLocal, float4(positionWS, 1)).xyz);
                return _HullHalfSize.x > 0 && all(fromHull < _HullHalfSize.xyz + size);
            }

            // Según lo lejos que esté la cámara del eje del haz.
            half BeamIntensity(float3 cameraWS)
            {
                float3 fromBeam = cameraWS - TransformObjectToWorld(float3(0, 0, 0));
                fromBeam.y = max(abs(fromBeam.y) - _Length / 2, 0);
                return saturate((_Range - length(fromBeam)) / (_Range - _FullRange));
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float size = _Size * input.variation.x;
                float height = frac(input.centerOS.y / _Length + 0.5 + _Time.y * _Speed * input.variation.y / _Length) * _Length;
                float3 centerWS = TransformObjectToWorld(float3(input.centerOS.x, height - _Length / 2, input.centerOS.z));
                float3 cameraWS = GetCameraPositionWS();

                // A menos de 1 m de la cámara se apagan, para no tapar la vista.
                half visible = BeamIntensity(cameraWS)
                    * saturate(distance(centerWS, cameraWS) - 1)
                    * saturate(min(height, _Length - height) / END_FADE);
                if (visible <= 0 || IsInHull(centerWS, size))
                {
                    size = 0;
                }

                output.positionCS = TransformWViewToHClip(TransformWorldToView(centerWS) + float3(input.corner * size, 0));
                output.corner = input.corner * 2;
                output.color = _Color.rgb * visible;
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

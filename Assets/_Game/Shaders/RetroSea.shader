// Superficie del mar del aspecto retro: azul y turquesa, con vetas y espuma clara. Solo se ve desde fuera del agua.
// Sin pases de profundidad: así la textura de profundidad guarda lo que hay debajo y sale espuma donde el agua lo toca.
Shader "Submarine/RetroSea"
{
    Properties
    {
        _DeepColor("Azul", Color) = (0.03, 0.17, 0.37, 1)
        _LightColor("Turquesa", Color) = (0.08, 0.5, 0.52, 1)
        _FoamColor("Espuma", Color) = (0.75, 0.86, 0.84, 1)
        _StreakWidth("Ancho de las vetas, en metros", Float) = 1.6
        _StreakLength("Largo de las vetas, en metros", Float) = 14
        _Speed("Metros por segundo", Float) = 1.2
        _ShoreFoam("Espuma en las orillas, en metros", Float) = 0.7
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DistanceFog.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _LightColor;
                half4 _FoamColor;
                float _StreakWidth;
                float _StreakLength;
                float _Speed;
                float _ShoreFoam;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            float Hash(float2 cell)
            {
                float3 p = frac(cell.xyx * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p), part = p - cell;
                part = part * part * (3 - 2 * part);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), part.x),
                    lerp(Hash(cell + float2(0, 1)), Hash(cell + 1), part.x), part.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 sea = input.positionWS.xz;
                float drift = _Time.y * _Speed;

                // Manchas grandes: dónde es turquesa. También tuercen las vetas, para que no salgan rectas.
                float large = Noise(sea / 38 + drift / 60) * 0.65 + Noise(sea / 13 - drift / 40) * 0.35;
                float2 streak = float2(sea.x + (large - 0.5) * 14, sea.y + drift) / float2(_StreakWidth, _StreakLength);

                // De lejos las vetas son más finas que un píxel: se apagan hasta su media.
                float detail = saturate(1.5 - fwidth(streak.x) * 1.5);
                float veins = lerp(0.5, Noise(streak) * 0.6 + Noise(streak * float2(2.7, 1.9) + 17) * 0.4, detail);
                float flecks = Noise(streak * float2(1.7, 2.3) + float2(41, drift * 0.05));

                half light = saturate(smoothstep(0.35, 0.75, large) * 0.75 + smoothstep(0.55, 0.8, veins) * 0.5);
                half3 color = lerp(_DeepColor.rgb, _LightColor.rgb, light) * lerp(0.75, 1.2, veins);

                half foam = smoothstep(0.74, 0.84, flecks * 0.7 + veins * 0.3 + (large - 0.5) * 0.25) * detail;

                float below = LinearEyeDepth(LoadSceneDepth(uint2(input.positionCS.xy)), _ZBufferParams) - input.positionCS.w;
                foam = max(foam, step(below, _ShoreFoam * (0.35 + Noise(sea * 1.5 + drift * 0.4))));

                color = lerp(color, _FoamColor.rgb, foam * 0.85);
                return half4(BlendDistanceFog(color, input.positionCS), 1);
            }
            ENDHLSL
        }
    }
}

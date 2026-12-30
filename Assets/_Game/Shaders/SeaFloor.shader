// Fondo del mar: arena en lo llano y roca en lo inclinado, con la posición en el mundo en vez de UV.
// El rojo del vértice dice lo clara y lisa que es la arena: así se ven los caminos.
Shader "Submarine/SeaFloor"
{
    Properties
    {
        [Header(Arena)]
        [NoScaleOffset] _SandMap("Color", 2D) = "gray" {}
        [NoScaleOffset] [Normal] _SandNormal("Normales", 2D) = "bump" {}
        _SandColor("Tinte", Color) = (0.5, 0.44, 0.34, 1)
        _PathColor("Tinte en los caminos", Color) = (0.86, 0.77, 0.58, 1)
        _SandSize("Metros por repetición", Float) = 7
        _PathSmoothing("Alisado en los caminos", Range(0, 1)) = 0.4

        [Header(Roca)]
        [NoScaleOffset] _RockMap("Color", 2D) = "gray" {}
        [NoScaleOffset] [Normal] _RockNormal("Normales", 2D) = "bump" {}
        _RockColor("Tinte", Color) = (0.5, 0.48, 0.45, 1)
        _RockSize("Metros por repetición", Float) = 14

        [Header(Mezcla)]
        _SandAngle("Arena hasta (grados)", Range(0, 90)) = 25
        _RockAngle("Roca desde (grados)", Range(0, 90)) = 40
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _SandColor;
            half4 _PathColor;
            half4 _RockColor;
            float _SandSize;
            float _RockSize;
            half _PathSmoothing;
            half _SandAngle;
            half _RockAngle;
        CBUFFER_END

        // Los pone WaterView: la caja del casco y, a bordo, de las salas, que se meten en la roca por popa.
        float4x4 _HullWorldToLocal;
        float4 _HullHalfSize;

        // La pone WorldOrigin: lo que está subido el mar en este equipo. Sin restarla, la roca cambiaría de dibujo al moverlo.
        float _SeaHeight;

        void ClipHull(float3 positionWS)
        {
            float3 fromHull = abs(mul(_HullWorldToLocal, float4(positionWS, 1)).xyz);
            clip(all(fromHull < _HullHalfSize.xyz) ? -1 : 1);
        }

        struct Attributes
        {
            float3 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            half clarity : TEXCOORD2;
        };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            output.positionWS = TransformObjectToWorld(input.positionOS);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.clarity = input.color.r;
            return output;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            // Las variantes que usa PC_RPAsset, con Forward+.
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _LIGHT_FALLOFF_QUADRATIC
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_SandMap); SAMPLER(sampler_SandMap);
            TEXTURE2D(_SandNormal); SAMPLER(sampler_SandNormal);
            TEXTURE2D(_RockMap); SAMPLER(sampler_RockMap);
            TEXTURE2D(_RockNormal); SAMPLER(sampler_RockNormal);

            // Manchas grandes, con las mismas texturas mucho más estiradas: rompen la repetición de lejos.
            #define LARGE_SCALE 0.23
            #define LARGE_CONTRAST 1.4
            #define EDGE_SCALE 0.7

            half3 SampleSand(float3 positionWS, half3 normalWS, half clarity, out half3 detailedNormal)
            {
                float2 uv = positionWS.xz / _SandSize;
                half large = SAMPLE_TEXTURE2D(_SandMap, sampler_SandMap, uv * LARGE_SCALE).g;

                // En el borde del camino, las dos arenas se mezclan a manchas de varios tamaños.
                half patches = large + SAMPLE_TEXTURE2D(_SandMap, sampler_SandMap, uv * EDGE_SCALE).g - 1;
                half path = smoothstep(0.05, 0.95, clarity + patches * 1.5 * (1 - abs(2 * clarity - 1)));
                half3 bump = UnpackNormal(SAMPLE_TEXTURE2D(_SandNormal, sampler_SandNormal, uv));
                bump.xy *= 1 - path * _PathSmoothing;
                detailedNormal = normalize(half3(normalWS.xz + bump.xy, normalWS.y).xzy);

                half3 color = SAMPLE_TEXTURE2D(_SandMap, sampler_SandMap, uv).rgb;
                color = lerp(color, 0.5, path * _PathSmoothing);
                return color * 2 * lerp(_SandColor.rgb, _PathColor.rgb, path) * (1 + (large - 0.5) * LARGE_CONTRAST * (1 - path * _PathSmoothing));
            }

            half3 SampleRock(float3 positionWS, half3 normalWS, out half3 detailedNormal)
            {
                half3 weights = pow(abs(normalWS), 4);
                weights /= weights.x + weights.y + weights.z;
                positionWS.y -= _SeaHeight;
                float2 uvX = positionWS.zy / _RockSize;
                float2 uvY = positionWS.xz / _RockSize;
                float2 uvZ = positionWS.xy / _RockSize;

                half3 color = SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, uvX).rgb * weights.x
                    + SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, uvY).rgb * weights.y
                    + SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, uvZ).rgb * weights.z;
                half large = SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, uvX * LARGE_SCALE).g * weights.x
                    + SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, uvY * LARGE_SCALE).g * weights.y
                    + SAMPLE_TEXTURE2D(_RockMap, sampler_RockMap, uvZ * LARGE_SCALE).g * weights.z;

                half3 bumpX = UnpackNormal(SAMPLE_TEXTURE2D(_RockNormal, sampler_RockNormal, uvX));
                half3 bumpY = UnpackNormal(SAMPLE_TEXTURE2D(_RockNormal, sampler_RockNormal, uvY));
                half3 bumpZ = UnpackNormal(SAMPLE_TEXTURE2D(_RockNormal, sampler_RockNormal, uvZ));
                detailedNormal = normalize(normalWS + half3(0, bumpX.y, bumpX.x) * weights.x
                    + half3(bumpY.x, 0, bumpY.y) * weights.y + half3(bumpZ.xy, 0) * weights.z);
                return color * 2 * _RockColor.rgb * (1 + (large - 0.5) * LARGE_CONTRAST);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                ClipHull(input.positionWS);
                half3 normalWS = normalize(input.normalWS);
                half3 sandNormal, rockNormal;
                half3 rock = SampleRock(input.positionWS, normalWS, rockNormal);
                half3 sand = SampleSand(input.positionWS, normalWS, input.clarity, sandNormal);

                // Lo claro de la roca sobresale antes de la arena.
                half sandShare = smoothstep(cos(radians(_RockAngle)), cos(radians(_SandAngle)),
                    normalWS.y - (dot(rock, 0.33) - 0.4) * 0.1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = lerp(rock, sand, sandShare);
                surface.occlusion = 1;
                surface.alpha = 1;

                InputData data = (InputData)0;
                data.positionWS = input.positionWS;
                data.positionCS = input.positionCS;
                data.normalWS = normalize(lerp(rockNormal, sandNormal, sandShare));
                data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                data.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                data.shadowMask = half4(1, 1, 1, 1);
                data.bakedGI = SampleSH(data.normalWS);
                data.preExposureMultiplier = GetPreExposureMultiplier();

                half4 color = UniversalFragmentBlinnPhong(data, surface, false, false, true, false);
                return half4(BlendDistanceFog(color.rgb, input.positionCS), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            half Frag(Varyings input) : SV_Target
            {
                ClipHull(input.positionWS);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        // Sin él, la oclusión ambiental no vería el fondo.
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"

            half4 Frag(Varyings input) : SV_Target
            {
                ClipHull(input.positionWS);
                return half4(PackNormalWSToTexture(normalize(input.normalWS)), 0);
            }
            ENDHLSL
        }
    }
}

// Bases, por dentro y por fuera: como URP Lit, con óxido y algas encima. Con los dos a 0, se ve igual que Lit.
// Las manchas salen de la posición en el mundo: siguen de una pieza a otra y no se repiten.
Shader "Submarine/BaseWear"
{
    Properties
    {
        [Header(Desgaste)]
        _Rust("Óxido", Range(0, 1)) = 0.3
        _Algae("Algas", Range(0, 1)) = 0.3
        _RustColor("Color del óxido", Color) = (0.52, 0.26, 0.08, 1)
        _AlgaeColor("Color de las algas", Color) = (0.24, 0.4, 0.14, 1)
        _PatchSize("Tamaño de las manchas (m)", Range(0.2, 3)) = 0.8
        _WetHeight("Altura desde el suelo con más desgaste (m)", Range(0.1, 10)) = 1
        [NoScaleOffset] _NoiseMap("Azar de las manchas", 3D) = "gray" {}

        [Header(Material)]
        [NoScaleOffset] [MainTexture] _BaseMap("Color", 2D) = "white" {}
        [MainColor] _BaseColor("Tinte", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _EmissionMap("Luz propia: lo que brilla queda limpio", 2D) = "black" {}
        [HDR] _EmissionColor("Brillo", Color) = (1, 1, 1, 1)
        _Smoothness("Lisura", Range(0, 1)) = 0.25
        _Metallic("Metal", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" "UniversalMaterialType" = "Lit" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        // Igual en todas las pasadas: lo pide el SRP Batcher.
        CBUFFER_START(UnityPerMaterial)
            half4 _RustColor;
            half4 _AlgaeColor;
            half4 _BaseColor;
            half4 _EmissionColor;
            float _PatchSize;
            float _WetHeight;
            half _Rust;
            half _Algae;
            half _Smoothness;
            half _Metallic;
        CBUFFER_END

        struct Attributes
        {
            float3 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            // En z, metros sobre el origen del objeto: el suelo de la base por fuera y el de cada celda, en su piso, por dentro.
            float3 uvAndHeight : TEXCOORD2;
        };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            output.positionWS = TransformObjectToWorld(input.positionOS);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.uvAndHeight = float3(input.uv, output.positionWS.y - UNITY_MATRIX_M._m13);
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

            // Las de Lit que usa PC_RPAsset, con Forward+.
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _LIGHT_FALLOFF_QUADRATIC
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
            TEXTURE3D(_NoiseMap); SAMPLER(sampler_NoiseMap);

            // Nivel de la textura con el que se compara cada punto para hallar juntas y grietas, y lo que se realza la resta.
            #define COARSE_LEVEL 5
            #define SEAM_GAIN 5

            // Valores al azar por lado de la textura, que se repite.
            #define NOISE_SIZE 32

            // De 0 a 1, con un valor al azar por metro, y suave de uno a otro. Lejos del origen, la parte entera se quita antes de leer.
            half Noise(float3 position)
            {
                float3 cell = floor(position);
                float3 share = position - cell;
                share *= share * (3 - 2 * share);
                return SAMPLE_TEXTURE3D_LOD(_NoiseMap, sampler_NoiseMap, frac(cell / NOISE_SIZE) + (share + 0.5) / NOISE_SIZE, 0).r;
            }

            // Dos tonos planos, como en la textura: un cerco claro que deja ver lo de debajo y el centro, casi opaco.
            void AddLayer(half value, half edge, half3 color, half amount, inout SurfaceData surface)
            {
                // Borde nítido, y de lejos lo justo para que no parpadee.
                half blur = max(0.02, fwidth(value));
                half rim = smoothstep(edge, edge + blur, value) * amount;
                half core = smoothstep(edge + 0.06, edge + 0.06 + blur, value) * amount;
                color *= 0.7 + 0.5 * Luminance(surface.albedo);
                surface.albedo = lerp(surface.albedo, color * lerp(1.3, 0.9, core), rim * 0.5 + core * 0.35);
                surface.smoothness *= 1 - rim;
            }

            void ApplyWear(Varyings input, half3 normalWS, half light, half clean, inout SurfaceData surface)
            {
                float3 position = input.positionWS / _PatchSize;
                half patches = Noise(position);

                // Estirado en vertical: chorretones en las paredes y manchas pequeñas en lo llano.
                half streaks = Noise(position.zyx * float3(5.3, 0.9, 5.3) + 17.3);
                half low = saturate(1 - input.uvAndHeight.z / _WetHeight);

                // No hay máscara de juntas: es junta lo más oscuro que su alrededor en la propia textura.
                half around = Luminance(SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, input.uvAndHeight.xy, COARSE_LEVEL).rgb);
                half seam = saturate((around - light) * SEAM_GAIN);

                half up = saturate(normalWS.y);
                half rust = patches * 0.5 + streaks * 0.5 + low * 0.12 + seam * 0.22 - up * 0.06;
                AddLayer(rust, lerp(0.88, 0.52, _Rust), _RustColor.rgb, _Rust > 0 ? clean : 0, surface);

                // Al revés que el óxido, para que no crezcan en el mismo sitio. Nunca en los techos.
                half algae = (1 - patches) * 0.6 + streaks * 0.4 + max(low, up) * 0.3 + low * up * 0.1 + min(normalWS.y, 0) * 0.3;
                AddLayer(algae, lerp(1.1, 0.8, _Algae), _AlgaeColor.rgb, _Algae > 0 ? clean : 0, surface);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 normalWS = normalize(input.normalWS);
                half3 glow = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uvAndHeight.xy).rgb;

                SurfaceData surface = (SurfaceData)0;
                half3 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvAndHeight.xy).rgb;
                surface.albedo = base * _BaseColor.rgb;
                surface.metallic = _Metallic;
                surface.smoothness = _Smoothness;
                surface.emission = glow * _EmissionColor.rgb;
                surface.occlusion = 1;
                surface.alpha = 1;

                // Limpio también lo que brilla muy poco, como el fondo de las pantallas.
                half clean = saturate(1 - 400 * Max3(glow.r, glow.g, glow.b));
                UNITY_BRANCH
                if (_Rust + _Algae > 0)
                {
                    ApplyWear(input, normalWS, Luminance(base), clean, surface);
                }

                InputData data = (InputData)0;
                data.positionWS = input.positionWS;
                data.positionCS = input.positionCS;
                data.normalWS = normalWS;
                data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                data.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                data.shadowMask = half4(1, 1, 1, 1);
                data.bakedGI = SampleSH(normalWS);
                data.preExposureMultiplier = GetPreExposureMultiplier();

                half4 color = UniversalFragmentPBR(data, surface, false, true, false, false, true, false, true);
                return half4(BlendDistanceFog(color.rgb, input.positionCS), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            float4 ShadowVert(Attributes input) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(input.positionOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 toLight = normalize(_LightPosition - positionWS);
            #else
                float3 toLight = _LightDirection;
            #endif
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, toLight)));
            }

            half4 Frag() : SV_Target
            {
                return 0;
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
                return input.positionCS.z;
            }
            ENDHLSL
        }

        // Para la oclusión ambiental.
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
                return half4(PackNormalWSToTexture(normalize(input.normalWS)), 0);
            }
            ENDHLSL
        }
    }
}

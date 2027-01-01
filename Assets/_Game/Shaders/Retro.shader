// Filtro de pantalla del aspecto retro: baja resolución, pocos colores con tramado y líneas de monitor.
// Lo pone FullScreenPassRendererFeature tras el posprocesado. El HUD se dibuja después y no lo lleva.
Shader "Submarine/Retro"
{
    Properties
    {
        _Lines("Líneas de alto", Float) = 360
        _Levels("Tonos por canal", Range(4, 64)) = 32
        _Dither("Tramado", Range(0, 1)) = 1
        _Scanlines("Líneas de monitor", Range(0, 1)) = 0.14
        _Tint("Tinte", Color) = (1.05, 1.01, 0.95, 1)
        _Saturation("Saturación", Range(0, 2)) = 1
        _Contrast("Contraste", Range(0.5, 1.5)) = 1.03
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        Pass
        {
            Name "Retro"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Lines;
                half _Levels;
                half _Dither;
                half _Scanlines;
                half _Saturation;
                half _Contrast;
            CBUFFER_END

            static const half Bayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

            half3 Load(float2 pixel)
            {
                return LOAD_TEXTURE2D_X(_BlitTexture, clamp(pixel, 0, _ScreenParams.xy - 1)).rgb;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // Bloques de píxeles enteros: con tamaños partidos, unos saldrían más anchos que otros.
                float size = max(1, round(_ScreenParams.y / _Lines));
                float2 pixel = floor(input.positionCS.xy);
                float2 cell = floor(pixel / size);
                float2 corner = cell * size;

                // Media de cuatro puntos: con uno solo, los bordes finos parpadean al moverse.
                float near = floor(size * 0.25), far = floor(size * 0.75);
                half3 color = (Load(corner + near) + Load(corner + float2(near, far)) + Load(corner + float2(far, near)) + Load(corner + far)) * 0.25;

                // En sRGB los tonos quedan repartidos como los ve el ojo: lo oscuro no se junta en dos bandas.
                color = LinearToSRGB(saturate(color));
                color = lerp(Luminance(color), color, _Saturation) * _Tint.rgb;

                // El contraste gira en un tono oscuro: con 0,5 taparía el fondo del mar.
                color = saturate((color - 0.15) * _Contrast + 0.15);

                uint2 dot4 = (uint2)cell % 4;
                half threshold = (Bayer[dot4.y * 4 + dot4.x] + 0.5) / 16 - 0.5;
                color = saturate(floor(color * (_Levels - 1) + 0.5 + threshold * _Dither) / (_Levels - 1));

                color *= 1 - _Scanlines * (size > 1 && pixel.y - corner.y >= size - 1);
                return half4(SRGBToLinear(color), 1);
            }
            ENDHLSL
        }
    }
}

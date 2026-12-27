using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Submarine.World.Editor
{
    /// <summary>Crea las texturas del fondo, de arena y de roca, con ruido que se repite sin costura.</summary>
    static class SeaFloorTextures
    {
        const string Folder = "Assets/_Game/Textures/";
        const int Size = 512;

        // Cuánto se inclinan las normales, en píxeles de altura.
        const float SandRelief = 6f;
        const float RockRelief = 14f;

        [MenuItem("Submarine/Mapa/Generar texturas del fondo")]
        static void Build()
        {
            Save("Sand", SandHeight, SandRelief, contrast: 0.45f);
            Save("Rock", RockHeight, RockRelief, contrast: 0.75f);
        }

        // Ondas suaves y grano.
        static float SandHeight(float u, float v)
        {
            var bend = Layers(u, v, 3, 3, 3, seed: 1) - 0.5f;
            var ripple = Mathf.Sin(2f * Mathf.PI * (8f * v + 2f * u + 3f * bend)) * 0.5f + 0.5f;
            return 0.3f * ripple * Noise(u, v, 4, 4, seed: 2) + 0.35f * Layers(u, v, 6, 6, 3, seed: 3)
                + 0.3f * Layers(u, v, 64, 64, 2, seed: 4);
        }

        // Bloques tumbados de dos tamaños, separados por grietas, con grano.
        static float RockHeight(float u, float v)
        {
            var bend = 0.09f * (Layers(u, v, 4, 4, 4, seed: 5) - 0.5f);
            return 0.35f * Blocks(u + bend, v - bend, 4, 7, seed: 6) + 0.2f * Blocks(u - bend, v + bend, 9, 15, seed: 7)
                + 0.25f * Layers(u, v + bend, 3, 8, 4, seed: 8) + 0.2f * Layers(u, v, 24, 32, 3, seed: 9);
        }

        // Cada bloque, a su altura y algo inclinado. Baja al llegar a los vecinos.
        static float Blocks(float u, float v, int cellsX, int cellsY, int seed)
        {
            const float crackWidth = 0.12f;
            u *= cellsX;
            v *= cellsY;
            int cellX = Mathf.FloorToInt(u), cellY = Mathf.FloorToInt(v);
            float nearest = float.MaxValue, second = float.MaxValue, height = 0f;
            for (var y = cellY - 1; y <= cellY + 1; y++)
            {
                for (var x = cellX - 1; x <= cellX + 1; x++)
                {
                    var random = new WorldRandom(WorldRandom.Hash(seed, (x + cellsX) % cellsX, (y + cellsY) % cellsY));
                    var toCenter = new Vector2(x + (float)random.Unit() - u, y + (float)random.Unit() - v);
                    var distance = toCenter.magnitude;
                    if (distance < nearest)
                    {
                        second = nearest;
                        nearest = distance;
                        height = 0.4f + 0.5f * (float)random.Unit() + toCenter.x * ((float)random.Unit() - 0.5f)
                            + toCenter.y * ((float)random.Unit() - 0.5f);
                    }
                    else
                    {
                        second = Mathf.Min(second, distance);
                    }
                }
            }

            return height * Smooth(Mathf.Clamp01((second - nearest) / crackWidth + 0.35f));
        }

        static void Save(string name, Func<float, float, float> getHeight, float relief, float contrast)
        {
            var heights = new float[Size * Size];
            var sum = 0f;
            for (var i = 0; i < heights.Length; i++)
            {
                heights[i] = getHeight((float)(i % Size) / Size, (float)(i / Size) / Size);
                sum += heights[i];
            }

            // Gris medio: el color lo pone el material.
            var average = sum / heights.Length;
            var colors = new Color[heights.Length];
            var normals = new Color[heights.Length];
            for (var i = 0; i < heights.Length; i++)
            {
                int x = i % Size, y = i / Size;
                var slope = new Vector2(At(x + 1, y) - At(x - 1, y), At(x, y + 1) - At(x, y - 1)) * relief;
                var normal = new Vector3(-slope.x, -slope.y, 1f).normalized;
                normals[i] = new Color(normal.x * 0.5f + 0.5f, normal.y * 0.5f + 0.5f, normal.z * 0.5f + 0.5f);
                var shade = Mathf.Clamp01(0.5f + (heights[i] - average) * contrast * 1.5f);
                colors[i] = new Color(shade, shade, shade);
            }

            Import(name, colors, TextureImporterType.Default);
            Import(name + "Normal", normals, TextureImporterType.NormalMap);

            float At(int x, int y) => heights[(y + Size) % Size * Size + (x + Size) % Size];
        }

        static void Import(string name, Color[] pixels, TextureImporterType type)
        {
            var texture = new Texture2D(Size, Size, TextureFormat.RGB24, false);
            texture.SetPixels(pixels);
            var path = Folder + name + ".png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = type;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.anisoLevel = 4;
            importer.SaveAndReimport();
        }

        // Varias capas de ruido, cada una el doble de fina y la mitad de fuerte. De 0 a 1.
        static float Layers(float u, float v, int cellsX, int cellsY, int count, int seed)
        {
            float value = 0f, total = 0f, strength = 1f;
            for (var i = 0; i < count; i++)
            {
                value += strength * Noise(u, v, cellsX << i, cellsY << i, seed * 100 + i);
                total += strength;
                strength /= 2f;
            }

            return value / total;
        }

        // Ruido de Perlin que vuelve a empezar al llegar a 1.
        static float Noise(float u, float v, int cellsX, int cellsY, int seed)
        {
            u = Mathf.Repeat(u, 1f) * cellsX;
            v = Mathf.Repeat(v, 1f) * cellsY;
            int x = (int)u, y = (int)v;
            u -= x;
            v -= y;
            var blendX = Smooth(u);
            var value = Mathf.Lerp(
                Mathf.Lerp(Corner(0, 0), Corner(1, 0), blendX), Mathf.Lerp(Corner(0, 1), Corner(1, 1), blendX), Smooth(v));
            return Mathf.Clamp01(value * 0.7f + 0.5f);

            float Corner(int right, int up)
            {
                var hash = (uint)WorldRandom.Hash(seed, (x + right) % cellsX, (y + up) % cellsY);
                var angle = 2f * Mathf.PI * (hash % 1024) / 1024f;
                return Mathf.Cos(angle) * (u - right) + Mathf.Sin(angle) * (v - up);
            }
        }

        static float Smooth(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);
    }
}

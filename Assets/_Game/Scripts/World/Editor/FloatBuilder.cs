using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Submarine.World.Editor
{
    /// <summary>
    /// Crea el flotador del naufragio inicial, con su malla y su textura, y lo pone en la escena.
    /// Es igual en todos los mapas. Bajo los pecios que pueden salir y su botín queda llano.
    /// </summary>
    static class FloatBuilder
    {
        const string MeshPath = "Assets/_Game/Models/WreckFloat.asset";
        const string TexturePath = "Assets/_Game/Textures/WreckFloat.png";
        const string MaterialPath = "Assets/_Game/Materials/WreckFloat.mat";
        const string SettingsPath = "Assets/_Game/Settings/WorldSettings.asset";
        const string ScenePath = "Assets/_Game/Scenes/Surface.unity";
        const string FloatName = "WreckFloat";
        const string ShipName = "Wreck";
        const string SolidLayer = "World";

        const int Sides = 192;
        const int Rows = 64;
        const int TextureWidth = 2048;
        const int TextureHeight = 1024;

        // Partes de la malla del centro de arriba al de abajo: cubierta, tubo y panza.
        const float DeckEnd = 0.35f;
        const float TubeEnd = 0.75f;

        // El tubo hinchado del borde, en metros. Las costuras lo estrechan.
        const float Radius = 41f;
        const float TubeRadius = 4.6f;
        const float TubeHeight = -1.8f;
        const float TubeLastAngle = -2.2f;
        const int Seams = 16;
        const float SeamDepth = 0.17f;
        const float BellyDepth = 11.5f;

        const float DeckWave = 1.1f;
        const float FlatMargin = 1.5f;
        const float FlatFade = 4f;

        static readonly Color Orange = new Color(0.42f, 0.25f, 0.18f);
        static readonly Color Cream = new Color(0.52f, 0.49f, 0.41f);
        static readonly Color Canvas = new Color(0.36f, 0.36f, 0.31f);
        static readonly Color Belly = new Color(0.27f, 0.27f, 0.24f);
        static readonly Color Grime = new Color(0.13f, 0.15f, 0.12f);

        // Lo que ocupan todos los pecios, desde el centro del flotador.
        static Rect ship;
        static readonly List<Vector2> Loot = new List<Vector2>();

        [MenuItem("Submarine/Escenario/Crear flotador")]
        static void Run()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var roots = new List<GameObject>(scene.GetRootGameObjects());
            var wreck = roots.Find(root => root.name == ShipName);
            var site = AssetDatabase.LoadAssetAtPath<WorldSettings>(SettingsPath).FloatPosition;
            var center = new Vector3(site.x, wreck.transform.position.y, site.y);
            FindFlatParts(wreck, center);

            var view = roots.Find(root => root.name == FloatName);
            if (view == null)
            {
                view = new GameObject(FloatName, typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
                SceneManager.MoveGameObjectToScene(view, scene);
            }

            view.layer = LayerMask.NameToLayer(SolidLayer);
            view.transform.position = center;
            var mesh = SaveMesh();
            view.GetComponent<MeshFilter>().sharedMesh = mesh;
            view.GetComponent<MeshCollider>().sharedMesh = mesh;
            var renderer = view.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = SaveMaterial(SaveTexture());
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        static void FindFlatParts(GameObject wreck, Vector3 center)
        {
            var bounds = new Bounds(wreck.transform.position, Vector3.zero);
            foreach (var part in wreck.GetComponentsInChildren<MeshRenderer>(true))
            {
                bounds.Encapsulate(part.bounds);
            }

            ship = new Rect(bounds.min.x - center.x, bounds.min.z - center.z, bounds.size.x, bounds.size.z);
            Loot.Clear();
            foreach (var place in wreck.GetComponentsInChildren<Place>(true))
            {
                for (var item = 0; item < place.ItemCount; item++)
                {
                    foreach (var point in place.GetPoints(item))
                    {
                        Loot.Add(new Vector2(point.position.x - center.x, point.position.z - center.z));
                    }
                }
            }
        }

        // Forma

        /// <param name="row">De 0, el centro de arriba, a 1, el de abajo.</param>
        static Vector3 GetPoint(float angle, float row)
        {
            var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            var tube = TubeRadius * (1f - SeamDepth * GetSeam(angle));
            var tubeCenter = GetOutline(angle) - tube;

            // Donde el tubo asoma por encima de la cubierta.
            var firstAngle = Mathf.PI - Mathf.Asin(-TubeHeight / tube);
            float radius, height;
            if (row < DeckEnd)
            {
                radius = row / DeckEnd * (tubeCenter + tube * Mathf.Cos(firstAngle));
                height = GetDeckHeight(direction * radius);
            }
            else if (row < TubeEnd)
            {
                var around = Mathf.Lerp(firstAngle, TubeLastAngle, (row - DeckEnd) / (TubeEnd - DeckEnd));
                radius = tubeCenter + tube * Mathf.Cos(around);
                height = TubeHeight + tube * Mathf.Sin(around);
            }
            else
            {
                var toCenter = (row - TubeEnd) / (1f - TubeEnd);
                radius = (1f - toCenter) * (tubeCenter + tube * Mathf.Cos(TubeLastAngle));
                var start = TubeHeight + tube * Mathf.Sin(TubeLastAngle);
                height = Mathf.Lerp(start, -BellyDepth, Mathf.Sin(toCenter * Mathf.PI / 2f));

                // Gajos, que se pierden hacia el centro.
                height += 0.9f * GetSeam(angle) * Mathf.Sin(toCenter * Mathf.PI);
            }

            return new Vector3(direction.x * radius, height, direction.y * radius);
        }

        static float GetOutline(float angle)
        {
            return Radius + 2.6f * Mathf.Sin(3f * angle + 0.7f) + 1.9f * Mathf.Sin(5f * angle + 2.1f) + 1.1f * Mathf.Sin(8f * angle);
        }

        // De 0 a 1 en cada costura.
        static float GetSeam(float angle) => Mathf.Pow(Mathf.Abs(Mathf.Cos(angle * Seams / 2f)), 10f);

        static float GetDeckHeight(Vector2 point)
        {
            var toFlat = Vector2.Distance(point, Vector2.Max(ship.min, Vector2.Min(ship.max, point)));
            foreach (var loot in Loot)
            {
                toFlat = Mathf.Min(toFlat, Vector2.Distance(point, loot));
            }

            var wave = Mathf.Sin(point.x * 0.42f + 1f) * Mathf.Cos(point.y * 0.37f) + 0.5f * Mathf.Sin((point.x + point.y) * 0.6f);
            return wave / 1.5f * DeckWave * Mathf.SmoothStep(0f, 1f, (toFlat - FlatMargin) / FlatFade);
        }

        static Mesh SaveMesh()
        {
            const int column = Rows + 1;
            var vertices = new Vector3[(Sides + 1) * column];
            var uvs = new Vector2[vertices.Length];
            var triangles = new List<int>();
            for (var side = 0; side <= Sides; side++)
            {
                for (var row = 0; row <= Rows; row++)
                {
                    var uv = new Vector2((float)side / Sides, (float)row / Rows);
                    var corner = side * column + row;
                    vertices[corner] = GetPoint(uv.x * 2f * Mathf.PI, uv.y);
                    uvs[corner] = uv;
                    if (side == Sides || row == Rows)
                    {
                        continue;
                    }

                    if (row > 0)
                    {
                        triangles.AddRange(new[] { corner, corner + column, corner + 1 + column });
                    }

                    if (row < Rows - 1)
                    {
                        triangles.AddRange(new[] { corner, corner + 1 + column, corner + 1 });
                    }
                }
            }

            // El centro de arriba solo tiene la segunda mitad de cada celda, y el de abajo, la primera.
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
            if (mesh == null)
            {
                mesh = new Mesh();
                AssetDatabase.CreateAsset(mesh, MeshPath);
            }

            mesh.Clear();
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.triangles = triangles.ToArray();
            mesh.RecalculateNormals();
            JoinNormals(mesh, column);
            mesh.RecalculateTangents();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        // La primera columna y la última están en el mismo sitio, y también todos los vértices de cada centro.
        static void JoinNormals(Mesh mesh, int column)
        {
            var normals = mesh.normals;
            for (var row = 0; row < column; row++)
            {
                var last = Sides * column + row;
                normals[row] = normals[last] = (normals[row] + normals[last]).normalized;
            }

            for (var side = 0; side <= Sides; side++)
            {
                normals[side * column] = Vector3.up;
                normals[side * column + Rows] = Vector3.down;
            }

            mesh.normals = normals;
        }

        // Aspecto

        static Texture2D SaveTexture()
        {
            var texture = new Texture2D(TextureWidth, TextureHeight, TextureFormat.RGB24, false);
            var pixels = new Color[TextureWidth * TextureHeight];
            for (var y = 0; y < TextureHeight; y++)
            {
                for (var x = 0; x < TextureWidth; x++)
                {
                    pixels[y * TextureWidth + x] = GetColor((x + 0.5f) / TextureWidth * 2f * Mathf.PI, (y + 0.5f) / TextureHeight);
                }
            }

            texture.SetPixels(pixels);
            File.WriteAllBytes(TexturePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(TexturePath);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
        }

        static Color GetColor(float angle, float row)
        {
            var point = GetPoint(angle, row);
            var stains = GetNoise(point, 7f);
            var spots = GetNoise(point, 1.3f);
            Color color;
            if (row < DeckEnd)
            {
                // Paños cosidos cada 6 m.
                color = Canvas * (0.85f + 0.3f * stains);
                var seam = Mathf.Min(Mathf.PingPong(point.x + 100f, 3f), Mathf.PingPong(point.z + 100f, 3f));
                color *= Mathf.Lerp(0.6f, 1f, seam / 0.18f);
            }
            else if (row < TubeEnd)
            {
                // Dos gajos de cada color, con la pintura saltada a ronchas.
                var isOrange = Mathf.Repeat(angle / (2f * Mathf.PI) * Seams + 0.5f, 4f) < 2f;
                var worn = Mathf.InverseLerp(0.56f, 0.66f, 0.6f * stains + 0.4f * spots);
                color = isOrange ? Color.Lerp(Orange, Cream * 0.85f, worn) : Color.Lerp(Cream, Canvas, worn);
            }
            else
            {
                color = Belly;
            }

            // Suciedad: más abajo y en las costuras.
            var low = Mathf.InverseLerp(1f, -7f, point.y);
            var dirt = Mathf.Clamp01(0.75f * GetSeam(angle) * (row < DeckEnd ? 0f : 1f) + 0.45f * low + 0.9f * (spots - 0.45f));
            color = Color.Lerp(color, Grime, dirt * 0.75f);
            color.a = 1f;
            return color;
        }

        // De 0 a 1. Por la posición y no por la textura: así no se estira hacia el centro ni tiene costura.
        static float GetNoise(Vector3 point, float width)
        {
            var x = point.x / width + 50f;
            var z = point.z / width + 50f;
            return 0.6f * Mathf.PerlinNoise(x, z + point.y / width) + 0.4f * Mathf.PerlinNoise(2.1f * x + 7f, 2.1f * z - 2.1f * point.y / width);
        }

        static Material SaveMaterial(Texture2D texture)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, MaterialPath);
            }

            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", 0.12f);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}

using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Submarine.Piloting.Editor
{
    /// <summary>
    /// Genera el relieve de la primera capa hasta que llegue el procedural (F10): mallas, haces y prefab.
    /// Todas las caras miran al agua, porque la física no ve las traseras. Medidas en metros; +X es el este y +Z el norte.
    /// </summary>
    // Sus tablas son constantes: no hay nada que limpiar al entrar en Play.
    [NoAutoStaticsCleanup]
    static class ProvisionalSeabedBuilder
    {
        readonly struct Hole
        {
            public readonly string Name;
            public readonly Vector2 Center;
            public readonly float Radius;

            public Hole(string name, float east, float north, float diameter)
            {
                Name = name;
                Center = new Vector2(east, north);
                Radius = diameter / 2f;
            }
        }

        // Los centros caen en un vértice de la rejilla: así el fondo de las depresiones es exacto.
        static readonly Hole[] Breaches =
        {
            new Hole("A", -85f, -75f, 40f),
            new Hole("B", 95f, 60f, 50f)
        };

        static readonly Hole[] Depressions =
        {
            new Hole("1", 80f, -90f, 50f),
            new Hole("2", -90f, 50f, 50f),
            new Hole("3", 20f, -60f, 30f)
        };

        const string MeshFolder = "Assets/_Game/Terrain/";
        const string MaterialFolder = "Assets/_Game/Materials/";
        const string PrefabPath = "Assets/_Game/Prefabs/ProvisionalSeabed.prefab";
        const string WorldLayer = "World";

        const float FloorHeight = -500f;
        const float RockThickness = 20f;
        const float DepressionDepth = 12f;

        const float Side = 300f;
        const float CellSize = 2.5f;

        const float RimWidth = 6f;
        const float RimSkirt = 1f;
        const int RimSides = 64;

        // Junto a la brecha, lo que la rejilla se mete bajo la corona, y lo que se aparta del pozo.
        const float RimDip = 1f;
        const float HoleMargin = 0.5f;

        const float BeamHeight = -490f;
        const float BeamLength = 100f;
        const float BeamRadius = 5f;
        const int BeamFlakes = 300;

        // Holgura de los límites de la malla: el shader agranda y mueve las láminas.
        const float BeamBoundsMargin = 2f;

        [MenuItem("Submarine/Relieve provisional/Generar")]
        static void Build()
        {
            var rock = LoadMaterial("Seabed");
            var rim = LoadMaterial("BreachRim");
            var beam = LoadMaterial("BreachBeam");
            var beamMesh = SaveMesh("BreachBeam", FillBeam);

            var root = new GameObject("ProvisionalSeabed");
            try
            {
                AddSolid(root, "Floor", new Vector3(0f, FloorHeight, 0f), rock,
                    SaveMesh("Floor", mesh => FillGrid(mesh, GetFloorOffset, facesUp: true)));
                AddSolid(root, "Ceiling", new Vector3(0f, FloorHeight - RockThickness, 0f), rock,
                    SaveMesh("Ceiling", mesh => FillGrid(mesh, GetRimDip, facesUp: false)));

                foreach (var breach in Breaches)
                {
                    var name = "BreachRim" + breach.Name;
                    AddSolid(root, name, new Vector3(breach.Center.x, FloorHeight, breach.Center.y), rim,
                        SaveMesh(name, mesh => FillRim(mesh, breach.Radius)));

                    var column = AddPart(root, "BreachBeam" + breach.Name,
                        new Vector3(breach.Center.x, BeamHeight, breach.Center.y), beam, beamMesh);
                    column.shadowCastingMode = ShadowCastingMode.Off;
                    column.receiveShadows = false;
                }

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }

            AssetDatabase.SaveAssets();
        }

        static Material LoadMaterial(string name)
        {
            return AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + name + ".mat");
        }

        // Rellena la malla que ya exista, para conservar su GUID.
        static Mesh SaveMesh(string name, Action<Mesh> fill)
        {
            var path = MeshFolder + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            var isNew = mesh == null;
            if (isNew)
            {
                mesh = new Mesh();
            }

            mesh.Clear();
            fill(mesh);
            if (isNew)
            {
                AssetDatabase.CreateAsset(mesh, path);
            }

            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static void AddSolid(GameObject root, string name, Vector3 position, Material material, Mesh mesh)
        {
            var part = AddPart(root, name, position, material, mesh);
            part.gameObject.layer = LayerMask.NameToLayer(WorldLayer);
            part.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        static MeshRenderer AddPart(GameObject root, string name, Vector3 position, Material material, Mesh mesh)
        {
            var part = new GameObject(name);
            part.transform.SetParent(root.transform);
            part.transform.position = position;
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        // Suelo y techo

        static float GetFloorOffset(Vector2 point)
        {
            foreach (var depression in Depressions)
            {
                var distance = Vector2.Distance(point, depression.Center);
                if (distance < depression.Radius)
                {
                    return -DepressionDepth * (1f + Mathf.Cos(Mathf.PI * distance / depression.Radius)) / 2f;
                }
            }

            return -GetRimDip(point);
        }

        static float GetRimDip(Vector2 point)
        {
            foreach (var breach in Breaches)
            {
                var underRim = breach.Radius + RimWidth - Vector2.Distance(point, breach.Center);
                if (underRim > 0f)
                {
                    return Mathf.Min(RimDip, underRim / RimWidth);
                }
            }

            return 0f;
        }

        static void FillGrid(Mesh mesh, Func<Vector2, float> getOffset, bool facesUp)
        {
            var cells = Mathf.RoundToInt(Side / CellSize);
            var row = cells + 1;
            var vertices = new Vector3[row * row];
            for (var i = 0; i < vertices.Length; i++)
            {
                var point = GetGridPoint(i % row, i / row);
                vertices[i] = new Vector3(point.x, getOffset(point), point.y);
            }

            var triangles = new List<int>();
            for (var z = 0; z < cells; z++)
            {
                for (var x = 0; x < cells; x++)
                {
                    if (!IsInBreach(GetGridPoint(x, z)))
                    {
                        var corner = z * row + x;
                        AddQuad(triangles, corner, corner + row, corner + row + 1, corner + 1, isFlipped: !facesUp);
                    }
                }
            }

            FinishMesh(mesh, vertices, triangles);
        }

        static Vector2 GetGridPoint(int x, int z) => new Vector2(x, z) * CellSize - Vector2.one * (Side / 2f);

        static bool IsInBreach(Vector2 cellCorner)
        {
            foreach (var breach in Breaches)
            {
                var nearest = Vector2.Max(cellCorner, Vector2.Min(breach.Center, cellCorner + Vector2.one * CellSize));
                if (Vector2.Distance(nearest, breach.Center) < breach.Radius + HoleMargin)
                {
                    return true;
                }
            }

            return false;
        }

        // Borde de la brecha

        static void FillRim(Mesh mesh, float radius)
        {
            // Radio y altura. Recorrido así, el agua queda siempre a la derecha.
            var outside = radius + RimWidth;
            var profile = new[]
            {
                new Vector2(outside, -RimSkirt),
                new Vector2(outside, 0f),
                new Vector2(radius, 0f),
                new Vector2(radius, -RockThickness),
                new Vector2(outside, -RockThickness),
                new Vector2(outside, -RockThickness + RimSkirt)
            };

            // Cada franja lleva sus propios vértices, para que las aristas se vean marcadas.
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (var strip = 0; strip < profile.Length - 1; strip++)
            {
                var first = vertices.Count;
                for (var side = 0; side < RimSides; side++)
                {
                    var angle = 2f * Mathf.PI * side / RimSides;
                    vertices.Add(GetRimPoint(profile[strip], angle));
                    vertices.Add(GetRimPoint(profile[strip + 1], angle));

                    var current = first + side * 2;
                    var next = first + (side + 1) % RimSides * 2;
                    AddQuad(triangles, current, current + 1, next + 1, next, isFlipped: false);
                }
            }

            FinishMesh(mesh, vertices.ToArray(), triangles);
        }

        static Vector3 GetRimPoint(Vector2 profilePoint, float angle)
        {
            return new Vector3(profilePoint.x * Mathf.Cos(angle), profilePoint.y, profilePoint.x * Mathf.Sin(angle));
        }

        // Haz

        /// <summary>Los cuatro vértices de cada lámina están en su centro: la abre el shader.</summary>
        static void FillBeam(Mesh mesh)
        {
            // Semilla fija: el resultado es el mismo cada vez que se genera.
            var random = new System.Random(1);
            var vertices = new List<Vector3>();
            var corners = new List<Vector2>();
            var variations = new List<Vector2>();
            var triangles = new List<int>();
            for (var i = 0; i < BeamFlakes; i++)
            {
                // La raíz los reparte por igual en el círculo.
                var distance = BeamRadius * Mathf.Sqrt((float)random.NextDouble());
                var angle = 2f * Mathf.PI * (float)random.NextDouble();
                var height = BeamLength * ((float)random.NextDouble() - 0.5f);
                var center = new Vector3(distance * Mathf.Cos(angle), height, distance * Mathf.Sin(angle));

                // Tamaño y velocidad respecto a los del material.
                var variation = new Vector2(0.5f + (float)random.NextDouble(), 0.5f + (float)random.NextDouble());

                AddQuad(triangles, vertices.Count, vertices.Count + 1, vertices.Count + 2, vertices.Count + 3, isFlipped: false);
                corners.Add(new Vector2(-0.5f, -0.5f));
                corners.Add(new Vector2(-0.5f, 0.5f));
                corners.Add(new Vector2(0.5f, 0.5f));
                corners.Add(new Vector2(0.5f, -0.5f));
                for (var corner = 0; corner < 4; corner++)
                {
                    vertices.Add(center);
                    variations.Add(variation);
                }
            }

            mesh.SetVertices(vertices);
            mesh.SetUVs(0, corners);
            mesh.SetUVs(1, variations);
            mesh.SetTriangles(triangles, 0);

            var width = 2f * (BeamRadius + BeamBoundsMargin);
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(width, BeamLength + 2f * BeamBoundsMargin, width));
        }

        // Se ve por el lado desde el que a, b, c y d van en el sentido de las agujas del reloj.
        static void AddQuad(List<int> triangles, int a, int b, int c, int d, bool isFlipped)
        {
            triangles.AddRange(isFlipped ? new[] { a, c, b, a, d, c } : new[] { a, b, c, a, c, d });
        }

        static void FinishMesh(Mesh mesh, Vector3[] vertices, List<int> triangles)
        {
            mesh.vertices = vertices;
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }
    }
}

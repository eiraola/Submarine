using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Submarine.Piloting.Editor
{
    /// <summary>Genera la malla del haz que sube por las brechas.</summary>
    static class BreachBeamBuilder
    {
        const string MeshPath = "Assets/_Game/Terrain/BreachBeam.asset";

        // En metros.
        const float Length = 100f;
        const float Radius = 5f;
        const int Flakes = 300;

        // Holgura de los límites de la malla: el shader agranda y mueve las láminas.
        const float BoundsMargin = 2f;

        [MenuItem("Submarine/Mapa/Generar haz de las brechas")]
        static void Build()
        {
            // Rellena la malla que ya exista, para conservar su GUID.
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
            if (mesh == null)
            {
                mesh = new Mesh();
                AssetDatabase.CreateAsset(mesh, MeshPath);
            }

            mesh.Clear();
            Fill(mesh);
            EditorUtility.SetDirty(mesh);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Los cuatro vértices de cada lámina están en su centro: la abre el shader.</summary>
        static void Fill(Mesh mesh)
        {
            // Semilla fija: el resultado es el mismo cada vez que se genera.
            var random = new System.Random(1);
            var vertices = new List<Vector3>();
            var corners = new List<Vector2>();
            var variations = new List<Vector2>();
            var triangles = new List<int>();
            for (var i = 0; i < Flakes; i++)
            {
                // La raíz los reparte por igual en el círculo.
                var distance = Radius * Mathf.Sqrt((float)random.NextDouble());
                var angle = 2f * Mathf.PI * (float)random.NextDouble();
                var height = Length * ((float)random.NextDouble() - 0.5f);
                var center = new Vector3(distance * Mathf.Cos(angle), height, distance * Mathf.Sin(angle));

                // Tamaño y velocidad respecto a los del material.
                var variation = new Vector2(0.5f + (float)random.NextDouble(), 0.5f + (float)random.NextDouble());

                var first = vertices.Count;
                triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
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

            var width = 2f * (Radius + BoundsMargin);
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(width, Length + 2f * BoundsMargin, width));
        }
    }
}

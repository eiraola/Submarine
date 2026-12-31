using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Jobs;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

namespace Submarine.World
{
    /// <summary>
    /// Los objetos del terreno de la fosa cargada, con su malla y su colisión. Con otra fosa u otro mapa se rellenan las mismas mallas.
    /// </summary>
    public sealed class WorldTerrain : MonoBehaviour
    {
        const string PhysicsLayer = "World";
        const MeshColliderCookingOptions Cooking = MeshColliderCookingOptions.CookForFasterSimulation
            | MeshColliderCookingOptions.EnableMeshCleaning | MeshColliderCookingOptions.WeldColocatedVertices
            | MeshColliderCookingOptions.UseFastMidphase;

        static readonly ProfilerMarker LoadMarker = new ProfilerMarker("World.Terrain");
        static readonly ProfilerMarker HeightsMarker = new ProfilerMarker("World.Heights");
        static readonly ProfilerMarker ShapesMarker = new ProfilerMarker("World.Shapes");
        static readonly ProfilerMarker UploadMarker = new ProfilerMarker("World.Upload");
        static readonly ProfilerMarker BakeMarker = new ProfilerMarker("World.Bake");
        static readonly ProfilerMarker AssignMarker = new ProfilerMarker("World.Assign");
        static readonly VertexAttributeDescriptor[] VertexLayout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position),
            new VertexAttributeDescriptor(VertexAttribute.Normal),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4)
        };

        [SerializeField] WorldSettings settings;
        [SerializeField] Material material;

        readonly List<Part> parts = new List<Part>();
        WorldPlan plan;

        /// <summary>Las de todas las fosas del último mapa.</summary>
        public WorldHeights Heights { get; private set; }

        void OnDestroy()
        {
            foreach (var part in parts)
            {
                Destroy(part.Mesh);
            }
        }

        /// <summary>Las alturas de un mapa. El terreno sigue siendo el que era hasta <see cref="Load"/>.</summary>
        public void Generate(WorldPlan newPlan)
        {
            using var _ = HeightsMarker.Auto();
            plan = newPlan;
            Heights = new WorldHeights(plan, settings);
        }

        /// <summary>El terreno de una fosa, de una vez: al volver, ya se ve y se puede chocar con él.</summary>
        public void Load(int layer)
        {
            using var _ = LoadMarker.Auto();
            var sources = ListSources(new WorldMeshes(plan, settings, Heights, layer), plan.Layers[layer]);
            var shapes = new TerrainShape[sources.Count];
            using (ShapesMarker.Auto())
            {
                Parallel.For(0, shapes.Length, i => shapes[i] = sources[i].Create());
            }

            using (UploadMarker.Auto())
            {
                PrepareParts(sources);
                for (var i = 0; i < shapes.Length; i++)
                {
                    Fill(parts[i].Mesh, shapes[i]);
                }
            }

            using (BakeMarker.Auto())
            {
                Bake(sources.Count);
            }

            // Hay que asignarla otra vez aunque sea la misma: si no, la colisión sigue siendo la anterior.
            using (AssignMarker.Auto())
            {
                for (var i = 0; i < sources.Count; i++)
                {
                    parts[i].Collider.sharedMesh = parts[i].Mesh;
                }
            }
        }

        // Los nodos y los pozos, siempre en el mismo orden. Las paredes cambian con el alto de la fosa.
        static List<Source> ListSources(WorldMeshes meshes, WorldLayerPlan layer)
        {
            var sources = new List<Source>();
            var nodes = meshes.NodesPerSide;
            for (var node = 0; node < nodes * nodes; node++)
            {
                int column = node % nodes, row = node / nodes;
                sources.Add(new Source($"Floor {column} {row}", () => meshes.CreateFloor(column, row)));
                if (meshes.HasCeiling)
                {
                    sources.Add(new Source($"Ceiling {column} {row}", () => meshes.CreateCeiling(column, row)));
                }
            }

            for (var i = 0; i < layer.FloorBreaches.Count; i++)
            {
                var breach = layer.FloorBreaches[i];
                sources.Add(new Source($"FloorShaft {i}", () => meshes.CreateFloorShaft(breach)));
            }

            for (var i = 0; i < layer.CeilingBreaches.Count; i++)
            {
                var breach = layer.CeilingBreaches[i];
                sources.Add(new Source($"CeilingShaft {i}", () => meshes.CreateCeilingShaft(breach)));
            }

            const int wallSides = 4;
            var columns = meshes.WallColumns;
            for (var i = 0; i < wallSides * columns * meshes.WallRows; i++)
            {
                int side = i % wallSides, column = i / wallSides % columns, row = i / wallSides / columns;
                sources.Add(new Source($"Wall {side} {column} {row}", () => meshes.CreateWall(side, column, row)));
            }

            return sources;
        }

        // Las que ya hay se reutilizan. Las que sobran quedan apagadas y vacías, para que no ocupen.
        void PrepareParts(List<Source> sources)
        {
            while (parts.Count < sources.Count)
            {
                parts.Add(CreatePart());
            }

            for (var i = 0; i < parts.Count; i++)
            {
                var isUsed = i < sources.Count;
                parts[i].Object.SetActive(isUsed);
                if (isUsed)
                {
                    parts[i].Object.name = sources[i].Name;
                }
                else
                {
                    parts[i].Collider.sharedMesh = null;
                    parts[i].Mesh.Clear();
                }
            }
        }

        Part CreatePart()
        {
            var part = new GameObject { layer = LayerMask.NameToLayer(PhysicsLayer) };
            part.transform.SetParent(transform, false);
            var mesh = new Mesh { name = "Terrain" };
            part.AddComponent<MeshFilter>().sharedMesh = mesh;

            // Sin sombras: el techo dejaría la fosa a oscuras.
            var view = part.AddComponent<MeshRenderer>();
            view.sharedMaterial = material;
            view.shadowCastingMode = ShadowCastingMode.Off;
            view.lightProbeUsage = LightProbeUsage.Off;
            view.reflectionProbeUsage = ReflectionProbeUsage.Off;

            var solid = part.AddComponent<MeshCollider>();
            solid.cookingOptions = Cooking;
            return new Part(part, mesh, solid);
        }

        static void Fill(Mesh mesh, TerrainShape shape)
        {
            mesh.Clear();
            mesh.SetVertexBufferParams(shape.Vertices.Length, VertexLayout);
            mesh.SetVertexBufferData(shape.Vertices, 0, 0, shape.Vertices.Length);
            mesh.SetTriangles(shape.Indices, 0);
            mesh.RecalculateBounds();
        }

        // Prepara la colisión. MeshCollider la aprovecha si se cuece con las mismas opciones. En un solo hilo: en varios, la primera
        // recarga dejaba reservados unos 90 MB que ya no se devolvían.
        void Bake(int count)
        {
            using var meshes = new NativeArray<EntityId>(count, Allocator.TempJob);
            var ids = meshes;
            for (var i = 0; i < count; i++)
            {
                ids[i] = parts[i].Mesh.GetEntityId();
            }

            new BakeJob { Meshes = meshes }.Run(count);
        }

        struct BakeJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<EntityId> Meshes;

            public void Execute(int index) => Physics.BakeMesh(Meshes[index], false, Cooking);
        }

        readonly struct Part
        {
            public readonly GameObject Object;
            public readonly Mesh Mesh;
            public readonly MeshCollider Collider;

            public Part(GameObject partObject, Mesh mesh, MeshCollider collider)
            {
                Object = partObject;
                Mesh = mesh;
                Collider = collider;
            }
        }

        readonly struct Source
        {
            public readonly string Name;
            public readonly Func<TerrainShape> Create;

            public Source(string name, Func<TerrainShape> create)
            {
                Name = name;
                Create = create;
            }
        }
    }
}

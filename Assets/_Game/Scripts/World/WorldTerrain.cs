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
    /// Los objetos del terreno, con su malla y su colisión. Cada capa cuelga de una raíz que se puede apagar.
    /// Con otro mapa se rellenan las mismas mallas.
    /// </summary>
    public sealed class WorldTerrain : MonoBehaviour
    {
        const string PhysicsLayer = "World";
        const MeshColliderCookingOptions Cooking = MeshColliderCookingOptions.CookForFasterSimulation
            | MeshColliderCookingOptions.EnableMeshCleaning | MeshColliderCookingOptions.WeldColocatedVertices
            | MeshColliderCookingOptions.UseFastMidphase;

        static readonly ProfilerMarker GenerateMarker = new ProfilerMarker("World.Generate");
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
        LayerParts[] layers;

        /// <summary>Las del último mapa generado.</summary>
        public WorldHeights Heights { get; private set; }

        void OnDestroy()
        {
            foreach (var part in parts)
            {
                Destroy(part.Mesh);
            }
        }

        /// <summary>Todo el terreno del mapa, de una vez: al volver, ya se ve y se puede chocar con él.</summary>
        public void Generate(WorldPlan plan)
        {
            using var _ = GenerateMarker.Auto();
            ShowAllLayers();
            using (HeightsMarker.Auto())
            {
                Heights = new WorldHeights(plan, settings);
            }

            var sources = ListSources(new WorldMeshes(plan, settings, Heights));
            var shapes = new TerrainShape[sources.Count];
            using (ShapesMarker.Auto())
            {
                Parallel.For(0, shapes.Length, i => shapes[i] = sources[i].Create());
            }

            using (UploadMarker.Auto())
            {
                CreateParts(sources);
                for (var i = 0; i < shapes.Length; i++)
                {
                    Fill(parts[i].Mesh, shapes[i]);
                }
            }

            using (BakeMarker.Auto())
            {
                Bake();
            }

            // Hay que asignarla otra vez aunque sea la misma: si no, la colisión sigue siendo la del mapa anterior.
            using (AssignMarker.Auto())
            {
                foreach (var part in parts)
                {
                    part.Collider.sharedMesh = part.Mesh;
                }
            }
        }

        /// <summary>De la que cuelga todo lo que se apaga con una capa. Existe desde el primer mapa.</summary>
        public Transform GetLayerRoot(int layer) => layers[layer].Root;

        public bool IsLayerActive(int layer) => layers[layer].IsActive;

        /// <summary>
        /// Enciende o apaga el dibujo y la colisión de una capa. El techo y los bordes de las brechas no se apagan.
        /// Con presupuesto hay que repetirlo cada fotograma hasta que termine; una vez terminado no cuesta nada.
        /// </summary>
        /// <param name="budget">Segundos que puede gastar ahora.</param>
        public void SetLayerActive(int layer, bool isActive, double budget = double.PositiveInfinity)
        {
            var parts = layers[layer];
            if (parts.IsActive != isActive)
            {
                parts.IsActive = isActive;
                parts.DoneCount = 0;
            }

            var count = parts.Root.childCount;
            var end = Time.realtimeSinceStartupAsDouble + budget;
            while (parts.DoneCount < count && Time.realtimeSinceStartupAsDouble < end)
            {
                parts.Root.GetChild(parts.DoneCount++).gameObject.SetActive(isActive);
            }
        }

        /// <summary>
        /// Lo que se reutiliza de un mapa al siguiente cambia de capa: no puede quedarse apagado.
        /// También antes de buscar sitio lejos de todos: una capa apagada no choca. Quien las apaga por distancia las vuelve a apagar luego.
        /// </summary>
        public void ShowAllLayers()
        {
            for (var i = 0; layers != null && i < layers.Length; i++)
            {
                SetLayerActive(i, true);
            }
        }

        // Siempre las mismas y en el mismo orden, sea cual sea el mapa.
        List<Source> ListSources(WorldMeshes meshes)
        {
            var sources = new List<Source>();
            var nodes = meshes.NodesPerSide;
            for (var layer = 0; layer < settings.Layers.Count; layer++)
            {
                for (var node = 0; node < nodes * nodes; node++)
                {
                    int index = layer, column = node % nodes, row = node / nodes;
                    sources.Add(new Source($"Floor {column} {row}", layer, () => meshes.CreateFloor(index, column, row)));
                }
            }

            for (var node = 0; node < nodes * nodes; node++)
            {
                int column = node % nodes, row = node / nodes;
                sources.Add(new Source($"Ceiling {column} {row}", Source.AlwaysActive, () => meshes.CreateCeiling(column, row)));
            }

            for (var i = 0; i < settings.BreachDiameters.Count; i++)
            {
                var index = i;
                sources.Add(new Source($"BreachRim {i}", Source.AlwaysActive, () => meshes.CreateRim(index)));
            }

            const int wallSides = 4;
            for (var i = 0; i < wallSides * nodes * meshes.WallRows; i++)
            {
                int side = i % wallSides, column = i / wallSides % nodes, row = i / wallSides / nodes;
                sources.Add(new Source($"Wall {side} {column} {row}", FindLayer(meshes.WallRowHeight(row)),
                    () => meshes.CreateWall(side, column, row)));
            }

            return sources;
        }

        int FindLayer(float height)
        {
            var layer = 0;
            while (height < settings.Layers[layer].Floor)
            {
                layer++;
            }

            return layer;
        }

        void CreateParts(List<Source> sources)
        {
            if (parts.Count > 0)
            {
                return;
            }

            layers = new LayerParts[settings.Layers.Count];
            for (var i = 0; i < layers.Length; i++)
            {
                layers[i] = new LayerParts(new GameObject($"Layer {i + 1}").transform);
                layers[i].Root.SetParent(transform, false);
            }

            foreach (var source in sources)
            {
                var root = source.Layer == Source.AlwaysActive ? transform : layers[source.Layer].Root;
                parts.Add(CreatePart(source.Name, root));
            }
        }

        Part CreatePart(string partName, Transform root)
        {
            var part = new GameObject(partName) { layer = LayerMask.NameToLayer(PhysicsLayer) };
            part.transform.SetParent(root, false);
            var mesh = new Mesh { name = partName };
            part.AddComponent<MeshFilter>().sharedMesh = mesh;

            // Sin sombras: la primera capa dejaría a oscuras la segunda.
            var view = part.AddComponent<MeshRenderer>();
            view.sharedMaterial = material;
            view.shadowCastingMode = ShadowCastingMode.Off;
            view.lightProbeUsage = LightProbeUsage.Off;
            view.reflectionProbeUsage = ReflectionProbeUsage.Off;

            var solid = part.AddComponent<MeshCollider>();
            solid.cookingOptions = Cooking;
            return new Part(mesh, solid);
        }

        static void Fill(Mesh mesh, TerrainShape shape)
        {
            mesh.Clear();
            mesh.SetVertexBufferParams(shape.Vertices.Length, VertexLayout);
            mesh.SetVertexBufferData(shape.Vertices, 0, 0, shape.Vertices.Length);
            mesh.SetTriangles(shape.Indices, 0);
            mesh.RecalculateBounds();
        }

        // Prepara la colisión en varios hilos. MeshCollider la aprovecha si se cuece con las mismas opciones.
        void Bake()
        {
            using var meshes = new NativeArray<EntityId>(parts.Count, Allocator.TempJob);
            var ids = meshes;
            for (var i = 0; i < parts.Count; i++)
            {
                ids[i] = parts[i].Mesh.GetEntityId();
            }

            new BakeJob { Meshes = meshes }.Schedule(parts.Count, 1).Complete();
        }

        struct BakeJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<EntityId> Meshes;

            public void Execute(int index) => Physics.BakeMesh(Meshes[index], false, Cooking);
        }

        sealed class LayerParts
        {
            public readonly Transform Root;
            public bool IsActive = true;

            /// <summary>Hijos que ya están como dice <see cref="IsActive"/>.</summary>
            public int DoneCount;

            public LayerParts(Transform root)
            {
                Root = root;
            }
        }

        readonly struct Part
        {
            public readonly Mesh Mesh;
            public readonly MeshCollider Collider;

            public Part(Mesh mesh, MeshCollider collider)
            {
                Mesh = mesh;
                Collider = collider;
            }
        }

        readonly struct Source
        {
            public const int AlwaysActive = -1;

            public readonly string Name;
            public readonly int Layer;
            public readonly Func<TerrainShape> Create;

            public Source(string name, int layer, Func<TerrainShape> create)
            {
                Name = name;
                Layer = layer;
                Create = create;
            }
        }
    }
}

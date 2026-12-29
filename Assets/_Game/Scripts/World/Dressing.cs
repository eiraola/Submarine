using System.Collections.Generic;
using Submarine.Piloting;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Pool;

namespace Submarine.World
{
    /// <summary>
    /// Viste el terreno. Los sólidos y las piezas altas están siempre, y cuelgan de la raíz de su capa.
    /// Las demás se dibujan solo cerca de la cámara.
    /// </summary>
    // Después de Crew, que coloca la cámara.
    [DefaultExecutionOrder(10)]
    public sealed class Dressing : MonoBehaviour
    {
        const string PhysicsLayer = "World";

        static readonly ProfilerMarker GenerateMarker = new ProfilerMarker("World.Dress");
        static readonly ProfilerMarker RefreshMarker = new ProfilerMarker("World.Dressing");

        [SerializeField] WorldSettings world;
        [SerializeField] DressingSettings settings;
        [SerializeField] Material material;

        readonly List<Node> nodes = new List<Node>();
        readonly List<DressingView> tallViews = new List<DressingView>();
        readonly List<BoxCollider> boxes = new List<BoxCollider>();
        readonly List<MeshCollider> meshes = new List<MeshCollider>();
        ObjectPool<DressingView> views;
        ObjectPool<BoxCollider> boxPool;
        ObjectPool<MeshCollider> meshPool;

        // El que se veía por dentro en el fotograma anterior: hay que devolver lo que se le quitó.
        bool isCut;

        /// <summary>El submarino que se está viendo por dentro, o null. Lo pone Crew en cada fotograma.</summary>
        public Vessel Boarded { get; set; }

        /// <summary>Resume las piezas del último mapa: dos equipos con la misma cifra tienen las mismas.</summary>
        public int Check { get; private set; }

        /// <summary>De una vez, después del terreno.</summary>
        public void Generate(WorldPlan plan, WorldTerrain terrain)
        {
            using var _ = GenerateMarker.Auto();
            Check = 0;
            CreatePools();
            ReleaseAll();
            for (var layer = 0; layer < plan.Layers.Length; layer++)
            {
                var root = terrain.GetLayerRoot(layer);
                foreach (var pieces in DressingPlanner.Create(plan, world, settings, terrain.Heights, layer))
                {
                    AddNode(pieces, root);
                }
            }
        }

        // Cada fotograma: la cámara se mueve siempre.
        void LateUpdate()
        {
            var viewer = Camera.main;
            if (viewer != null)
            {
                Refresh(viewer.transform.position);
                CutOutRooms();
            }
        }

        // Cada fotograma: el casco se mueve. El terreno se recorta en su shader; estas piezas, enteras.
        void CutOutRooms()
        {
            if (Boarded == null && !isCut)
            {
                return;
            }

            isCut = Boarded != null;
            var worldToHull = isCut ? Boarded.transform.worldToLocalMatrix : Matrix4x4.identity;
            foreach (var view in tallViews)
            {
                CutOut(view, worldToHull);
            }

            foreach (var node in nodes)
            {
                if (node.ShownCount == 0)
                {
                    continue;
                }

                foreach (var view in node.Views)
                {
                    if (view != null)
                    {
                        CutOut(view, worldToHull);
                    }
                }
            }
        }

        void CutOut(DressingView view, Matrix4x4 worldToHull)
        {
            if (isCut)
            {
                view.HideIfTouches(Boarded.Settings.Interior, worldToHull);
            }
            else
            {
                view.Unhide();
            }
        }

        /// <summary>Saca y guarda unas pocas piezas pequeñas, según lo lejos que estén.</summary>
        public void Refresh(Vector3 eye)
        {
            using var _ = RefreshMarker.Auto();
            var show = settings.ShowDistance * settings.ShowDistance;
            var hide = settings.HideDistance * settings.HideDistance;
            int showsLeft = settings.MovesPerFrame, hidesLeft = settings.MovesPerFrame;
            foreach (var node in nodes)
            {
                if (node.ShownCount == 0 && node.Bounds.SqrDistance(eye) > hide)
                {
                    continue;
                }

                for (var i = 0; i < node.Pieces.Count; i++)
                {
                    var piece = node.Pieces[i];
                    var distance = (piece.Position - eye).sqrMagnitude;
                    if (node.Views[i] == null)
                    {
                        if (distance < show && showsLeft > 0)
                        {
                            showsLeft--;
                            node.ShownCount++;
                            node.Views[i] = views.Get();
                            node.Views[i].Show(settings.Models[piece.Model].Mesh, piece);
                        }
                    }
                    else if (distance > hide && hidesLeft > 0)
                    {
                        hidesLeft--;
                        node.ShownCount--;
                        views.Release(node.Views[i]);
                        node.Views[i] = null;
                    }
                }
            }
        }

        void AddNode(List<DressingPiece> pieces, Transform root)
        {
            var node = new Node();
            foreach (var piece in pieces)
            {
                Check = piece.AddTo(Check);
                var model = settings.Models[piece.Model];
                AddSolid(model, piece, root);
                if (model.Height * piece.Scale > settings.AlwaysShownHeight)
                {
                    var view = views.Get();
                    view.transform.SetParent(root, false);
                    view.Show(model.Mesh, piece);
                    tallViews.Add(view);
                }
                else
                {
                    node.Add(piece);
                }
            }

            if (node.Pieces.Count > 0)
            {
                node.Views = new DressingView[node.Pieces.Count];
                nodes.Add(node);
            }
        }

        void AddSolid(DressingModel model, DressingPiece piece, Transform root)
        {
            if (model.Shape == DressingShape.Box)
            {
                var box = boxPool.Get();
                box.center = model.Box.center;
                box.size = model.Box.size;
                PutAt(box.transform, piece, root);
                boxes.Add(box);
            }
            else if (model.Shape == DressingShape.Mesh)
            {
                var solid = meshPool.Get();
                solid.sharedMesh = model.Mesh;
                PutAt(solid.transform, piece, root);
                meshes.Add(solid);
            }
        }

        static void PutAt(Transform solid, DressingPiece piece, Transform root)
        {
            solid.SetParent(root, false);
            solid.SetPositionAndRotation(piece.Position, piece.Rotation);
            solid.localScale = Vector3.one * piece.Scale;
        }

        void CreatePools()
        {
            views ??= new ObjectPool<DressingView>(() => DressingView.Create(material, transform),
                actionOnRelease: view => view.Hide());
            boxPool ??= new ObjectPool<BoxCollider>(CreateSolid<BoxCollider>,
                solid => solid.enabled = true, solid => solid.enabled = false);
            meshPool ??= new ObjectPool<MeshCollider>(CreateSolid<MeshCollider>,
                solid => solid.enabled = true, solid => solid.enabled = false);
        }

        static T CreateSolid<T>() where T : Collider
        {
            return new GameObject("Solid") { layer = LayerMask.NameToLayer(PhysicsLayer) }.AddComponent<T>();
        }

        // Las del mapa anterior.
        void ReleaseAll()
        {
            foreach (var node in nodes)
            {
                foreach (var view in node.Views)
                {
                    if (view != null)
                    {
                        views.Release(view);
                    }
                }
            }

            foreach (var view in tallViews)
            {
                view.transform.SetParent(transform, false);
                views.Release(view);
            }

            boxes.ForEach(boxPool.Release);
            meshes.ForEach(meshPool.Release);
            nodes.Clear();
            tallViews.Clear();
            boxes.Clear();
            meshes.Clear();
        }

        // Las piezas pequeñas de un nodo, y las que están dibujadas.
        sealed class Node
        {
            public readonly List<DressingPiece> Pieces = new List<DressingPiece>();
            public DressingView[] Views;
            public Bounds Bounds;
            public int ShownCount;

            public void Add(DressingPiece piece)
            {
                if (Pieces.Count == 0)
                {
                    Bounds = new Bounds(piece.Position, Vector3.zero);
                }

                Bounds.Encapsulate(piece.Position);
                Pieces.Add(piece);
            }
        }
    }
}

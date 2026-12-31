using System.Collections.Generic;
using Unity.Netcode;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Pool;

namespace Submarine.Loot
{
    /// <summary>
    /// Los objetos del mundo. Por la red va la lista de los de la fosa cargada; el anfitrión guarda aparte los de las demás.
    /// Cada equipo dibuja con sus propias vistas los que tiene cerca.
    /// </summary>
    // Después de Crew, que coloca la cámara.
    [DefaultExecutionOrder(10)]
    public sealed class LootField : NetworkBehaviour
    {
        // Metros. Lo que se suelta queda alrededor de su dueño y sin tocar nada.
        const float DropDistance = 1f;
        const float DropClearance = 0.3f;

        // Metros. Más cerca, es el mismo que repone Refill.
        const float SamePointDistance = 0.1f;

        static readonly ProfilerMarker Marker = new ProfilerMarker("Loot.Views");

        [SerializeField] LootSettings settings;

        [Tooltip("Capas dentro de las que no se suelta nada.")]
        [SerializeField] LayerMask obstacles;

        [Header("Dibujo")]
        [Tooltip("Metros de la cámara a los que aparece un objeto.")]
        [SerializeField, Min(0f)] float showDistance = 97f;

        [Tooltip("Metros a los que se guarda. Más que el anterior, para que no entre y salga en el límite.")]
        [SerializeField, Min(0f)] float hideDistance = 105f;

        readonly Dictionary<ushort, LootView> views = new Dictionary<ushort, LootView>();
        readonly List<ushort> leftovers = new List<ushort>();

        // Solo en el anfitrión: los de las fosas que no están cargadas.
        readonly List<LootEntry> stored = new List<LootEntry>();
        byte currentLayer;

        NetworkList<LootEntry> entries;
        ObjectPool<LootView>[] pools;
        ushort lastId, highlightedId;

        public int Count => entries.Count;

        public LootEntry this[int index] => entries[index];

        void Awake()
        {
            entries = new NetworkList<LootEntry>();
            pools = new ObjectPool<LootView>[settings.Items.Count];
            for (var i = 0; i < pools.Length; i++)
            {
                var prefab = settings.Items[i].View;
                pools[i] = new ObjectPool<LootView>(() => Instantiate(prefab, transform),
                    actionOnRelease: view => view.Hide(), actionOnDestroy: DestroyView);
            }
        }

        static void DestroyView(LootView view)
        {
            // Al cerrar el juego puede haberse destruido antes.
            if (view != null)
            {
                Destroy(view.gameObject);
            }
        }

        public override void OnNetworkSpawn() => entries.OnListChanged += OnListChanged;

        public override void OnNetworkDespawn()
        {
            entries.OnListChanged -= OnListChanged;
            foreach (var view in views.Values)
            {
                // Al cerrar el juego puede haberse destruido antes.
                if (view != null)
                {
                    pools[view.Item].Release(view);
                }
            }

            views.Clear();
            foreach (var pool in pools)
            {
                pool.Clear();
            }
        }

        // Objetos

        public bool TryFind(ushort id, out LootEntry entry)
        {
            var index = IndexOf(id);
            entry = index < 0 ? default : entries[index];
            return index >= 0;
        }

        /// <summary>Solo en el anfitrión. Si queda parte, sigue siendo el mismo objeto.</summary>
        public void Take(ushort id, int count)
        {
            var index = IndexOf(id);
            var entry = entries[index];
            if (count >= entry.Stack.Count)
            {
                entries.RemoveAt(index);
                return;
            }

            entry.Stack.Count -= (byte)count;
            entries[index] = entry;
        }

        /// <summary>Solo en el anfitrión. Cada espacio ocupado es un objeto nuevo alrededor de este punto, que está libre.</summary>
        public void Drop(Vector3 center, Inventory items)
        {
            for (var slot = 0; slot < Inventory.SlotCount; slot++)
            {
                if (!items[slot].IsEmpty)
                {
                    Add(items[slot], FindDropPoint(center, slot), currentLayer);
                }
            }
        }

        Vector3 FindDropPoint(Vector3 center, int slot)
        {
            var direction = Quaternion.Euler(0f, slot * 360f / Inventory.SlotCount, 0f) * Vector3.forward;
            var point = center + direction * DropDistance;
            var isBlocked = Physics.Linecast(center, point, obstacles, QueryTriggerInteraction.Ignore)
                || Physics.CheckSphere(point, DropClearance, obstacles, QueryTriggerInteraction.Ignore);
            return isBlocked ? center : point;
        }

        /// <summary>Solo en el anfitrión. Cambia todo por esto, con identificadores nuevos.</summary>
        /// <param name="layer">La fosa cargada.</param>
        public void Restore(IReadOnlyList<LootEntry> loot, int layer)
        {
            currentLayer = (byte)layer;
            entries.Clear();
            stored.Clear();
            foreach (var entry in loot)
            {
                Add(entry.Stack, entry.Position, entry.Layer);
            }
        }

        /// <summary>Solo en el anfitrión. Guarda lo de la fosa cargada, tal como esté, y saca lo de esta.</summary>
        public void ShowLayer(int layer)
        {
            foreach (var entry in entries)
            {
                stored.Add(entry);
            }

            entries.Clear();
            currentLayer = (byte)layer;
            foreach (var entry in stored)
            {
                if (entry.Layer == currentLayer)
                {
                    entries.Add(entry);
                }
            }

            stored.RemoveAll(entry => entry.Layer == currentLayer);
        }

        /// <summary>Solo en el anfitrión. Lo de todas las fosas.</summary>
        public List<LootEntry> ListAll()
        {
            var all = new List<LootEntry>(entries.Count + stored.Count);
            foreach (var entry in entries)
            {
                all.Add(entry);
            }

            all.AddRange(stored);
            return all;
        }

        /// <summary>Solo en el anfitrión. Repone los que ya no están en su punto, en la fosa cargada. Lo demás no se toca.</summary>
        public void Refill(IReadOnlyList<LootEntry> points)
        {
            foreach (var point in points)
            {
                if (!Contains(point))
                {
                    Add(point.Stack, point.Position, currentLayer);
                }
            }
        }

        bool Contains(LootEntry point)
        {
            foreach (var entry in entries)
            {
                if (entry.Stack.Item == point.Stack.Item && Vector3.Distance(entry.Position, point.Position) < SamePointDistance)
                {
                    return true;
                }
            }

            return false;
        }

        void Add(ItemStack stack, Vector3 position, byte layer)
        {
            var entry = new LootEntry { Id = ++lastId, Stack = stack, Position = position, Layer = layer };
            if (layer == currentLayer)
            {
                entries.Add(entry);
            }
            else
            {
                stored.Add(entry);
            }
        }

        int IndexOf(ushort id)
        {
            for (var i = 0; i < entries.Count; i++)
            {
                if (entries[i].Id == id)
                {
                    return i;
                }
            }

            return -1;
        }

        // Dibujo

        /// <summary>Resalta solo este objeto. 0, ninguno.</summary>
        public void Highlight(ushort id)
        {
            if (id == highlightedId)
            {
                return;
            }

            SetHighlighted(highlightedId, false);
            SetHighlighted(id, true);
            highlightedId = id;
        }

        void SetHighlighted(ushort id, bool isHighlighted)
        {
            if (views.TryGetValue(id, out var view))
            {
                view.SetHighlighted(isHighlighted);
            }
        }

        // Solo quita: lo nuevo sale en LateUpdate, si está cerca.
        void OnListChanged(NetworkListEvent<LootEntry> change)
        {
            leftovers.Clear();
            foreach (var id in views.Keys)
            {
                if (IndexOf(id) < 0)
                {
                    leftovers.Add(id);
                }
            }

            foreach (var id in leftovers)
            {
                var view = views[id];
                views.Remove(id);
                pools[view.Item].Release(view);
            }
        }

        // Cada fotograma: la cámara se mueve siempre y puede saltar por un portal o al cambiar de espectador.
        void LateUpdate()
        {
            using var sample = Marker.Auto();
            var viewer = Camera.main;
            if (!IsSpawned || viewer == null)
            {
                return;
            }

            var eye = viewer.transform.position;
            var nearest = -1;
            var nearestDistance = showDistance * showDistance;
            for (var i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                var distance = (entry.Position - eye).sqrMagnitude;
                if (views.TryGetValue(entry.Id, out var view))
                {
                    if (distance > hideDistance * hideDistance)
                    {
                        views.Remove(entry.Id);
                        pools[view.Item].Release(view);
                    }
                }
                else if (distance < nearestDistance)
                {
                    nearest = i;
                    nearestDistance = distance;
                }
            }

            // Una por fotograma, la más cercana: al llegar a un sitio no se crean todas de golpe.
            if (nearest >= 0)
            {
                Show(entries[nearest]);
            }
        }

        void Show(LootEntry entry)
        {
            var view = pools[entry.Stack.Item].Get();
            view.Show(entry);
            view.SetHighlighted(entry.Id == highlightedId);
            views.Add(entry.Id, view);
        }
    }
}

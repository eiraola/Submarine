using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Pool;

namespace Submarine.Loot
{
    /// <summary>
    /// Los objetos del mundo. El anfitrión guarda la lista y cada equipo dibuja lo que hay en ella con sus propias vistas.
    /// </summary>
    public sealed class LootField : NetworkBehaviour
    {
        // Metros. Lo que se suelta queda alrededor de su dueño y sin tocar nada.
        const float DropDistance = 1f;
        const float DropClearance = 0.3f;

        [SerializeField] LootSettings settings;

        [Tooltip("Uno por objeto de la tabla, en su mismo orden. Cada hijo es un punto.")]
        [SerializeField] Transform[] spawnGroups;

        [Tooltip("Las ruedas de la chatarra de la segunda capa. Cada hijo es un punto. Vacío si no hay chatarra.")]
        [SerializeField] Transform scrapCogs;

        [Tooltip("Capas dentro de las que no se suelta nada.")]
        [SerializeField] LayerMask obstacles;

        readonly Dictionary<ushort, LootView> views = new Dictionary<ushort, LootView>();
        readonly List<ushort> leftovers = new List<ushort>();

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
                    actionOnRelease: view => view.Hide(), actionOnDestroy: view => Destroy(view.gameObject));
            }
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                Fill();
            }

            // Quien entra tarde recibe la lista completa sin ningún aviso de cambio.
            entries.OnListChanged += OnListChanged;
            Refresh();
        }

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
                    Add(items[slot], FindDropPoint(center, slot));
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

        /// <summary>Solo en el anfitrión. Deja el mundo como al empezar, con identificadores nuevos.</summary>
        public void ResetLoot()
        {
            entries.Clear();
            Fill();
        }

        /// <summary>Solo en el anfitrión. Cambia todo por lo guardado, con identificadores nuevos.</summary>
        public void Restore(IReadOnlyList<LootEntry> saved)
        {
            entries.Clear();
            foreach (var entry in saved)
            {
                Add(entry.Stack, entry.Position);
            }
        }

        /// <summary>
        /// Solo en el anfitrión. Aparte del resto, para añadirlas también a una partida guardada antes de que existieran.
        /// </summary>
        public void AddScrap()
        {
            if (scrapCogs != null)
            {
                AddEach(LootSettings.Cog, scrapCogs);
            }
        }

        void Add(ItemStack stack, Vector3 position)
        {
            entries.Add(new LootEntry { Id = ++lastId, Stack = stack, Position = position });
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

        void Fill()
        {
            for (var item = 0; item < spawnGroups.Length; item++)
            {
                AddEach(item, spawnGroups[item]);
            }

            AddScrap();
        }

        void AddEach(int item, Transform points)
        {
            foreach (Transform point in points)
            {
                Add(new ItemStack(item, 1), point.position);
            }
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

        void OnListChanged(NetworkListEvent<LootEntry> change) => Refresh();

        void Refresh()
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

            for (var i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (!views.ContainsKey(entry.Id))
                {
                    var view = pools[entry.Stack.Item].Get();
                    view.Show(entry);
                    views.Add(entry.Id, view);
                }
            }
        }
    }
}

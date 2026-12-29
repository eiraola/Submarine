using System.Collections.Generic;
using Submarine.Piloting;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Pool;

namespace Submarine.Player
{
    /// <summary>
    /// Los cebos que hay en el agua, hasta cuándo duran y su dibujo. Los pone y los quita el anfitrión. A quién atraen lo decide la fauna.
    /// </summary>
    public sealed class Baits : NetworkBehaviour
    {
        // Metros. Para no asomar dentro del casco si pasa por encima.
        const float ViewSize = 1f;

        [SerializeField] Vessel vessel;
        [SerializeField] DiveController dive;
        [SerializeField] BaitView prefab;

        [Tooltip("Segundos del final en los que la luz parpadea.")]
        [SerializeField, Min(0f)] float blinkTime = 10f;

        [Tooltip("Segundos entre un destello y el siguiente.")]
        [SerializeField, Min(0.1f)] float blinkPeriod = 0.5f;

        // Una por fila, en cualquier orden: cada fotograma se colocan todas.
        readonly List<BaitView> views = new List<BaitView>();

        NetworkList<BaitEntry> entries;
        ObjectPool<BaitView> pool;
        ushort lastId;

        public int Count => entries.Count;

        public BaitEntry this[int index] => entries[index];

        double Now => NetworkManager.ServerTime.Time;

        void Awake()
        {
            entries = new NetworkList<BaitEntry>();
            pool = new ObjectPool<BaitView>(() => Instantiate(prefab, transform), actionOnRelease: view => view.Hide());
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                dive.DiveEnded += Clear;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer)
            {
                dive.DiveEnded -= Clear;
            }

            foreach (var view in views)
            {
                // Al cerrar el juego puede haberse destruido antes.
                if (view != null)
                {
                    pool.Release(view);
                }
            }

            views.Clear();
        }

        // Órdenes, en el anfitrión

        /// <summary>Se queda fijo en ese punto.</summary>
        /// <param name="seconds">Lo que dura.</param>
        public void Add(Vector3 position, float seconds)
        {
            entries.Add(new BaitEntry { Id = ++lastId, Position = position, EndTime = Now + seconds });
        }

        public void Clear() => entries.Clear();

        // Cada fotograma: parpadean y el casco se mueve. Casi siempre no hay ninguno.
        void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            if (IsServer)
            {
                RemoveExpired();
            }

            while (views.Count > entries.Count)
            {
                pool.Release(views[views.Count - 1]);
                views.RemoveAt(views.Count - 1);
            }

            // Sin límite de distancia: su luz se ve más lejos que la niebla.
            for (var i = 0; i < entries.Count; i++)
            {
                if (i == views.Count)
                {
                    views.Add(pool.Get());
                }

                Show(views[i], entries[i]);
            }
        }

        void RemoveExpired()
        {
            for (var i = entries.Count - 1; i >= 0; i--)
            {
                if (Now >= entries[i].EndTime)
                {
                    entries.RemoveAt(i);
                }
            }
        }

        void Show(BaitView view, BaitEntry entry)
        {
            if (ReturnBeacon.IsNearHull(vessel.ToLocal(entry.Position), vessel.Settings.HullSize, ViewSize))
            {
                view.Hide();
            }
            else
            {
                view.Show(entry.Position, IsLit((float)(entry.EndTime - Now), blinkTime, blinkPeriod));
            }
        }

        /// <summary>Si luce ahora. Según lo que le queda, para que todos vean lo mismo.</summary>
        /// <param name="left">Segundos.</param>
        public static bool IsLit(float left, float blinkTime, float blinkPeriod)
        {
            return left > blinkTime || Mathf.Repeat(left, blinkPeriod) >= blinkPeriod / 2f;
        }
    }
}

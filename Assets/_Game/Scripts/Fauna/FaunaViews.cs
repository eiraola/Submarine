using System;
using System.Collections.Generic;
using Submarine.Player;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Pool;

namespace Submarine.Fauna
{
    /// <summary>Dibuja en este equipo los peces de la lista.</summary>
    // Después de Crew, que coloca la cámara.
    [DefaultExecutionOrder(10)]
    public sealed class FaunaViews : MonoBehaviour
    {
        static readonly ProfilerMarker Marker = new ProfilerMarker("Fauna.Views");

        [SerializeField] FaunaField field;

        [Tooltip("Uno por especie, en el mismo orden que en la fauna.")]
        [SerializeField] FishView[] prefabs;

        [Tooltip("3D. Se coloca en el jugador golpeado.")]
        [SerializeField] AudioSource hitSound;

        readonly Dictionary<ushort, FishGroup> groups = new Dictionary<ushort, FishGroup>();
        // Conjunto: con cientos de filas, quitar de una lista sería cuadrático.
        readonly HashSet<ushort> leftovers = new HashSet<ushort>();

        // Uno por especie.
        ObjectPool<FishView>[] pools;
        AudioClip warning, hit;

        void Awake()
        {
            warning = ProvisionalSounds.CreateSharkWarning();
            hit = ProvisionalSounds.CreateSharkHit();
            pools = Array.ConvertAll(prefabs, prefab => new ObjectPool<FishView>(() => Create(prefab),
                actionOnRelease: view => view.Hide(), actionOnDestroy: view => Destroy(view.gameObject)));
            field.Changed += Refresh;
            field.Struck += PlayHit;
        }

        void OnDestroy()
        {
            field.Changed -= Refresh;
            field.Struck -= PlayHit;
            Destroy(warning);
            Destroy(hit);
        }

        FishView Create(FishView prefab)
        {
            var view = Instantiate(prefab, transform);
            view.Initialize(warning);
            return view;
        }

        void PlayHit(Vector3 victim)
        {
            hitSound.transform.position = victim;
            hitSound.PlayOneShot(hit);
        }

        void Refresh()
        {
            using var sample = Marker.Auto();
            leftovers.Clear();
            // Uno a uno: UnionWith reservaría memoria.
            foreach (var id in groups.Keys)
            {
                leftovers.Add(id);
            }

            for (var i = 0; i < field.Count; i++)
            {
                var entry = field[i];
                leftovers.Remove(entry.Id);
                if (groups.TryGetValue(entry.Id, out var group))
                {
                    TrackCharge(group, field.Now);
                    group.Receive(entry, field.Now);
                }
                else
                {
                    groups.Add(entry.Id, new FishGroup(entry));
                }
            }

            foreach (var id in leftovers)
            {
                Release(groups[id]);
                groups.Remove(id);
            }

            if (!field.IsRunning)
            {
                foreach (var pool in pools)
                {
                    pool.Clear();
                }
            }
        }

        void Release(FishGroup group)
        {
            foreach (var view in group.Views)
            {
                // Al cerrar el juego puede haberse destruido antes.
                if (view != null)
                {
                    pools[group.Current.Species].Release(view);
                }
            }

            group.Views.Clear();
        }

        // Cada fotograma: los peces se mueven siempre.
        void LateUpdate()
        {
            using var sample = Marker.Auto();
            var viewer = Camera.main;
            if (!field.IsRunning || viewer == null)
            {
                return;
            }

            var now = field.Now;
            var eye = viewer.transform.position;
            var forward = viewer.transform.forward;
            var hasFilled = false;
            foreach (var group in groups.Values)
            {
                // Lejos también: su tramo sigue al día para cuando vuelva a verse.
                TrackCharge(group, now);
                group.Advance(now);
                var species = field.BehaviorOf(group.Current);
                var hasViews = group.Views.Count > 0;
                var needsViews = FaunaRules.NeedsViews(hasViews, Vector3.Distance(group.CenterAt(now), eye), field.Settings, species);
                if (hasViews && !needsViews)
                {
                    Release(group);
                }
                else if (!hasViews && needsViews && !hasFilled)
                {
                    // Uno por fotograma: quien entra tarde no los crea todos de golpe.
                    Fill(group, species.GroupSize, now);
                    hasFilled = true;
                }

                group.Draw(now, Time.deltaTime, eye, forward, FindTarget(group.Current), field.Crew.Vessel, field.Crew.IsInteriorDrawn, field.Settings, species);
            }
        }

        /// <summary>El primer pez dibujado aquí al que toca un segmento.</summary>
        /// <param name="radius">Metros del segmento al eje del pez.</param>
        /// <param name="index">Su puesto en el grupo.</param>
        /// <param name="distance">Metros desde el principio del segmento.</param>
        public bool TryHit(Vector3 from, Vector3 to, float radius, out FishEntry entry, out int index, out float distance)
        {
            entry = default;
            index = -1;
            distance = float.PositiveInfinity;
            foreach (var group in groups.Values)
            {
                var hit = group.FindHit(from, to, radius, field.BehaviorOf(group.Current), ref distance);
                if (hit >= 0)
                {
                    entry = group.Current;
                    index = hit;
                }
            }

            return index >= 0;
        }

        // Siempre antes de cambiar de tramo: el final de una embestida también golpea.
        void TrackCharge(FishGroup group, double now)
        {
            var leg = group.Current;
            if (leg.State != FishState.Charge)
            {
                return;
            }

            var local = field.Crew.FindAvatar(field.NetworkManager.LocalClientId);
            if (local == null || !local.IsAlive || !Water.IsInWater(local.transform.position))
            {
                return;
            }

            var species = field.BehaviorOf(leg);
            var body = FaunaRules.BodyCenter(local.transform.position);
            if (group.Tracker.TryPass(leg, now, species.Nose, body, out var distance) && distance < species.HitDistance)
            {
                field.ReportHitRpc(leg.Id, leg.Charge);
            }
        }

        /// <summary>A quién encara mientras avisa, donde lo ve este equipo. Null si a nadie.</summary>
        Vector3? FindTarget(FishEntry entry)
        {
            var target = entry.State == FishState.Warning ? field.Crew.FindAvatar(entry.TargetId) : null;
            return target == null ? (Vector3?)null : FaunaRules.BodyCenter(target.transform.position);
        }

        void Fill(FishGroup group, int size, double now)
        {
            for (var i = 0; i < size; i++)
            {
                var view = pools[group.Current.Species].Get();
                view.Show((float)i / size);
                group.Views.Add(view);
            }

            group.ShowState(now);
        }
    }
}

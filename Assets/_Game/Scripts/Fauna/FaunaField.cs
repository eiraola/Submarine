using System;
using System.Collections.Generic;
using Submarine.Piloting;
using Submarine.Player;
using Unity.Netcode;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Pool;

namespace Submarine.Fauna
{
    /// <summary>
    /// Los peces del Foso. El anfitrión decide y publica tramos con hora de salida; cada equipo calcula por dónde van.
    /// </summary>
    public sealed class FaunaField : NetworkBehaviour
    {
        /// <summary>Puesto de cada especie en la lista.</summary>
        public const byte Tuna = 0, Shark = 1;

        const float PopulationInterval = 0.5f;

        static readonly ProfilerMarker HostMarker = new ProfilerMarker("Fauna.Host");

        [SerializeField] FaunaSettings settings;

        [Tooltip("Una por especie, en el mismo orden que sus prefabs. La primera, los atunes; la segunda, el tiburón.")]
        [SerializeField] FishBehavior[] behaviors;
        [SerializeField] Crew crew;

        [Tooltip("Lo que un pez no puede atravesar, incluidas las zonas prohibidas.")]
        [SerializeField] LayerMask solids;

        [Tooltip("Lo que separa dos aguas: el terreno, sin zonas prohibidas.")]
        [SerializeField] LayerMask terrain;

        [Tooltip("La zona prohibida del casco. Toma su tamaño de los ajustes del submarino.")]
        [SerializeField] BoxCollider hullBarrier;

        // Solo en el anfitrión. Uno por fila y en el mismo orden.
        readonly List<FishBrain> brains = new List<FishBrain>();
        readonly ChargeLog charges = new ChargeLog();

        NetworkList<FishEntry> entries;
        FaunaWorld world;

        // Uno por especie.
        ObjectPool<FishBrain>[] pools = { };
        FaunaPopulation population;
        double nextPopulationTime;
        ushort lastId;

        /// <summary>Ha cambiado alguna fila, o se ha entrado o salido de la sesión.</summary>
        public event Action Changed;

        /// <summary>Un pez ha golpeado a un jugador, en este punto.</summary>
        public event Action<Vector3> Struck;

        /// <summary>En la sesión. Fuera de ella no hay peces ni reloj.</summary>
        public bool IsRunning { get; private set; }
        public FaunaSettings Settings => settings;

        /// <summary>Los peces de la fosa cargada.</summary>
        public FaunaLayer Layer => settings.Layers[crew.Match.Map.Layer];
        public Crew Crew => crew;
        public int Count => IsRunning ? entries.Count : 0;

        public FishEntry this[int index] => entries[index];

        public FishBehavior BehaviorOf(FishEntry entry) => behaviors[entry.Species];

        /// <summary>Metros del centro de un atún a su morro.</summary>
        public float TunaNose => behaviors[Tuna].Nose;

        /// <summary>Reloj de red, el mismo de las filas.</summary>
        public double Now => NetworkManager.ServerTime.Time;

        void Awake()
        {
            entries = new NetworkList<FishEntry>();
            hullBarrier.size = crew.Vessel.Settings.HullSize;
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                world = new FaunaWorld(new FishPaths(solids, terrain), brains) { HullSize = crew.Vessel.Settings.HullSize };
                pools = Array.ConvertAll(behaviors, species =>
                    new ObjectPool<FishBrain>(() => new FishBrain(species, world), actionOnDestroy: brain => brain.Dispose()));
                population = new FaunaPopulation(settings, behaviors[Tuna], behaviors[Shark], world.Paths, crew);
                nextPopulationTime = 0d;
                crew.Match.Map.Changed += Clear;
            }

            // Quien entra tarde recibe la lista completa sin ningún aviso de cambio.
            entries.OnListChanged += OnListChanged;
            IsRunning = true;
            Changed?.Invoke();
        }

        public override void OnNetworkDespawn()
        {
            entries.OnListChanged -= OnListChanged;
            crew.Match.Map.Changed -= Clear;
            IsRunning = false;
            ReleaseBrains();
            foreach (var pool in pools)
            {
                pool.Dispose();
            }

            pools = Array.Empty<ObjectPool<FishBrain>>();
            Changed?.Invoke();
        }

        void OnListChanged(NetworkListEvent<FishEntry> change) => Changed?.Invoke();

        // Solo en el anfitrión. En cada fotograma porque el reloj de red avanza una vez por cada uno.
        void Update()
        {
            if (!IsRunning || !IsServer)
            {
                return;
            }

            using var sample = HostMarker.Auto();
            var now = Now;
            Decide(now);
            if (now >= nextPopulationTime)
            {
                nextPopulationTime = now + PopulationInterval;
                Populate(now);
            }
        }

        void Decide(double now)
        {
            world.Now = now;
            world.Hull = crew.Vessel.HostPosition;
            world.HullRotation = crew.Vessel.HostRotation;
            world.HullVelocity = crew.Vessel.HostVelocity;
            world.Swimmers.Clear();
            world.Doors.Clear();
            world.Baits.Clear();
            for (var i = 0; i < crew.Baits.Count; i++)
            {
                if (crew.Baits[i].EndTime > now)
                {
                    world.Baits.Add(crew.Baits[i]);
                }
            }

            // Sin foreach: recorrer una interfaz reserva memoria.
            for (var i = 0; i < crew.Avatars.Count; i++)
            {
                var avatar = crew.Avatars[i];
                if (!avatar.IsAlive || avatar.IsAboard)
                {
                    continue;
                }

                var feet = avatar.HostPosition;
                if (avatar.IsInBase)
                {
                    if (crew.Passages.IsInTreasureBase(feet))
                    {
                        world.Doors.Add(FaunaRules.BodyCenter(crew.Passages.FindOutside(feet)));
                    }
                }
                else if (Water.IsInWater(feet))
                {
                    world.Swimmers.Add(new Swimmer(avatar.OwnerClientId, FaunaRules.BodyCenter(feet)));
                }
            }

            for (var i = 0; i < brains.Count; i++)
            {
                if (brains[i].Decide())
                {
                    var entry = brains[i].Entry;
                    if (entry.State == FishState.Charge)
                    {
                        charges.Record(entry);
                    }

                    entries[i] = entry;
                }
            }
        }

        void Populate(double now)
        {
            population.Refresh(Layer);
            for (var i = entries.Count - 1; i >= 0; i--)
            {
                if (population.IsForgotten(entries[i].PositionAt(now)))
                {
                    RemoveAt(i);
                }
            }

            for (var i = 0; i < settings.ShoalsPerStep && population.TryPlaceShoal(entries, now, out var spot); i++)
            {
                Add(Tuna, spot);
            }

            if (population.TryPlaceShark(entries, now, out var point))
            {
                Add(Shark, point);
            }
        }

        void Add(byte species, Vector3 position)
        {
            var entry = new FishEntry
            {
                StartTime = Now,
                TargetId = Seat.Nobody,
                From = position,
                To = position,
                Id = ++lastId,
                State = FishState.Swim,
                Species = species
            };
            var brain = pools[species].Get();
            brain.Reset(entry, Layer);
            brains.Add(brain);
            entries.Add(entry);
        }

        // Los de otra fosa u otro mapa: podrían quedar dentro de la roca.
        void Clear()
        {
            for (var i = entries.Count - 1; i >= 0; i--)
            {
                RemoveAt(i);
            }
        }

        void RemoveAt(int index)
        {
            charges.Forget(entries[index].Id);
            entries.RemoveAt(index);
            Release(brains[index]);
            brains.RemoveAt(index);
        }

        void ReleaseBrains()
        {
            foreach (var brain in brains)
            {
                Release(brain);
            }

            brains.Clear();
            charges.Clear();
        }

        void Release(FishBrain brain) => pools[brain.Entry.Species].Release(brain);

        // Pesca, en el anfitrión

        /// <summary>Dónde está ahora un atún. Falso si ya no está.</summary>
        /// <param name="fish">Su puesto en el grupo.</param>
        public bool TryFindTuna(ushort id, int fish, out Vector3 position)
        {
            position = default;
            var index = IndexOf(id);
            if (index < 0 || entries[index].Species != Tuna || fish >= behaviors[Tuna].GroupSize || entries[index].IsGone(fish))
            {
                return false;
            }

            position = entries[index].PositionAt(Now) + FaunaRules.FormationOffset(id, fish, Now, behaviors[Tuna]);
            return true;
        }

        /// <summary>El grupo huye de ese jugador.</summary>
        public void Startle(ushort id, ulong threat) => brains[IndexOf(id)].Startle(threat);

        /// <summary>Quita a uno del grupo. Sin ninguno, la fila sobra y se repone otro grupo.</summary>
        public void Remove(ushort id, int fish)
        {
            var index = IndexOf(id);
            brains[index].Remove(fish);
            var entry = brains[index].Entry;
            if (entry.IsEmpty(BehaviorOf(entry).GroupSize))
            {
                RemoveAt(index);
            }
            else
            {
                entries[index] = entry;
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

        // Golpe

        /// <summary>El equipo de la víctima avisa de que el morro la ha alcanzado. Decide el anfitrión.</summary>
        /// <param name="charge">El número de la embestida.</param>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void ReportHitRpc(ushort fishId, byte charge, RpcParams rpcParams = default)
        {
            var victim = crew.FindAvatar(rpcParams.Receive.SenderClientId);
            if (victim == null || crew.Match.Info.Phase == MatchPhase.Ended || crew.Dive.IsCrossing
                || !charges.TryFind(fishId, charge, Now, out var leg))
            {
                return;
            }

            var feet = victim.HostPosition;
            var species = BehaviorOf(leg);
            if (!FaunaRules.CanBeHit(victim.IsAlive, victim.IsAboard, Water.IsInWater(feet), victim.IsArriving, victim.Vitals.IsProtected)
                || FaunaRules.DistanceToCharge(leg, species.Nose, FaunaRules.BodyCenter(feet)) >= species.HitDistance + settings.HitMargin)
            {
                return;
            }

            // Una embestida golpea a uno como mucho.
            charges.Forget(fishId);
            var isDeadly = victim.Vitals.TakeHit(victim.Suit.ReduceHit(species.OxygenLoss), species.ProtectionTime);
            StruckRpc(victim.OwnerClientId, leg.Species, (leg.To - leg.From).normalized, isDeadly);
        }

        /// <param name="direction">De longitud 1.</param>
        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        void StruckRpc(ulong victimId, byte species, Vector3 direction, bool isDeadly)
        {
            var victim = crew.FindAvatar(victimId);
            if (victim == null)
            {
                return;
            }

            Struck?.Invoke(victim.transform.position);
            if (victim.IsOwner && !isDeadly)
            {
                victim.Vitals.ShowHit();
                victim.Knock(direction, behaviors[species].KnockDistance, behaviors[species].KnockTime);
            }
        }
    }
}

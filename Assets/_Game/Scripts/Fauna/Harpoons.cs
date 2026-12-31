using System.Collections.Generic;
using Submarine.Loot;
using Submarine.Player;
using Unity.Netcode;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Pool;

namespace Submarine.Fauna
{
    /// <summary>
    /// Los disparos del arpón. El equipo del tirador decide a qué acierta, con lo que ve, y el anfitrión lo comprueba.
    /// Los demás solo dibujan su vuelo.
    /// </summary>
    // Después de FaunaViews, que coloca los peces.
    [DefaultExecutionOrder(11)]
    public sealed class Harpoons : NetworkBehaviour
    {
        struct Flight
        {
            public HarpoonView View;
            public Vector3 Origin, Direction;
            public float Speed, Travelled;

            // Solo los de este jugador deciden algo.
            public bool IsMine;
        }

        // El último de cada jugador, según el anfitrión.
        struct Shot
        {
            public Vector3 Origin, Direction;
            public float Speed;
            public double Time;

            // Aún puede acertar.
            public bool IsOpen;
        }

        // Segundos que se perdonan al comprobar la espera y el vuelo: los avisos no tardan todos lo mismo.
        const float TimeMargin = 0.5f;

        // Metros que se perdonan entre el origen y los ojos: el anfitrión conoce al tirador con retraso.
        const float OriginMargin = 3f;

        static readonly ProfilerMarker Marker = new ProfilerMarker("Fauna.Harpoons");

        [SerializeField] FaunaField field;
        [SerializeField] FaunaViews fish;
        [SerializeField] HarpoonView prefab;

        [Tooltip("3D. Se coloca donde se dispara y donde se clava.")]
        [SerializeField] AudioSource sound;

        [Tooltip("Capas que lo paran, además del casco y los peces.")]
        [SerializeField] LayerMask obstacles;

        [Tooltip("Metros.")]
        [SerializeField, Min(1f)] float range = 20f;

        [Tooltip("Metros de su línea al eje de un pez, de cola a morro. Más lejos, no lo toca.")]
        [SerializeField, Min(0f)] float radius = 0.4f;

        readonly List<Flight> flights = new List<Flight>();

        // Solo en el anfitrión.
        readonly Dictionary<ulong, Shot> shots = new Dictionary<ulong, Shot>();

        ObjectPool<HarpoonView> pool;
        InputAction attackAction;
        AudioClip shotClip, hitClip;

        Crew Crew => field.Crew;

        void Awake()
        {
            shotClip = ProvisionalSounds.CreateHarpoonShot();
            hitClip = ProvisionalSounds.CreateHarpoonHit();
            attackAction = InputSystem.actions.FindAction("Player/Attack");
            pool = new ObjectPool<HarpoonView>(() => Instantiate(prefab, transform), actionOnRelease: view => view.Hide());
        }

        public override void OnDestroy()
        {
            Destroy(shotClip);
            Destroy(hitClip);
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            attackAction.performed += OnAttack;
            Crew.Match.Map.Changed += Clear;
        }

        public override void OnNetworkDespawn()
        {
            attackAction.performed -= OnAttack;
            Crew.Match.Map.Changed -= Clear;
            Clear();
        }

        // También al cambiar de fosa: los que iban por el agua se quedan en la anterior.
        void Clear()
        {
            shots.Clear();
            foreach (var flight in flights)
            {
                // Al cerrar el juego puede haberse destruido antes.
                if (flight.View != null)
                {
                    pool.Release(flight.View);
                }
            }

            flights.Clear();
        }

        // Tirador

        // En pausa la acción está desactivada.
        void OnAttack(InputAction.CallbackContext context)
        {
            var avatar = Crew.FindAvatar(NetworkManager.LocalClientId);
            if (avatar == null || !avatar.IsAlive || Crew.Match.Info.Phase == MatchPhase.Ended
                || !Water.IsInOpenWater(avatar.transform.position) || avatar.Suit.HarpoonCharge < 1f)
            {
                return;
            }

            if (avatar.Inventory.RoomFor(new ItemStack(LootSettings.Tuna, 1), out _) == 0)
            {
                avatar.Inventory.WarnNoRoomForTuna();
                return;
            }

            // Sale al momento, sin esperar al anfitrión.
            avatar.Suit.StartHarpoonWait();
            var direction = avatar.LookRotation * Vector3.forward;
            Launch(avatar, avatar.Eyes, direction, avatar.Suit.HarpoonSpeed, isMine: true);
            FireRpc(avatar.Eyes, direction);
        }

        // Vuelo, en todos los equipos

        void Launch(PlayerAvatar shooter, Vector3 origin, Vector3 direction, float speed, bool isMine)
        {
            var view = pool.Get();
            view.Show(origin, direction, shooter.HarpoonPosition);
            flights.Add(new Flight { View = view, Origin = origin, Direction = direction, Speed = speed, IsMine = isMine });
            Play(shotClip, origin);
        }

        // Cada fotograma, porque avanza en todos: comprueba solo el trozo recorrido. Sin disparos no hace nada.
        void LateUpdate()
        {
            using var sample = Marker.Auto();
            for (var i = flights.Count - 1; i >= 0; i--)
            {
                var flight = flights[i];
                if (Advance(ref flight))
                {
                    flights[i] = flight;
                }
                else
                {
                    pool.Release(flight.View);
                    flights.RemoveAt(i);
                }
            }
        }

        /// <returns>Falso si se acaba aquí.</returns>
        bool Advance(ref Flight flight)
        {
            var from = flight.Origin + flight.Direction * flight.Travelled;
            flight.Travelled = Mathf.Min(flight.Travelled + flight.Speed * Time.deltaTime, range);
            var length = Vector3.Distance(from, flight.Origin + flight.Direction * flight.Travelled);
            var isStopped = TryFindSolid(from, flight.Direction, ref length);
            if (fish.TryHit(from, from + flight.Direction * length, radius, out var group, out var index, out var fishDistance))
            {
                isStopped = true;
                length = fishDistance;
                if (flight.IsMine && group.Species == FaunaField.Tuna)
                {
                    HitRpc(group.Id, (byte)index);
                }
            }

            var tip = from + flight.Direction * length;
            if (isStopped)
            {
                Play(hitClip, tip);
                return false;
            }

            flight.View.MoveTo(flight.Travelled);
            return flight.Travelled < range;
        }

        /// <summary>El terreno o el casco, lo que esté antes.</summary>
        /// <param name="length">Metros que avanza. Se acorta hasta lo que lo para.</param>
        bool TryFindSolid(Vector3 from, Vector3 direction, ref float length)
        {
            var isStopped = Physics.Raycast(from, direction, out var hit, length, obstacles, QueryTriggerInteraction.Ignore);
            if (isStopped)
            {
                length = hit.distance;
            }

            var vessel = Crew.Vessel;
            var local = new Ray(vessel.ToLocal(from), Quaternion.Inverse(vessel.transform.rotation) * direction);
            if (new Bounds(Vector3.zero, vessel.Settings.HullSize).IntersectRay(local, out var toHull) && toHull <= length)
            {
                isStopped = true;
                length = Mathf.Max(0f, toHull);
            }

            return isStopped;
        }

        void Play(AudioClip clip, Vector3 position)
        {
            sound.transform.position = position;
            sound.PlayOneShot(clip);
        }

        // Anfitrión

        /// <summary>El tirador ha disparado. Si no podía, nadie más lo ve y no acierta a nada.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void FireRpc(Vector3 origin, Vector3 direction, RpcParams rpcParams = default)
        {
            var shooterId = rpcParams.Receive.SenderClientId;
            var shooter = Crew.FindAvatar(shooterId);
            if (shooter == null || !CanFire(shooter, origin, direction))
            {
                return;
            }

            var shot = new Shot
            {
                Origin = origin,
                Direction = direction.normalized,
                Speed = shooter.Suit.HarpoonSpeed,
                Time = Time.timeAsDouble,
                IsOpen = true
            };
            shots[shooterId] = shot;
            FiredRpc(shooterId, shot.Origin, shot.Direction, shot.Speed, RpcTarget.Not(shooterId, RpcTargetUse.Temp));
        }

        // Las distancias, en positivo: así un número inválido de un cliente manipulado no pasa.
        bool CanFire(PlayerAvatar shooter, Vector3 origin, Vector3 direction)
        {
            var eyes = shooter.HostPosition + Vector3.up * Water.EyeHeight;
            var hasWaited = !shots.TryGetValue(shooter.OwnerClientId, out var last)
                || Time.timeAsDouble - last.Time >= shooter.Suit.HarpoonWait - TimeMargin;
            return shooter.IsAlive && Crew.Match.Info.Phase != MatchPhase.Ended && !shooter.IsArriving
                && Water.IsInOpenWater(shooter.HostPosition) && hasWaited
                && Vector3.Distance(origin, eyes) <= OriginMargin && direction.sqrMagnitude > 0f;
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        void FiredRpc(ulong shooterId, Vector3 origin, Vector3 direction, float speed, RpcParams rpcParams)
        {
            // De más lejos no se vería.
            var viewer = Camera.main;
            var shooter = Crew.FindAvatar(shooterId);
            if (viewer != null && shooter != null && Vector3.Distance(viewer.transform.position, origin) <= field.Settings.DrawDistance + range)
            {
                Launch(shooter, origin, direction, speed, isMine: false);
            }
        }

        /// <summary>El tirador ve que ha acertado a este atún.</summary>
        /// <param name="index">Su puesto en el grupo.</param>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void HitRpc(ushort fishId, byte index, RpcParams rpcParams = default)
        {
            var shooterId = rpcParams.Receive.SenderClientId;
            var shooter = Crew.FindAvatar(shooterId);
            if (shooter == null || !shots.TryGetValue(shooterId, out var shot) || !shot.IsOpen)
            {
                return;
            }

            // Un disparo, un atún como mucho.
            shot.IsOpen = false;
            shots[shooterId] = shot;
            var isRecent = Time.timeAsDouble - shot.Time <= range / shot.Speed + TimeMargin;
            if (!shooter.IsAlive || !isRecent || !field.TryFindTuna(fishId, index, out var position)
                || !FaunaRules.IsOnShot(position, shot.Origin, shot.Direction, range, radius + field.TunaNose + field.Settings.HitMargin))
            {
                return;
            }

            // Si se le ha llenado el inventario durante el vuelo, escapa.
            field.Startle(fishId, shooterId);
            if (shooter.Inventory.TryGive(LootSettings.Tuna))
            {
                field.Remove(fishId, index);
            }
        }
    }
}

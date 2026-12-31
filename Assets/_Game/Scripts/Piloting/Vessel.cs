using System;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace Submarine.Piloting
{
    /// <summary>
    /// El submarino. El anfitrión lo mueve; los demás ven su posición y su estado.
    /// Quien va a bordo camina en una copia quieta e invisible de la cabina, y se dibuja dentro del casco.
    /// </summary>
    // Primero se mueve y golpea; después deciden la inmersión y la partida.
    [DefaultExecutionOrder(-10)]
    public sealed class Vessel : NetworkBehaviour
    {
        /// <summary>Donde está la copia de la cabina. Apartada en X del mar.</summary>
        public static readonly Vector3 CabinOrigin = new Vector3(-1000f, 1000f, 0f);
        const float CabinMaxX = -500f;

        // Sin mandos durante este tiempo, el piloto se da por perdido y el submarino deja de bajar.
        const float ControlsTimeout = 0.5f;
        const float StateInterval = 0.1f;

        // Hueco que el casco deja siempre con lo que toca.
        const float ContactMargin = 0.05f;

        // Con rumbo 90 o 270 exactos, BoxCast no ve una malla que tiene pegada. Girado, sí; en la proa son 2 cm.
        const float OverlapTurn = 0.2f;

        // Metros y grados. Más cerca de su sitio que esto, ya está colocado.
        const float DockedDistance = 0.1f;
        const float DockedAngle = 1f;

        [SerializeField] VesselSettings settings;
        [SerializeField] Rigidbody body;
        [SerializeField] NetworkTransform networkTransform;
        [SerializeField] Transform interior;
        [SerializeField] Seat pilotSeat;
        [SerializeField] Seat radarSeat;

        [SerializeField] Seat periscopeSeat;

        [Tooltip("Capas con las que choca el casco.")]
        [SerializeField] LayerMask obstacles;

        readonly NetworkVariable<VesselState> state = new NetworkVariable<VesselState>();
        readonly NetworkVariable<int> speedLevel = new NetworkVariable<int>(1);
        readonly NetworkVariable<int> depthLevel = new NetworkVariable<int>(1);

        // Un bit por Station.
        readonly NetworkVariable<byte> stations = new NetworkVariable<byte>();
        readonly NetworkVariable<EnergyAllocation> energy = new NetworkVariable<EnergyAllocation>();
        readonly NetworkVariable<int> energyLimit = new NetworkVariable<int>();

        GameObject cabin;

        // Las del casco, que se ven, y las de la copia, que chocan y a las que se apunta, en el orden de Station.
        StationView[] hullStations, cabinStations;
        VesselMotion motion;
        VesselControls controls;
        ulong controlsSender;
        float controlsTime, controlsUnlockTime, nextStateTime;

        // Posición y rumbo simulados. El Transform va interpolado, un poco por detrás.
        Vector3 position, startPosition;
        float heading, startHeading;

        // Mientras cruza de una fosa a otra: su vertical al empezar, y si ya espera quieto al otro lado.
        float crossingVertical;
        bool isHeld;

        // m/s en el mundo: avance y vertical juntos, antes de que un choque los pare.
        Vector3 stepVelocity;

        // m/s. La mayor contra una superficie en este paso.
        float impactSpeed;

        /// <summary>Solo en el anfitrión. m/s contra la superficie: uno por paso como mucho, con la mayor.</summary>
        public event Action<float> Hit;

        /// <summary>Solo en el anfitrión. El reparto antes y después de un recorte.</summary>
        public event Action<EnergyAllocation, EnergyAllocation> EnergyTrimmed;

        public VesselSettings Settings => settings;

        /// <summary>Lo comparte el anfitrión, unas 10 veces por segundo.</summary>
        public VesselState State => state.Value;

        /// <summary>Metros. En el anfitrión, la del último paso de física; en los demás, la compartida.</summary>
        public float Depth => IsServer ? SeaLevel.DepthOf(position) : state.Value.Depth;

        /// <summary>Solo en el anfitrión. La del último paso de física, sin interpolar.</summary>
        public Vector3 HostPosition => position;

        /// <summary>Solo en el anfitrión. El rumbo del último paso de física.</summary>
        public Quaternion HostRotation => Quaternion.Euler(0f, heading, 0f);

        /// <summary>Solo en el anfitrión. m/s en el mundo. Cero en el eje que un choque haya parado.</summary>
        public Vector3 HostVelocity => HostRotation * new Vector3(0f, motion.Vertical, motion.Forward);

        /// <summary>Solo en el anfitrión. Pasa de una fosa a otra: no obedece los mandos y nada lo daña.</summary>
        public bool IsCrossing { get; private set; }

        public Seat PilotSeat => pilotSeat;
        public Seat RadarSeat => radarSeat;

        /// <summary>Quien lo ocupa está de pie, y solo si se ha comprado.</summary>
        public Seat PeriscopeSeat => periscopeSeat;

        /// <summary>Desde 1. Su efecto está en <see cref="VesselSettings.SpeedLevels"/>.</summary>
        public int SpeedLevel => speedLevel.Value;

        /// <summary>Desde 1. Su efecto está en <see cref="VesselSettings.DepthLevels"/>.</summary>
        public int DepthLevel => depthLevel.Value;

        /// <summary>Metros que aguanta el casco con el nivel actual.</summary>
        public float MaxDepth => settings.DepthLevels[depthLevel.Value - 1].MaxDepth;

        /// <summary>Las compradas: un bit por <see cref="Station"/>.</summary>
        public byte Stations => stations.Value;

        /// <summary>m/s, con el nivel y la energía actuales.</summary>
        public float MaxSpeed => CurrentSpeedLevel.MaxSpeed * PowerOf(EnergySystem.Movement);

        /// <summary>Unidades que se pueden repartir ahora. Las averías la bajan.</summary>
        public int EnergyLimit => energyLimit.Value;

        /// <summary>Unidades sin asignar.</summary>
        public int FreeEnergy => energyLimit.Value - energy.Value.Total;

        SpeedLevel CurrentSpeedLevel => settings.SpeedLevels[speedLevel.Value - 1];

        /// <summary>El mapa acaba a 300 m: basta la X para saber quién va a bordo. La altura no, porque una fosa puede llegar a la de la copia.</summary>
        public static bool IsInCabin(Vector3 worldPosition) => worldPosition.x < CabinMaxX;

        /// <summary>De la copia de la cabina al casco, donde se dibuja.</summary>
        public Vector3 ToHull(Vector3 cabinPosition)
        {
            return transform.position + transform.rotation * (cabinPosition - CabinOrigin);
        }

        /// <summary>Del casco a la copia de la cabina.</summary>
        public Vector3 ToCabin(Vector3 hullPosition)
        {
            return CabinOrigin + ToLocal(hullPosition);
        }

        /// <summary>Del mundo al espacio del casco: X a estribor, Y arriba y Z a proa.</summary>
        public Vector3 ToLocal(Vector3 worldPosition)
        {
            return Quaternion.Inverse(transform.rotation) * (worldPosition - transform.position);
        }

        /// <summary>Lo que hay hasta el punto en horizontal, en el espacio del casco: X a estribor e Y a proa.</summary>
        public Vector2 OffsetTo(Vector3 worldPosition)
        {
            var local = ToLocal(worldPosition);
            return new Vector2(local.x, local.z);
        }

        // Empuje. Lo calcula el equipo de cada nadador, con el casco que ve.

        /// <summary>Lo que hay que mover a un nadador para que no toque el casco. Cero si no lo toca.</summary>
        /// <param name="ceiling">Altura del mundo que su centro no puede pasar.</param>
        public Vector3 PushOutOfHull(Vector3 center, Vector3 halfSize, float ceiling)
        {
            var limits = settings.HullSize / 2f + halfSize;
            return transform.rotation * PushOut(ToLocal(center), limits, ceiling - transform.position.y);
        }

        /// <summary>Por el lado de menor penetración, en el espacio del casco. El casco solo gira en Y: basta una caja.</summary>
        /// <param name="limits">Mitad del casco más mitad del nadador.</param>
        /// <param name="ceiling">Altura máxima del centro.</param>
        public static Vector3 PushOut(Vector3 localCenter, Vector3 limits, float ceiling)
        {
            var toSide = limits.x - Mathf.Abs(localCenter.x);
            var toEnd = limits.z - Mathf.Abs(localCenter.z);
            var toTop = limits.y - localCenter.y;
            var toBottom = limits.y + localCenter.y;
            if (toSide <= 0f || toEnd <= 0f || toTop <= 0f || toBottom <= 0f)
            {
                return Vector3.zero;
            }

            var push = new Vector3(localCenter.x < 0f ? -toSide : toSide, 0f, 0f);
            var shortest = toSide;
            if (toEnd < shortest)
            {
                shortest = toEnd;
                push = new Vector3(0f, 0f, localCenter.z < 0f ? -toEnd : toEnd);
            }

            if (toBottom < shortest)
            {
                shortest = toBottom;
                push = Vector3.down * toBottom;
            }

            return toTop < shortest && limits.y <= ceiling ? Vector3.up * toTop : push;
        }

        void Awake()
        {
            position = startPosition = transform.position;
            heading = startHeading = transform.eulerAngles.y;
            CreateCabin();
        }

        // El original solo se ve y la copia solo choca: así hay un único interior que editar.
        // También lo apagado: las estaciones se encienden al comprarlas.
        void CreateCabin()
        {
            cabin = Instantiate(interior.gameObject, CabinOrigin, Quaternion.identity);
            cabin.name = "Cabin";
            foreach (var part in cabin.GetComponentsInChildren<Renderer>(true))
            {
                part.enabled = false;
            }

            foreach (var part in cabin.GetComponentsInChildren<Light>(true))
            {
                part.enabled = false;
            }

            foreach (var part in interior.GetComponentsInChildren<Collider>(true))
            {
                part.enabled = false;
            }

            hullStations = interior.GetComponentsInChildren<StationView>();
            cabinStations = cabin.GetComponentsInChildren<StationView>();
            Array.Sort(cabinStations, (a, b) => a.Station.CompareTo(b.Station));
        }

        // La copia nace en la escena activa, así que no se va al descargar esta.
        public override void OnDestroy()
        {
            Destroy(cabin);
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            stations.OnValueChanged += OnStationsChanged;
            ShowStations();
            if (IsServer)
            {
                energyLimit.Value = settings.MaxEnergy;
                ResetEnergy();
            }
            else
            {
                // Aquí la posición la escribe NetworkTransform, que ya interpola.
                body.interpolation = RigidbodyInterpolation.None;
            }
        }

        public override void OnNetworkDespawn() => stations.OnValueChanged -= OnStationsChanged;

        // Estaciones

        public bool HasStation(Station station) => (stations.Value & BitOf(station)) != 0;

        /// <summary>Solo en el anfitrión.</summary>
        /// <param name="bits">Un bit por <see cref="Station"/>.</param>
        public void SetStations(byte bits) => stations.Value = bits;

        /// <summary>Solo en el anfitrión.</summary>
        public void AddStation(Station station) => stations.Value |= BitOf(station);

        /// <summary>A lo que se apunta para usarla, en la copia de la cabina.</summary>
        public Vector3 PointOf(Station station) => cabinStations[(int)station].AimPosition;

        static byte BitOf(Station station) => (byte)(1 << (int)station);

        void OnStationsChanged(byte previous, byte current) => ShowStations();

        void ShowStations()
        {
            foreach (var view in hullStations)
            {
                view.Show(HasStation(view.Station));
            }

            foreach (var view in cabinStations)
            {
                view.Show(HasStation(view.Station));
            }
        }

        // Asientos

        /// <returns>El que ocupa este jugador, o null.</returns>
        public Seat FindSeat(ulong clientId)
        {
            return pilotSeat.OccupantId == clientId ? pilotSeat
                : radarSeat.OccupantId == clientId ? radarSeat
                : periscopeSeat.OccupantId == clientId ? periscopeSeat
                : null;
        }

        /// <summary>Solo en el anfitrión. Deja libre el que ocupe este jugador.</summary>
        public void ReleaseSeats(ulong clientId)
        {
            pilotSeat.Release(clientId);
            radarSeat.Release(clientId);
            periscopeSeat.Release(clientId);
        }

        /// <summary>Mandos del piloto. Se envían siempre, también a cero, para notar que ha dejado de responder.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone, Delivery = RpcDelivery.Unreliable)]
        public void SendControlsRpc(VesselControls pilotControls, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId == pilotSeat.OccupantId)
            {
                controls = pilotControls;
                controlsSender = pilotSeat.OccupantId;
                controlsTime = Time.fixedTime;
            }
        }

        // Energía

        public int UnitsOf(EnergySystem system) => energy.Value.UnitsOf(system);

        /// <summary>Unidades para el 100 %, que son también su tope.</summary>
        public int DemandOf(EnergySystem system) => settings.DemandOf(system, speedLevel.Value);

        /// <summary>Rendimiento, de 0 a 1.</summary>
        public float PowerOf(EnergySystem system) => Mathf.Clamp01((float)UnitsOf(system) / DemandOf(system));

        /// <summary>Solo en el anfitrión. Pone o quita una unidad.</summary>
        public EnergyResult ChangeEnergy(EnergySystem system, bool isAdding)
        {
            var allocation = energy.Value;
            var result = allocation.Change(system, isAdding, DemandOf(system), EnergyLimit);
            energy.Value = allocation;
            return result;
        }

        /// <summary>Solo en el anfitrión. Si lo asignado no cabe, lo recorta.</summary>
        public void SetEnergyLimit(int limit)
        {
            energyLimit.Value = limit;
            var before = energy.Value;
            var after = before;
            after.Trim(limit);
            if (!after.Equals(before))
            {
                energy.Value = after;
                EnergyTrimmed?.Invoke(before, after);
            }
        }

        /// <summary>Solo en el anfitrión y sin averías. El reparto de una partida nueva.</summary>
        public void ResetEnergy() => energy.Value = settings.CreateStartEnergy();

        /// <summary>
        /// Solo en el anfitrión y sin averías, después de <see cref="SetSpeedLevel"/>: el tope depende del nivel. Si no hay reparto o no vale, el inicial.
        /// </summary>
        public void RestoreEnergy(int[] saved)
        {
            energy.Value = settings.IsEnergyValid(saved, speedLevel.Value)
                ? new EnergyAllocation(saved)
                : settings.CreateStartEnergy();
        }

        public int[] CopyEnergy() => energy.Value.ToArray();

        // Movimiento

        /// <summary>Solo en el anfitrión.</summary>
        public void SetDepthLevel(int level) => depthLevel.Value = level;

        /// <summary>Solo en el anfitrión. Se nota al instante, también en marcha.</summary>
        public void SetSpeedLevel(int level) => speedLevel.Value = level;

        void FixedUpdate()
        {
            if (!IsSpawned || !IsServer)
            {
                return;
            }

            if (isHeld)
            {
                return;
            }

            // El siguiente piloto no hereda las teclas del anterior.
            if (IsCrossing || controlsSender != pilotSeat.OccupantId
                || Time.fixedTime - controlsTime > ControlsTimeout
                || Time.fixedTime < controlsUnlockTime)
            {
                controls = default;
            }

            motion.Step(controls, Time.fixedDeltaTime, settings, CurrentSpeedLevel, PowerOf(EnergySystem.Movement));
            if (IsCrossing)
            {
                motion.Vertical = crossingVertical;
            }

            Turn();
            stepVelocity = Quaternion.Euler(0f, heading, 0f) * Vector3.forward * motion.Forward + Vector3.up * motion.Vertical;
            impactSpeed = 0f;
            MoveForward();
            MoveVertically();
            body.MovePosition(position);
            body.MoveRotation(Quaternion.Euler(0f, heading, 0f));
            ShareState();
            if (impactSpeed > 0f)
            {
                Hit?.Invoke(impactSpeed);
            }
        }

        void Turn()
        {
            if (motion.Turn == 0f)
            {
                return;
            }

            var newHeading = Mathf.Repeat(heading + motion.Turn * Time.fixedDeltaTime, 360f);
            if (TouchesObstacle(position, newHeading))
            {
                motion.Turn = 0f;
            }
            else
            {
                heading = newHeading;
            }
        }

        void MoveForward()
        {
            var forward = Quaternion.Euler(0f, heading, 0f) * Vector3.forward;
            if (!TryMove(forward, motion.Forward * Time.fixedDeltaTime))
            {
                motion.Forward = 0f;
            }
        }

        void MoveVertically()
        {
            var canMove = TryMove(Vector3.up, motion.Vertical * Time.fixedDeltaTime);
            var isAtSurface = position.y >= SeaLevel.Height && motion.Vertical > 0f;
            if (!canMove || isAtSurface)
            {
                motion.Vertical = 0f;
            }

            position.y = Mathf.Min(position.y, SeaLevel.Height);
        }

        /// <returns>Falso si algo lo ha detenido antes.</returns>
        bool TryMove(Vector3 axis, float amount)
        {
            if (amount == 0f)
            {
                return true;
            }

            var direction = axis * Mathf.Sign(amount);
            var distance = Mathf.Abs(amount);
            var isBlocked = Physics.BoxCast(position, settings.HullSize / 2f, direction, out var hit,
                Quaternion.Euler(0f, heading, 0f), distance + ContactMargin, obstacles, QueryTriggerInteraction.Ignore);
            if (isBlocked)
            {
                distance = Mathf.Max(0f, hit.distance - ContactMargin);
                MeasureImpact(hit.normal);
            }

            // BoxCast no ve aquello con lo que el casco ya se solapa: sin esto podría atravesarlo.
            var target = position + direction * distance;
            if (TouchesObstacle(target, heading))
            {
                if (!isBlocked)
                {
                    MeasureOverlap(direction, distance);
                }

                return false;
            }

            position = target;
            return !isBlocked;
        }

        // Encogido, el casco vuelve a ver lo que ya toca por delante. Si no ve nada, es un roce de lado: no golpea.
        void MeasureOverlap(Vector3 direction, float distance)
        {
            if (TryFindOverlap(Physics.defaultPhysicsScene, position, settings.HullSize, heading, direction, distance, obstacles, out var normal))
            {
                MeasureImpact(normal);
            }
        }

        /// <summary>Lo que el casco tocaría al avanzar esa distancia, aunque ya lo solape.</summary>
        /// <param name="normal">Hacia fuera de la superficie.</param>
        public static bool TryFindOverlap(PhysicsScene physics, Vector3 position, Vector3 hullSize, float heading, Vector3 direction,
            float distance, LayerMask obstacles, out Vector3 normal)
        {
            var halfSize = hullSize / 2f - Vector3.one * ContactMargin;

            // Desde donde está y, si no, desde donde iba a quedar: contra una ladera muy empinada, la primera puede no verla.
            var isFound = Find(position, out var hit) || Find(position + direction * distance, out hit);
            normal = hit.normal;
            return isFound;

            bool Find(Vector3 from, out RaycastHit found) => Cast(from, OverlapTurn, out found) || Cast(from, -OverlapTurn, out found);

            bool Cast(Vector3 from, float turn, out RaycastHit found)
            {
                return physics.BoxCast(from, halfSize, Quaternion.Euler(0f, turn, 0f) * direction, out found,
                    Quaternion.Euler(0f, heading + turn, 0f), distance + 2f * ContactMargin, obstacles, QueryTriggerInteraction.Ignore);
            }
        }

        void MeasureImpact(Vector3 normal) => impactSpeed = Mathf.Max(impactSpeed, SpeedAgainst(stepVelocity, normal));

        /// <summary>La parte de la velocidad que va contra la superficie. Cero si se aleja o la roza.</summary>
        /// <param name="normal">Hacia fuera de la superficie.</param>
        public static float SpeedAgainst(Vector3 velocity, Vector3 normal) => Mathf.Max(0f, -Vector3.Dot(velocity, normal));

        bool TouchesObstacle(Vector3 hullPosition, float hullHeading)
        {
            return Physics.CheckBox(hullPosition, settings.HullSize / 2f, Quaternion.Euler(0f, hullHeading, 0f), obstacles,
                QueryTriggerInteraction.Ignore);
        }

        /// <summary>Solo en el anfitrión. Lo detiene en el acto y deja libres los asientos.</summary>
        public void Stop()
        {
            motion = default;
            IsCrossing = isHeld = false;
            pilotSeat.Clear();
            radarSeat.Clear();
            periscopeSeat.Clear();
            WriteState();
        }

        /// <summary>
        /// Solo en el anfitrión. Lo devuelve, parado, a donde estaba al cargar la escena, sin que se vea el trayecto. No levanta a nadie.
        /// </summary>
        /// <param name="controlsLock">Segundos sin responder a los mandos.</param>
        public void ReturnToDock(float controlsLock)
        {
            heading = startHeading;
            crossingVertical = 0f;
            controlsUnlockTime = Time.fixedTime + controlsLock;
            Place(startPosition);
        }

        // Cruce entre fosas, solo en el anfitrión

        /// <summary>Deja de obedecer los mandos y sigue en vertical a la velocidad que llevaba.</summary>
        public void StartCrossing()
        {
            IsCrossing = true;
            crossingVertical = motion.Vertical;
        }

        /// <summary>Lo pone en la otra fosa con el mismo rumbo, y ahí espera quieto hasta <see cref="EndCrossing"/>.</summary>
        public void HoldAt(Vector3 point)
        {
            isHeld = true;
            Place(point);
        }

        /// <summary>Vuelve a obedecer y sigue en vertical como al empezar.</summary>
        public void EndCrossing()
        {
            IsCrossing = isHeld = false;
            motion.Vertical = crossingVertical;
        }

        // Parado y sin que se vea el trayecto.
        void Place(Vector3 point)
        {
            position = point;
            motion = default;
            WriteState();

            var rotation = Quaternion.Euler(0f, heading, 0f);
            body.position = position;
            body.rotation = rotation;
            networkTransform.Teleport(position, rotation, transform.localScale);
        }

        // Atraque con una tecla. Cada equipo conoce el sitio desde Awake.

        /// <summary>Cerca del muelle y casi en superficie, sin estar ya colocado y parado.</summary>
        /// <param name="margin">Metros que se perdonan de distancia.</param>
        public bool CanReturnToDock(float margin = 0f)
        {
            var offset = (IsServer ? position : transform.position) - startPosition;
            var headingOffset = Mathf.DeltaAngle(startHeading, IsServer ? heading : transform.eulerAngles.y);
            return IsNearDock(offset, Depth, margin, settings)
                && !IsDocked(offset, headingOffset, IsServer ? motion : State.Motion);
        }

        /// <summary>Lo pide el piloto.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void DockRpc(RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId == pilotSeat.OccupantId && CanReturnToDock(settings.LatencyMargin))
            {
                ReturnToDock(settings.DockControlsLock);
            }
        }

        /// <param name="offset">Del sitio de atraque al casco. Su altura no cuenta.</param>
        /// <param name="margin">Metros que se perdonan de distancia, no de profundidad.</param>
        public static bool IsNearDock(Vector3 offset, float depth, float margin, VesselSettings settings)
        {
            offset.y = 0f;
            return offset.magnitude <= settings.DockAssistRange + margin && depth <= settings.DockAssistDepth;
        }

        /// <param name="offset">Del sitio de atraque al casco.</param>
        /// <param name="headingOffset">Grados.</param>
        public static bool IsDocked(Vector3 offset, float headingOffset, VesselMotion motion)
        {
            return offset.magnitude <= DockedDistance
                && Mathf.Abs(Mathf.DeltaAngle(0f, headingOffset)) <= DockedAngle
                && motion.Forward == 0f && motion.Turn == 0f && motion.Vertical == 0f;
        }

        void ShareState()
        {
            if (Time.fixedTime >= nextStateTime)
            {
                nextStateTime = Time.fixedTime + StateInterval;
                WriteState();
            }
        }

        void WriteState() => state.Value = new VesselState { Depth = Depth, Motion = motion };
    }
}

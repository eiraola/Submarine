using Submarine.Online;
using Submarine.Piloting;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Submarine.Player
{
    /// <summary>
    /// El propietario anda, nada, mira, pilota y lleva el radar, los demás ven su nombre y el anfitrión corrige saltos y caídas.
    /// A bordo, su posición es la de la copia de la cabina, y se dibuja en el casco.
    /// </summary>
    public sealed class PlayerAvatar : NetworkBehaviour
    {
        const float MaxPitch = 85f;
        const float CheckInterval = 1f;

        // Metros entre comprobaciones. Muy por encima de lo que se anda, para tolerar cortes breves de red.
        const float MaxStep = 12f;

        // En el agua, el casco puede empujar unos 22 m en ese tiempo.
        const float MaxSwimStep = 30f;

        // Metros por debajo del último punto seguro para dar por hecho que ha caído de la cabina.
        const float MaxFall = 5f;
        const float ControlsInterval = 0.05f;

        // Segundos que puede seguir llegando la posición anterior a un traslado.
        const float ArrivalTime = 0.5f;

        // m/s. Más que el casco avanzando y girando a la vez.
        const float MaxHullPush = 25f;

        [SerializeField] CharacterController body;
        [SerializeField] PlayerVitals vitals;
        [SerializeField] PlayerInventory inventory;
        [SerializeField] NetworkTransform networkTransform;
        [SerializeField] GameObject head;
        [SerializeField] GameObject visuals;

        [Tooltip("Donde va la raíz del cuerpo que lleva a la espalda.")]
        [SerializeField] Transform back;

        [Tooltip("Donde los demás ven la herramienta que lleva.")]
        [SerializeField] Transform hand;
        [SerializeField] TextMesh nameText;
        [SerializeField] TextMesh nameShadow;

        [SerializeField] DiverSettings diver;

        [Tooltip("Metros por segundo, a pie.")]
        [SerializeField] float moveSpeed = 4f;

        [Tooltip("Grados por unidad de ratón.")]
        [SerializeField] float lookSensitivity = 0.1f;

        readonly NetworkVariable<FixedString64Bytes> playerName = new NetworkVariable<FixedString64Bytes>();

        InputAction moveAction, lookAction, ascendAction, descendAction, swimUpAction, sweepAction, watchNextAction, watchPreviousAction;
        GameObject menuCamera;
        Vector3 headOffset, swimVelocity;
        float pitch, nextControlsTime;

        // Un portal lo está apartando. Solo en el propietario.
        bool isRepelled;

        // El que ocupa. Solo en el propietario.
        Seat seat;

        // Solo en el anfitrión. La segura es el último punto que ha dado él.
        Vector3 safePosition, lastValidPosition;
        float arrivalEnd;

        /// <summary>Lo fija el anfitrión antes de crear el avatar en la red. Solo lo tiene él.</summary>
        public PlayerIdentity Identity { get; set; }

        /// <summary>Igual que <see cref="Identity"/>. Su posición es donde se crea.</summary>
        public PlayerState InitialState { get; set; }

        public PlayerVitals Vitals => vitals;
        public PlayerInventory Inventory => inventory;
        public bool IsAlive => vitals.IsAlive;
        public Transform Back => back;
        public Transform Hand => hand;

        public string PlayerName => playerName.Value.ToString();

        public Crew Crew { get; private set; }

        /// <summary>En la copia de la cabina si va a bordo.</summary>
        public Vector3 Eyes => transform.position + Vector3.up * Water.EyeHeight;

        /// <summary>Con la inclinación. Solo en el propietario.</summary>
        public Quaternion LookRotation => transform.rotation * Quaternion.Euler(pitch, 0f, 0f);

        /// <summary>
        /// Solo en el anfitrión. Tras un traslado sigue llegando un momento la posición anterior, que no cuenta.
        /// </summary>
        public Vector3 HostPosition => !IsArriving && Vessel.IsInCabin(transform.position) == IsAboard
            ? transform.position
            : lastValidPosition;

        /// <summary>Solo en el anfitrión. Cierto mientras le llega un traslado.</summary>
        public bool IsArriving => Time.time < arrivalEnd;

        /// <summary>Solo en el anfitrión. Cambia al dar la orden, sin esperar a que el jugador se mueva.</summary>
        public bool IsAboard => Vessel.IsInCabin(lastValidPosition);

        public override void OnNetworkSpawn()
        {
            headOffset = head.transform.localPosition;

            // El submarino está en la misma escena, que ya ha cargado.
            Crew = FindAnyObjectByType<Crew>();
            Crew.Register(this);

            if (IsServer)
            {
                // Netcode avisa si se escribe la variable antes de este momento.
                playerName.Value = Identity.Name;
                safePosition = lastValidPosition = transform.position;
                InvokeRepeating(nameof(CheckMovement), CheckInterval, CheckInterval);
            }

            nameText.text = nameShadow.text = playerName.Value.ToString();

            if (IsOwner)
            {
                moveAction = InputSystem.actions.FindAction("Player/Move");
                lookAction = InputSystem.actions.FindAction("Player/Look");
                ascendAction = InputSystem.actions.FindAction("Player/Ascend");
                descendAction = InputSystem.actions.FindAction("Player/Descend");
                swimUpAction = InputSystem.actions.FindAction("Player/SwimUp");
                sweepAction = InputSystem.actions.FindAction("Player/Sweep");
                watchNextAction = InputSystem.actions.FindAction("Player/WatchNext");
                watchPreviousAction = InputSystem.actions.FindAction("Player/WatchPrevious");
                menuCamera = Camera.main.gameObject;
                menuCamera.SetActive(false);
                head.SetActive(true);
            }
        }

        public override void OnNetworkDespawn()
        {
            CancelInvoke();

            // Al cerrar el juego puede haberse destruido antes.
            if (Crew != null)
            {
                if (IsServer)
                {
                    Crew.Match.Remember(this);
                }

                Crew.Unregister(this);
            }

            if (IsOwner)
            {
                head.SetActive(false);

                // Al cerrar el juego puede haberse destruido antes.
                if (menuCamera != null)
                {
                    menuCamera.SetActive(true);
                }
            }
        }

        // Entrada continua del propietario: necesita cada fotograma. En pausa las acciones dan cero.
        void Update()
        {
            if (!IsOwner)
            {
                return;
            }

            if (!IsAlive)
            {
                body.enabled = false;
                if (!vitals.IsDying)
                {
                    ChooseWatched();
                }

                return;
            }

            var currentSeat = Crew.Vessel.FindSeat(OwnerClientId);
            if (currentSeat != seat)
            {
                SetSeat(currentSeat);
            }

            // Único sitio que lo enciende: cada traslado lo apaga.
            body.enabled = seat == null;

            Look();
            if (seat == Crew.Vessel.PilotSeat)
            {
                SendControls();
            }
            else if (seat == Crew.Vessel.RadarSeat)
            {
                OperateRadar();
            }
            else if (Water.IsInWater(transform.position))
            {
                Swim();
            }
            else
            {
                Walk();
            }
        }

        void ChooseWatched()
        {
            if (watchNextAction.WasPressedThisFrame())
            {
                Crew.Watch(1);
            }
            else if (watchPreviousAction.WasPressedThisFrame())
            {
                Crew.Watch(-1);
            }
        }

        void Look()
        {
            // Sin deltaTime: el ratón ya da el desplazamiento del fotograma.
            var look = lookAction.ReadValue<Vector2>() * lookSensitivity;
            pitch = Mathf.Clamp(pitch - look.y, -MaxPitch, MaxPitch);
            transform.Rotate(0f, look.x, 0f);
        }

        void Walk()
        {
            var move = Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f) * moveSpeed;
            body.SimpleMove(transform.right * move.x + transform.forward * move.y);
        }

        void Swim()
        {
            var move = moveAction.ReadValue<Vector2>();
            var vertical = swimUpAction.ReadValue<float>() - descendAction.ReadValue<float>();
            var direction = Vector3.ClampMagnitude(LookRotation * new Vector3(move.x, 0f, move.y) + Vector3.up * vertical, 1f);
            swimVelocity = Vector3.MoveTowards(swimVelocity, direction * diver.SwimSpeed, diver.SwimAcceleration * Time.deltaTime);

            // Se suma al nado en vez de sustituirlo, para poder salir de entre el casco y el portal.
            isRepelled = Crew.Portals.TryRepel(transform.position + body.center, isRepelled, out var portalPush);

            // Techo: solo asoma la cabeza. Quien viene de una caída baja hasta ahí.
            var step = (swimVelocity + portalPush) * Time.deltaTime;
            var toSurface = Water.FloatingFeet - transform.position.y;
            if (step.y > toSurface)
            {
                step.y = Mathf.Max(toSurface, -diver.SwimSpeed * Time.deltaTime);
                swimVelocity.y = 0f;
            }

            step += FindHullPush(step);

            // Quieto no se llama: así la posición no cambia nada y no tiembla.
            if (step != Vector3.zero)
            {
                body.Move(step);
            }
        }

        /// <param name="step">Se mide donde acabaría, para que nadar contra el casco no meta y saque.</param>
        Vector3 FindHullPush(Vector3 step)
        {
            var center = transform.position + body.center + step;
            var halfSize = new Vector3(body.radius, body.height / 2f, body.radius);
            var push = Crew.Vessel.PushOutOfHull(center, halfSize, Water.FloatingFeet + body.center.y);
            return Vector3.ClampMagnitude(push, MaxHullPush * Time.deltaTime);
        }

        // Asientos

        /// <param name="newSeat">Null al levantarse.</param>
        void SetSeat(Seat newSeat)
        {
            var previousSeat = seat;
            seat = newSeat;
            if (newSeat == null)
            {
                Teleport(previousSeat.ExitPosition, transform.rotation);
                return;
            }

            // Mirando al frente de la cabina.
            pitch = 0f;
            Teleport(newSeat.Position, Quaternion.identity);
            if (newSeat == Crew.Vessel.RadarSeat)
            {
                Crew.Radar.TakeControls();
            }
        }

        void OperateRadar()
        {
            Crew.Radar.Turn(moveAction.ReadValue<Vector2>().x);
            if (sweepAction.WasPressedThisFrame())
            {
                Crew.Radar.RequestSweep();
            }
        }

        void SendControls()
        {
            if (Time.unscaledTime < nextControlsTime)
            {
                return;
            }

            nextControlsTime = Time.unscaledTime + ControlsInterval;
            var move = moveAction.ReadValue<Vector2>();
            Crew.Vessel.SendControlsRpc(new VesselControls
            {
                Forward = move.y,
                Turn = move.x,
                Vertical = ascendAction.ReadValue<float>() - descendAction.ReadValue<float>()
            });
        }

        // Dibujo, desde Crew

        /// <summary>Coloca la cabeza y el cuerpo donde se ven: a bordo, dentro del casco.</summary>
        public void PlaceBody(Vessel vessel, bool isVisible)
        {
            visuals.SetActive(isVisible);

            // La cámara de quien no está vivo no sigue a su avatar.
            if (!IsAlive)
            {
                return;
            }

            var position = transform.position;
            var rotation = transform.rotation;
            if (Vessel.IsInCabin(position))
            {
                position = vessel.ToHull(position);
                rotation = vessel.transform.rotation * rotation;
            }

            visuals.transform.SetPositionAndRotation(position, rotation);
            head.transform.SetPositionAndRotation(position + rotation * headOffset,
                rotation * Quaternion.Euler(pitch, 0f, 0f));
        }

        /// <summary>Lleva la cámara a los ojos de otro, en horizontal aunque mire arriba o abajo.</summary>
        public void WatchThrough(PlayerAvatar other)
        {
            head.transform.SetPositionAndRotation(other.head.transform.position, other.visuals.transform.rotation);
        }

        /// <summary>El nombre mira a la cámara. No lleva niebla: donde no se vería a su dueño, se oculta.</summary>
        public void ShowName(Transform viewer, float visibility)
        {
            var label = nameText.transform;
            label.rotation = viewer.rotation;
            nameText.gameObject.SetActive(Vector3.Distance(label.position, viewer.position) <= visibility);
        }

        // Correcciones y traslados, en el anfitrión

        /// <summary>Lleva al jugador a este punto, del muelle, del agua o de la copia de la cabina.</summary>
        public void MoveTo(Vector3 position)
        {
            safePosition = lastValidPosition = position;
            arrivalEnd = Time.time + ArrivalTime;
            ReturnToRpc(position);
        }

        /// <summary>En el anfitrión cuenta también el punto al que se le acaba de enviar.</summary>
        public bool IsNear(Vector3 point, float distance)
        {
            return Vector3.Distance(transform.position, point) < distance
                || (IsServer && Vector3.Distance(lastValidPosition, point) < distance);
        }

        void CheckMovement()
        {
            // Quien ya no está a bordo no puede seguir sentado, tampoco mientras llega.
            if (!IsAboard)
            {
                Crew.Vessel.ReleaseSeats(OwnerClientId);
            }

            if (IsArriving)
            {
                return;
            }

            var position = transform.position;

            // Se ha colado, o aún llega su posición anterior al traslado. Al que se cuela no se le deja sentado.
            if (Vessel.IsInCabin(position) != IsAboard)
            {
                Crew.Vessel.ReleaseSeats(OwnerClientId);
                MoveTo(safePosition);
                return;
            }

            // La última posición válida puede estar en el aire: volver a ella repetiría la caída.
            // En el agua no hay caída: se baja nadando.
            if (IsAboard && position.y < safePosition.y - MaxFall)
            {
                MoveTo(safePosition);
                return;
            }

            var moved = position - lastValidPosition;
            var isInWater = Water.IsInWater(position);
            if (!isInWater)
            {
                moved.y = 0f;
            }

            if (moved.magnitude > (isInWater ? MaxSwimStep : MaxStep))
            {
                ReturnToRpc(lastValidPosition);
            }
            else
            {
                lastValidPosition = position;
            }
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        void ReturnToRpc(Vector3 position)
        {
            if (seat != null)
            {
                Teleport(seat.Position, transform.rotation);
                return;
            }

            Teleport(position, transform.rotation);
        }

        void Teleport(Vector3 position, Quaternion rotation)
        {
            // Encendido, el CharacterController impediría el cambio de posición.
            body.enabled = false;
            swimVelocity = Vector3.zero;
            isRepelled = false;
            networkTransform.Teleport(position, rotation, transform.localScale);
        }
    }
}

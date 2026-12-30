using Submarine.Online;
using Submarine.Piloting;
using Submarine.World;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Submarine.Player
{
    /// <summary>
    /// El propietario anda, nada, mira, pilota, lleva el radar y usa el periscopio, los demás ven su nombre y el anfitrión corrige saltos y caídas.
    /// Su sitio en el Foso, que es lo que viaja por la red, está en un hijo vacío; él mismo está en coordenadas de Unity y no cuelga del mar.
    /// A bordo, los dos son el de la copia de la cabina, y se dibuja en el casco.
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

        // Parte de cada paso del empujón que tiene que avanzar. Con menos, algo lo ha parado.
        const float MinKnockAdvance = 0.1f;

        [SerializeField] CharacterController body;
        [SerializeField] PlayerVitals vitals;
        [SerializeField] PlayerInventory inventory;
        [SerializeField] PlayerSuit suit;
        [SerializeField] PlayerEffects effects;

        [Tooltip("En un hijo vacío: su posición local es la de los pies en el Foso, no un sitio de la escena.")]
        [SerializeField] NetworkTransform networkTransform;
        [SerializeField] GameObject head;
        [SerializeField] GameObject visuals;

        [Tooltip("Luz tenue alrededor de quien nada. No ilumina a los jugadores ni la cabina: van en otra capa de luz.")]
        [SerializeField] Light glow;

        [Tooltip("Luz tenue de largo alcance. Solo la de quien mira este equipo: las de varios juntos se sumarían.")]
        [SerializeField] Light farGlow;

        [Tooltip("En el pecho del modelo. Donde va la raíz del cuerpo que lleva a la espalda.")]
        [SerializeField] Transform back;

        [Tooltip("En la mano derecha del modelo. Donde los demás ven la herramienta que lleva.")]
        [SerializeField] Transform hand;

        [Tooltip("El arpón que se le ve en el agua: el de la mano, para los demás, y el de delante de la cámara, para él.")]
        [SerializeField] GameObject handHarpoon, viewHarpoon;
        [SerializeField] DiverAnimation diverAnimation;
        [SerializeField] TextMesh nameText;
        [SerializeField] TextMesh nameShadow;

        [SerializeField] DiverSettings diver;

        [Tooltip("Metros por segundo, a pie.")]
        [SerializeField] float moveSpeed = 4f;

        [Tooltip("Grados por unidad de ratón.")]
        [SerializeField] float lookSensitivity = 0.1f;

        readonly NetworkVariable<FixedString64Bytes> playerName = new NetworkVariable<FixedString64Bytes>();

        InputAction moveAction, lookAction, ascendAction, descendAction, swimUpAction, sweepAction, dockAction, watchNextAction, watchPreviousAction,
            periscopeSideAction;
        GameObject menuCamera;
        Vector3 headOffset, swimVelocity;
        float pitch, nextControlsTime;

        // Un pez lo empuja: m/s, y metros que le faltan. Solo en el propietario.
        Vector3 knockVelocity;
        float knockLeft;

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
        public PlayerSuit Suit => suit;
        public PlayerEffects Effects => effects;
        public bool IsAlive => vitals.IsAlive;

        /// <summary>Solo en el propietario: en los demás equipos se le ve de pie en la cabina.</summary>
        public bool IsAtPeriscope => seat != null && seat == Crew.Vessel.PeriscopeSeat;

        /// <summary>Mira por el lado inferior del casco. Solo vale si <see cref="IsAtPeriscope"/>.</summary>
        public bool IsPeriscopeBelow { get; private set; }
        public Transform Back => back;
        public Transform Hand => hand;

        public string PlayerName => playerName.Value.ToString();

        public Crew Crew { get; private set; }

        /// <summary>Los pies, en el Foso. En la copia de la cabina si va a bordo.</summary>
        public Vector3 Position => networkTransform.transform.localPosition;

        /// <summary>En Unity. En la copia de la cabina si va a bordo.</summary>
        public Vector3 Eyes => transform.position + Vector3.up * Water.EyeHeight;

        /// <summary>Con la inclinación. Solo en el propietario.</summary>
        public Quaternion LookRotation => transform.rotation * Quaternion.Euler(pitch, 0f, 0f);

        /// <summary>El arpón que se le ve en este equipo.</summary>
        public Vector3 HarpoonPosition => (IsOwner ? viewHarpoon : handHarpoon).transform.position;

        /// <summary>
        /// Solo en el anfitrión, y en el Foso. Tras un traslado sigue llegando un momento la posición anterior, que no cuenta.
        /// </summary>
        public Vector3 HostPosition => IsStale(Position, lastValidPosition, IsArriving)
            ? lastValidPosition
            : Position;

        /// <summary>Solo en el anfitrión. Cierto mientras le llega un traslado.</summary>
        public bool IsArriving => Time.time < arrivalEnd;

        /// <summary>Solo en el anfitrión. Cambia al dar la orden, sin esperar a que el jugador se mueva.</summary>
        public bool IsAboard => Vessel.IsInCabin(lastValidPosition);

        /// <summary>Solo en el anfitrión. Dentro de una base, igual que <see cref="IsAboard"/>.</summary>
        public bool IsInBase => WorldInteriors.IsInside(lastValidPosition);

        public override void OnNetworkSpawn()
        {
            // El anfitrión lo crea en el Foso, y así llega. Al propietario Netcode no le da el del hijo, y publicaría un cero.
            // El anfitrión no convierte el de otro: el mensaje sale después y llevaría su altura del mar.
            networkTransform.transform.SetLocalPositionAndRotation(transform.position, transform.rotation);
            if (IsOwner)
            {
                transform.position = WorldOrigin.ToUnity(Position);
            }

            WorldOrigin.Moved += OnSeaMoved;

            headOffset = head.transform.localPosition;

            // Colgada de la copia de la cabina, a 1000 m, perdería precisión al dibujarla en un casco lejos de ella.
            head.transform.SetParent(null);

            // El submarino está en la misma escena, que ya ha cargado.
            Crew = FindAnyObjectByType<Crew>();
            Crew.Register(this);

            if (IsServer)
            {
                // Netcode avisa si se escribe la variable antes de este momento.
                playerName.Value = Identity.Name;
                safePosition = lastValidPosition = Position;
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
                dockAction = InputSystem.actions.FindAction("Player/Dock");
                watchNextAction = InputSystem.actions.FindAction("Player/WatchNext");
                watchPreviousAction = InputSystem.actions.FindAction("Player/WatchPrevious");
                periscopeSideAction = InputSystem.actions.FindAction("Player/PeriscopeSide");
                menuCamera = Camera.main.gameObject;
                menuCamera.SetActive(false);
                head.SetActive(true);
            }
        }

        public override void OnNetworkDespawn()
        {
            WorldOrigin.Moved -= OnSeaMoved;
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

        // La cabeza no cuelga de él: se va aparte.
        public override void OnDestroy()
        {
            Destroy(head);
            base.OnDestroy();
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

                // El anfitrión ya lo ha dejado libre: al volver no se levanta de él.
                seat = null;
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

            // Antes de mirar: cada lado tiene sus límites.
            if (IsAtPeriscope && periscopeSideAction.WasPressedThisFrame())
            {
                IsPeriscopeBelow = !IsPeriscopeBelow;
            }

            Look();
            if (seat == Crew.Vessel.PilotSeat)
            {
                // Aparte de los mandos, que no se leen en cada fotograma y perderían pulsaciones.
                if (dockAction.WasPressedThisFrame() && Crew.Vessel.CanReturnToDock())
                {
                    Crew.Vessel.DockRpc();
                }

                SendControls();
            }
            else if (seat == Crew.Vessel.RadarSeat)
            {
                OperateRadar();
            }
            else if (IsAtPeriscope)
            {
                // De pie y quieto.
            }
            else if (Water.IsInWater(Position))
            {
                Swim();
            }
            else
            {
                Walk();
            }

            // Lo que viaja por la red. Se decide con el dato: con el mar subido, un nadador puede estar en Unity a la altura de la cabina.
            var position = Vessel.IsInCabin(Position) ? transform.position : WorldOrigin.ToFoso(transform.position);
            networkTransform.transform.SetLocalPositionAndRotation(position, transform.rotation);
        }

        // También el de un muerto. La cabina no se mueve con el mar.
        void OnSeaMoved(float rise)
        {
            if (!Vessel.IsInCabin(Position))
            {
                transform.position += Vector3.up * rise;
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
            var limits = IsAtPeriscope ? Crew.Vessel.Settings.PeriscopePitch(IsPeriscopeBelow) : new Vector2(-MaxPitch, MaxPitch);
            pitch = Mathf.Clamp(pitch - look.y, limits.x, limits.y);
            transform.Rotate(0f, look.x, 0f);
        }

        void Walk()
        {
            var move = Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f) * moveSpeed;
            body.SimpleMove(transform.right * move.x + transform.forward * move.y);
        }

        // m/s, con lo que ha comido.
        float SwimSpeed => suit.SwimSpeed * effects.SwimFactor;

        void Swim()
        {
            var isKnocked = knockLeft > 0f;
            var knockStep = Vector3.zero;
            if (isKnocked)
            {
                knockStep = TakeKnockStep(knockVelocity, Time.deltaTime, ref knockLeft);
            }
            else
            {
                Stroke();
            }

            // Se suma al nado en vez de sustituirlo, para poder salir de entre el casco y el portal.
            isRepelled = Crew.Portals.TryRepel(Position + body.center, isRepelled, out var portalPush);

            // Techo: solo asoma la cabeza. Quien viene de una caída baja hasta ahí.
            var step = knockStep + (swimVelocity + portalPush) * Time.deltaTime;
            var toSurface = Water.FloatingFeet - Position.y;
            if (step.y > toSurface)
            {
                step.y = Mathf.Max(toSurface, -SwimSpeed * Time.deltaTime);
                swimVelocity.y = 0f;
            }

            var hullPush = FindHullPush(step);
            step += hullPush;

            // Quieto no se llama: así la posición no cambia nada y no tiembla.
            if (step == Vector3.zero)
            {
                return;
            }

            if (MoveAndCheckKnock(body, step, knockStep, hullPush) && isKnocked)
            {
                knockLeft = 0f;
            }
        }

        /// <summary>Lo que avanza el empujón en este fotograma, sin pasarse de lo que le queda.</summary>
        /// <param name="left">Metros que quedan. Se descuenta el paso.</param>
        public static Vector3 TakeKnockStep(Vector3 velocity, float deltaTime, ref float left)
        {
            var step = Vector3.ClampMagnitude(velocity * deltaTime, left);
            left -= step.magnitude;
            return step;
        }

        /// <summary>Mueve el cuerpo y dice si el empujón se corta aquí.</summary>
        /// <param name="step">Todo lo que se mueve: empujón, nado y repulsiones.</param>
        public static bool MoveAndCheckKnock(CharacterController body, Vector3 step, Vector3 knockStep, Vector3 hullPush)
        {
            var from = body.transform.position;
            var contact = body.Move(step);
            return hullPush != Vector3.zero || IsKnockStopped(knockStep, body.transform.position - from, contact);
        }

        /// <summary>Si algo ha parado un paso del empujón. El suelo no: quien recoge en el fondo ya lo toca, y resbala por él.</summary>
        /// <param name="moved">Metros que ha avanzado de verdad.</param>
        public static bool IsKnockStopped(Vector3 step, Vector3 moved, CollisionFlags contact)
        {
            if ((contact & CollisionFlags.Sides) != 0)
            {
                return true;
            }

            // El suelo se come la bajada, y en el primer paso además levanta a quien estaba hundido en él: solo cuenta el avance horizontal.
            if ((contact & CollisionFlags.Below) != 0 && step.y < 0f)
            {
                step.y = 0f;
            }

            return Vector3.Dot(moved, step) <= MinKnockAdvance * step.sqrMagnitude;
        }

        void Stroke()
        {
            var move = moveAction.ReadValue<Vector2>();
            var vertical = swimUpAction.ReadValue<float>() - descendAction.ReadValue<float>();
            var direction = Vector3.ClampMagnitude(LookRotation * new Vector3(move.x, 0f, move.y) + Vector3.up * vertical, 1f);
            swimVelocity = Vector3.MoveTowards(swimVelocity, direction * SwimSpeed, diver.SwimAcceleration * Time.deltaTime);
        }

        /// <summary>Lo empuja sin control del nado hasta recorrer esos metros o chocar. Solo en el propietario.</summary>
        /// <param name="direction">De longitud 1.</param>
        public void Knock(Vector3 direction, float distance, float time)
        {
            swimVelocity = Vector3.zero;
            knockVelocity = direction * (distance / time);
            knockLeft = distance;
        }

        /// <param name="step">Se mide donde acabaría, para que nadar contra el casco no meta y saque.</param>
        Vector3 FindHullPush(Vector3 step)
        {
            var center = transform.position + body.center + step;
            var halfSize = new Vector3(body.radius, body.height / 2f, body.radius);
            var ceiling = WorldOrigin.ToUnity(Vector3.up * (Water.FloatingFeet + body.center.y)).y;
            var push = Crew.Vessel.PushOutOfHull(center, halfSize, ceiling);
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

            pitch = 0f;
            IsPeriscopeBelow = false;
            Teleport(newSeat.Position, newSeat.Rotation);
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

        /// <summary>
        /// La posición que llega es la de antes de un traslado. Con mala red puede durar más que él:
        /// a la cabina y a las bases solo se entra trasladado, así que en otro lado que la última válida tampoco cuenta.
        /// </summary>
        public static bool IsStale(Vector3 position, Vector3 lastValid, bool isArriving)
        {
            return isArriving || Vessel.IsInCabin(position) != Vessel.IsInCabin(lastValid)
                || WorldInteriors.IsInside(position) != WorldInteriors.IsInside(lastValid);
        }

        // Dibujo, desde Crew

        /// <summary>Lleva a los de otros equipos a donde dice la red. El propietario ya está: se mueve él.</summary>
        public void Place()
        {
            if (!IsOwner)
            {
                transform.SetPositionAndRotation(WorldOrigin.ToUnity(Position), networkTransform.transform.localRotation);
            }
        }

        /// <summary>Coloca la cabeza y el cuerpo donde se ven: a bordo, dentro del casco. Los ojos de quien usa el periscopio, en él.</summary>
        /// <param name="isViewer">Por sus ojos se mira en este equipo.</param>
        public void PlaceBody(Vessel vessel, bool isViewer, bool isVisible)
        {
            visuals.SetActive(isVisible);

            var hasHarpoon = IsAlive && Water.IsInOpenWater(Position);
            handHarpoon.SetActive(hasHarpoon);
            viewHarpoon.SetActive(hasHarpoon);

            // La copia de la cabina está fuera del agua: a bordo también se apaga.
            glow.enabled = IsAlive && Water.IsInWater(Position);

            // Solo la de quien mira. En una base quemaría las paredes.
            farGlow.enabled = glow.enabled && isViewer && !WorldInteriors.IsInside(Position);

            if (isVisible)
            {
                var isSeated = Vessel.IsInCabin(Position)
                    && vessel.FindSeat(OwnerClientId) is Seat place && place != vessel.PeriscopeSeat;
                diverAnimation.Show(Position, transform.forward, isSeated);
            }
            else
            {
                diverAnimation.Stop();
            }

            // La cámara de quien no está vivo no sigue a su avatar.
            if (!IsAlive)
            {
                return;
            }

            var position = transform.position;
            var rotation = transform.rotation;
            if (Vessel.IsInCabin(Position))
            {
                position = vessel.ToHull(position);
                rotation = vessel.transform.rotation * rotation;
            }

            visuals.transform.SetPositionAndRotation(position, rotation);

            // En la mano, pero hacia delante: la muñeca se mueve con la animación.
            handHarpoon.transform.rotation = rotation;
            var eyes = IsAtPeriscope
                ? vessel.transform.TransformPoint(vessel.Settings.PeriscopeEye(IsPeriscopeBelow))
                : position + rotation * headOffset;
            head.transform.SetPositionAndRotation(eyes,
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

        /// <summary>Lleva al jugador a este punto del Foso: del muelle, del agua o de la copia de la cabina.</summary>
        public void MoveTo(Vector3 position)
        {
            safePosition = lastValidPosition = position;
            arrivalEnd = Time.time + ArrivalTime;
            ReturnToRpc(position);
        }

        /// <summary>Con un punto del Foso. En el anfitrión cuenta también el punto al que se le acaba de enviar.</summary>
        public bool IsNear(Vector3 point, float distance)
        {
            return Vector3.Distance(Position, point) < distance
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

            var position = Position;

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

        /// <param name="position">En el Foso, o en la copia de la cabina.</param>
        void Teleport(Vector3 position, Quaternion rotation)
        {
            // Encendido, el CharacterController impediría el cambio de posición.
            body.enabled = false;
            swimVelocity = Vector3.zero;
            knockLeft = 0f;
            isRepelled = false;
            networkTransform.Teleport(position, rotation, networkTransform.transform.localScale);
            transform.SetPositionAndRotation(WorldOrigin.ToUnity(position), rotation);
        }
    }
}

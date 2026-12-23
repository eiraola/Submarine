using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Submarine.Player
{
    /// <summary>
    /// El propietario se mueve y mira, los demás ven su nombre y el anfitrión corrige saltos y caídas.
    /// </summary>
    public sealed class PlayerAvatar : NetworkBehaviour
    {
        const float MaxPitch = 85f;
        const float CheckInterval = 1f;

        // Metros entre comprobaciones. Muy por encima de lo que se anda, para tolerar cortes breves de red.
        const float MaxStep = 12f;
        const float MinHeight = -5f;

        [SerializeField] CharacterController body;
        [SerializeField] NetworkTransform networkTransform;
        [SerializeField] GameObject head;
        [SerializeField] GameObject visuals;
        [SerializeField] TextMesh nameText;
        [SerializeField] TextMesh nameShadow;

        [Tooltip("Metros por segundo.")]
        [SerializeField] float moveSpeed = 4f;

        [Tooltip("Grados por unidad de ratón.")]
        [SerializeField] float lookSensitivity = 0.1f;

        readonly NetworkVariable<FixedString64Bytes> playerName = new NetworkVariable<FixedString64Bytes>();

        InputAction moveAction, lookAction;
        GameObject menuCamera;
        float pitch;
        Vector3 spawnPosition, lastValidPosition;

        /// <summary>Lo fija el anfitrión antes de crear el avatar en la red.</summary>
        public string InitialName { get; set; }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                // Netcode avisa si se escribe la variable antes de este momento.
                playerName.Value = InitialName;
                spawnPosition = lastValidPosition = transform.position;
                InvokeRepeating(nameof(CheckMovement), CheckInterval, CheckInterval);
            }

            nameText.text = nameShadow.text = playerName.Value.ToString();

            if (IsOwner)
            {
                moveAction = InputSystem.actions.FindAction("Player/Move");
                lookAction = InputSystem.actions.FindAction("Player/Look");
                menuCamera = Camera.main.gameObject;
                menuCamera.SetActive(false);
                head.SetActive(true);
                visuals.SetActive(false);
                body.enabled = true;
            }
        }

        public override void OnNetworkDespawn()
        {
            CancelInvoke();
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
            if (!IsOwner || !body.enabled)
            {
                return;
            }

            // Sin deltaTime: el ratón ya da el desplazamiento del fotograma.
            var look = lookAction.ReadValue<Vector2>() * lookSensitivity;
            pitch = Mathf.Clamp(pitch - look.y, -MaxPitch, MaxPitch);
            transform.Rotate(0f, look.x, 0f);
            head.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);

            var move = Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f) * moveSpeed;
            body.SimpleMove(transform.right * move.x + transform.forward * move.y);
        }

        // El nombre sigue a la cámara cuando esta ya se ha movido.
        void LateUpdate()
        {
            var viewer = Camera.main;
            if (!IsOwner && viewer != null)
            {
                nameText.transform.rotation = viewer.transform.rotation;
            }
        }

        void CheckMovement()
        {
            var position = transform.position;

            // La última posición válida puede estar en el aire: volver a ella repetiría la caída.
            if (position.y < MinHeight)
            {
                lastValidPosition = spawnPosition;
                ReturnToRpc(spawnPosition);
                return;
            }

            var moved = position - lastValidPosition;
            moved.y = 0f;
            if (moved.magnitude > MaxStep)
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
            // El CharacterController impediría el cambio de posición.
            body.enabled = false;
            networkTransform.Teleport(position, transform.rotation, transform.localScale);
            body.enabled = true;
        }
    }
}

using System;
using Submarine.Piloting;
using Unity.Netcode;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>
    /// Las herramientas de la cabina y su uso. Hay una de cada: el anfitrión decide quién la lleva, cuándo vuelve a su hueco y
    /// cuánto avanza la reparación. Las averías están en <see cref="Hull"/>.
    /// </summary>
    public sealed class Repairs : NetworkBehaviour
    {
        /// <summary>Ninguna avería.</summary>
        public const int NoSite = -1;

        // Segundos. Un martillazo puede llegar así de pronto por el retardo de la red; la media no cambia.
        const float BlowTolerance = 0.15f;

        [SerializeField] Vessel vessel;
        [SerializeField] Crew crew;

        [Tooltip("El hueco de cada herramienta, en el orden de Tool. Se apunta a su centro.")]
        [SerializeField] Transform[] slots;

        [Tooltip("El centro de cada sitio de avería, en el orden de Hull. La cara visible mira hacia su -Z.")]
        [SerializeField] Transform[] sites;

        [Tooltip("Metros. Ancho y alto de la zona de cada avería.")]
        [SerializeField] Vector2 siteSize = new Vector2(0.7f, 0.7f);

        // Siempre tres, una por herramienta.
        NetworkList<ToolState> tools;

        // En la copia de la cabina.
        Vector3[] slotPoints;

        // Solo en el anfitrión, en tiempo de física. Cuándo se cogió o se usó cada una por última vez.
        float[] lastUses;

        // Solo en el anfitrión. La avería sobre la que mantiene el clic quien lleva cada una.
        int[] wantedSites;

        // Solo en el anfitrión, en Time.time. Desde cuándo vale otro martillazo.
        float nextBlow;

        // La zona de una avería, como única fila.
        Rect[] siteRows;

        // Lo último que este jugador ha dicho al anfitrión.
        int sharedSite = NoSite;

        /// <summary>Ha vuelto sola a su hueco por no usarla. Solo para quien la llevaba.</summary>
        public event Action<Tool> TimedOut;

        /// <summary>En todos los equipos. Un martillazo válido en esa avería.</summary>
        public event Action<int> Hammered;

        /// <summary>En todos los equipos. Esa avería ha quedado reparada.</summary>
        public event Action<int> Closed;

        /// <summary>Solo para quien hace clic en esa avería con otra herramienta.</summary>
        public event Action<int> WrongToolUsed;

        /// <summary>La avería que mira este jugador, o <see cref="NoSite"/>, también si no puede repararla.</summary>
        public int Aimed { get; private set; } = NoSite;

        public int ToolCount => slots.Length;

        /// <summary>Metros. Distancia máxima de los ojos al hueco mirado.</summary>
        public float Range => crew.Hull.Settings.Range;

        void Awake()
        {
            tools = new NetworkList<ToolState>();
            lastUses = new float[slots.Length];
            wantedSites = new int[slots.Length];
            Array.Fill(wantedSites, NoSite);
            siteRows = new[] { new Rect(-siteSize / 2f, siteSize) };
            slotPoints = new Vector3[slots.Length];
            for (var i = 0; i < slots.Length; i++)
            {
                slotPoints[i] = vessel.ToCabin(slots[i].position);
            }
        }

        public override void OnNetworkSpawn()
        {
            if (!IsServer)
            {
                return;
            }

            for (var i = 0; i < slots.Length; i++)
            {
                tools.Add(ToolState.Free);
            }
        }

        /// <summary>En el casco, donde se dibuja.</summary>
        public Transform SlotOf(Tool tool) => slots[(int)tool];

        /// <summary>El hueco, en la copia de la cabina.</summary>
        public Vector3 PointOf(Tool tool) => slotPoints[(int)tool];

        /// <summary><see cref="Seat.Nobody"/> si está en su hueco, y también hasta que llegan los datos.</summary>
        public ulong HolderOf(Tool tool) => tools.Count == 0 ? Seat.Nobody : tools[(int)tool].HolderId;

        /// <summary>Una reparación avanza ahora mismo con ella. El martillo no: va por golpes.</summary>
        public bool IsUsing(Tool tool) => tools.Count > 0 && tools[(int)tool].IsUsing;

        public static Tool ToolFor(FaultStep step) => (Tool)step;

        /// <summary>La que lleva este jugador.</summary>
        public bool TryFindHeld(ulong clientId, out Tool tool)
        {
            for (var i = 0; i < tools.Count; i++)
            {
                if (tools[i].HolderId == clientId)
                {
                    tool = (Tool)i;
                    return true;
                }
            }

            tool = default;
            return false;
        }

        // Mirar y usar

        /// <param name="eyes">En la copia de la cabina, igual que la mirada.</param>
        public void Aim(Vector3 eyes, Quaternion look)
        {
            Aimed = NoSite;
            var direction = vessel.transform.rotation * look * Vector3.forward;
            for (var i = 0; i < crew.Hull.FaultCount; i++)
            {
                if (crew.Hull.FaultAt(i).IsOpen
                    && WallAim.RowAt(ToSite(i, eyes), sites[i].InverseTransformDirection(direction), Range, siteRows) >= 0)
                {
                    Aimed = i;
                    return;
                }
            }
        }

        public void ClearAim() => Aimed = NoSite;

        Vector3 ToSite(int site, Vector3 cabinPosition) => sites[site].InverseTransformPoint(vessel.ToHull(cabinPosition));

        /// <summary>Un clic de este jugador en la avería que mira. Mantenerlo va aparte, en <see cref="ShareUse"/>.</summary>
        public void Press(Tool held)
        {
            if (held != ToolFor(crew.Hull.FaultAt(Aimed).Step))
            {
                WrongToolUsed?.Invoke(Aimed);
            }
            else if (held == Tool.Hammer)
            {
                HammerRpc((sbyte)Aimed);
            }
        }

        /// <summary>Cada fotograma: sobre qué avería mantiene el clic este jugador. Solo se envía si cambia.</summary>
        /// <param name="site"><see cref="NoSite"/> si sobre ninguna.</param>
        public void ShareUse(int site)
        {
            if (site != sharedSite)
            {
                sharedSite = site;
                UseRpc((sbyte)site);
            }
        }

        // Órdenes al anfitrión

        /// <summary>Si ya llevaba otra, la cambia. No hace nada si esta la tiene alguien.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void TakeRpc(Tool tool, RpcParams rpcParams = default)
        {
            var clientId = rpcParams.Receive.SenderClientId;
            if ((int)tool >= tools.Count || HolderOf(tool) != Seat.Nobody || !CanTake(clientId, tool))
            {
                return;
            }

            Return(clientId);
            tools[(int)tool] = new ToolState { HolderId = clientId };
            lastUses[(int)tool] = Time.fixedTime;
        }

        /// <summary>Deja la que lleve.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void ReturnRpc(RpcParams rpcParams = default) => Return(rpcParams.Receive.SenderClientId);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void UseRpc(sbyte site, RpcParams rpcParams = default)
        {
            if (TryFindHeld(rpcParams.Receive.SenderClientId, out var tool))
            {
                wantedSites[(int)tool] = site;
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void HammerRpc(sbyte site, RpcParams rpcParams = default)
        {
            var clientId = rpcParams.Receive.SenderClientId;
            if (HolderOf(Tool.Hammer) != clientId
                || !CanHold(clientId)
                || !CanReach(clientId, site)
                || crew.Hull.FaultAt(site).Step != FaultStep.Dent
                || Time.time < nextBlow - BlowTolerance)
            {
                return;
            }

            nextBlow = Mathf.Max(Time.time, nextBlow) + crew.Hull.Settings.BlowInterval;
            lastUses[(int)Tool.Hammer] = Time.fixedTime;
            HammeredRpc((byte)site);
            Advance(site, 1f / crew.Hull.Settings.HammerBlows);
        }

        // Reglas, en el anfitrión

        // Ve al jugador con retraso: de ahí el margen.
        bool CanTake(ulong clientId, Tool tool)
        {
            if (!CanHold(clientId))
            {
                return false;
            }

            var eyes = crew.FindAvatar(clientId).HostPosition + Vector3.up * Water.EyeHeight;
            return Vector3.Distance(eyes, PointOf(tool)) <= Range + vessel.Settings.LatencyMargin;
        }

        bool CanHold(ulong clientId)
        {
            var holder = crew.FindAvatar(clientId);
            return holder != null && holder.IsAlive && holder.IsAboard && vessel.FindSeat(clientId) == null
                && !crew.Bodies.IsCarrying(clientId);
        }

        // Una avería abierta y a mano. Hacia dónde mira no se sabe aquí.
        bool CanReach(ulong clientId, int site)
        {
            if (site < 0 || site >= crew.Hull.FaultCount || !crew.Hull.FaultAt(site).IsOpen)
            {
                return false;
            }

            var eyes = crew.FindAvatar(clientId).HostPosition + Vector3.up * Water.EyeHeight;
            return WallAim.Distance(ToSite(site, eyes), siteSize) <= Range + vessel.Settings.LatencyMargin;
        }

        void Return(ulong clientId)
        {
            if (TryFindHeld(clientId, out var tool))
            {
                PutBack((int)tool);
            }
        }

        void PutBack(int tool)
        {
            SetUsing(tool, false);
            wantedSites[tool] = NoSite;
            tools[tool] = ToolState.Free;
        }

        void SetUsing(int tool, bool isUsing)
        {
            var state = tools[tool];
            if (state.IsUsing == isUsing)
            {
                return;
            }

            state.IsUsing = isUsing;
            tools[tool] = state;
            if (!isUsing)
            {
                crew.Hull.ShareProgress();
            }
        }

        /// <summary>Solo en el anfitrión. Todas a su hueco.</summary>
        public void Clear()
        {
            for (var i = 0; i < tools.Count; i++)
            {
                PutBack(i);
            }
        }

        // En cada paso: así sentarse, salir, coger un cuerpo, morir o desconectarse la devuelven sin avisar aquí.
        void FixedUpdate()
        {
            if (!IsSpawned || !IsServer)
            {
                return;
            }

            for (var i = 0; i < tools.Count; i++)
            {
                var holderId = tools[i].HolderId;
                if (holderId == Seat.Nobody)
                {
                    continue;
                }

                if (!CanHold(holderId))
                {
                    PutBack(i);
                    continue;
                }

                // Mantener el clic cuenta como uso aunque espere el turno de su herramienta.
                var isReaching = CanReach(holderId, wantedSites[i]);
                if (isReaching)
                {
                    lastUses[i] = Time.fixedTime;
                }

                SetUsing(i, isReaching && TryRepair((Tool)i, wantedSites[i]));
                if (Time.fixedTime - lastUses[i] >= crew.Hull.Settings.ToolTimeout)
                {
                    PutBack(i);
                    TimedOutRpc((Tool)i, RpcTarget.Single(holderId, RpcTargetUse.Temp));
                }
            }
        }

        // Un paso de física. El martillo va por golpes.
        /// <returns>Falso si no es la herramienta del paso pendiente.</returns>
        bool TryRepair(Tool tool, int site)
        {
            if (tool == Tool.Hammer || tool != ToolFor(crew.Hull.FaultAt(site).Step))
            {
                return false;
            }

            Advance(site, Time.fixedDeltaTime / crew.Hull.Settings.StepTime);
            return true;
        }

        void Advance(int site, float share)
        {
            if (!crew.Hull.Advance(site, share) || crew.Hull.FaultAt(site).IsOpen)
            {
                return;
            }

            ClosedRpc((byte)site);
        }

        // Solo sonido y gesto: el progreso está en las averías.
        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        void HammeredRpc(byte site) => Hammered?.Invoke(site);

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        void ClosedRpc(byte site) => Closed?.Invoke(site);

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        void TimedOutRpc(Tool tool, RpcParams rpcParams) => TimedOut?.Invoke(tool);
    }
}

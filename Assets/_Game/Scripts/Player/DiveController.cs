using System;
using Submarine.Piloting;
using Unity.Netcode;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>
    /// Cuándo empieza y termina la inmersión, y a quién lleva a bordo. Decide el anfitrión, con <see cref="DiveRules"/>.
    /// Cada jugador recibe sus avisos.
    /// </summary>
    public sealed class DiveController : NetworkBehaviour
    {
        [SerializeField] Vessel vessel;
        [SerializeField] Passages passages;
        [SerializeField] Crew crew;

        readonly NetworkVariable<bool> diveActive = new NetworkVariable<bool>();

        bool canWarnSurfacedAway;

        public bool IsDiveActive => diveActive.Value;

        // Solo en el anfitrión.
        public event Action DiveStarted, DiveEnded, CrewGathered, PortalCrossed;

        /// <summary>Aviso para este jugador.</summary>
        public event Action<DiveNotice> NoticeReceived;

        // Reglas, solo en el anfitrión

        void FixedUpdate()
        {
            if (!IsSpawned || !IsServer)
            {
                return;
            }

            // Antes de mirar el atraque: el fin normal de la inmersión llega en este mismo paso.
            if (diveActive.Value && crew.Portals.IsInside(vessel.HostPosition))
            {
                CrossPortal();
            }

            var canDock = passages.CanDock();
            if (DiveRules.ShouldStart(diveActive.Value, vessel.Depth, vessel.Settings))
            {
                StartDive();
            }
            else if (DiveRules.ShouldEnd(diveActive.Value, canDock))
            {
                diveActive.Value = false;
                DiveEnded?.Invoke();
                NotifyAll(DiveNotice.Ended);
            }

            WarnSurfacedAway(canDock);

            if (DiveRules.ShouldGatherCrew(crew.CountAboardOrInWater(), canDock))
            {
                GatherCrew();
            }
        }

        void StartDive()
        {
            diveActive.Value = true;
            DiveStarted?.Invoke();
            foreach (var avatar in crew.Avatars)
            {
                if (!avatar.IsAlive)
                {
                    continue;
                }

                var playerDepth = -avatar.HostPosition.y;
                if (DiveRules.ShouldBringAboard(avatar.IsAboard, playerDepth, vessel.Settings))
                {
                    avatar.MoveTo(passages.FindCabinPoint(avatar.OwnerClientId));
                    Notify(avatar, DiveNotice.StartedMovedAboard);
                }
                else
                {
                    Notify(avatar, DiveNotice.Started);
                }
            }
        }

        // Una vez por subida: se rearma al volver a la profundidad de inicio.
        void WarnSurfacedAway(bool canDock)
        {
            if (vessel.Depth >= vessel.Settings.DiveStartDepth)
            {
                canWarnSurfacedAway = true;
            }
            else if (canWarnSurfacedAway && vessel.Depth <= 0f)
            {
                canWarnSurfacedAway = false;
                if (!canDock)
                {
                    NotifyAll(DiveNotice.SurfacedAway);
                }
            }
        }

        void GatherCrew()
        {
            CrewGathered?.Invoke();
            foreach (var avatar in crew.Avatars)
            {
                if (!avatar.IsAlive)
                {
                    continue;
                }

                avatar.MoveTo(passages.FindCabinPoint(avatar.OwnerClientId));
                Notify(avatar, DiveNotice.GatheredEmpty);
            }
        }

        // Lleva a bordo a los vivos y devuelve el submarino al muelle. A quien ya va a bordo no se le mueve.
        void CrossPortal()
        {
            PortalCrossed?.Invoke();
            vessel.PeriscopeSeat.Clear();
            foreach (var avatar in crew.Avatars)
            {
                if (avatar.IsAlive && !avatar.IsAboard)
                {
                    avatar.MoveTo(passages.FindCabinPoint(avatar.OwnerClientId));
                }
            }

            vessel.ReturnToDock(crew.Portals.CrossTime);
            NotifyAll(DiveNotice.PortalCrossed);
        }

        /// <summary>Solo en el anfitrión. Sin inmersión y con las reglas en marcha, que se apagan al terminar la partida.</summary>
        public void Restart()
        {
            diveActive.Value = false;
            canWarnSurfacedAway = false;
            enabled = true;
        }

        // Avisos

        void NotifyAll(DiveNotice notice)
        {
            foreach (var avatar in crew.Avatars)
            {
                Notify(avatar, notice);
            }
        }

        void Notify(PlayerAvatar avatar, DiveNotice notice)
        {
            NoticeRpc(notice, RpcTarget.Single(avatar.OwnerClientId, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        void NoticeRpc(DiveNotice notice, RpcParams rpcParams) => NoticeReceived?.Invoke(notice);
    }
}

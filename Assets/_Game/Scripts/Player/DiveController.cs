using System;
using System.Collections.Generic;
using Submarine.Piloting;
using Submarine.World;
using Unity.Netcode;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>
    /// Cuándo empieza y termina la inmersión, a quién lleva a bordo y el cruce de una fosa a otra. Decide el anfitrión, con <see cref="DiveRules"/>.
    /// Cada jugador recibe sus avisos.
    /// </summary>
    public sealed class DiveController : NetworkBehaviour
    {
        [SerializeField] Vessel vessel;
        [SerializeField] Passages passages;
        [SerializeField] Crew crew;

        [Header("Cruce entre fosas, en segundos")]
        [Tooltip("Lo que tarda la imagen en taparse, y luego en volver.")]
        [SerializeField, Min(0.1f)] float fadeTime = 0.6f;

        [Tooltip("De más antes de cambiar de fosa, para que también esté tapada en el equipo que recibe los avisos con retraso.")]
        [SerializeField, Min(0f)] float fadeMargin = 0.2f;

        [Tooltip("Lo mínimo que se espera ya en la otra fosa.")]
        [SerializeField, Min(0f)] float minLoadTime = 0.5f;

        [Tooltip("Lo máximo que se espera a quien tarda en cargarla.")]
        [SerializeField, Min(0f)] float maxLoadTime = 10f;

        [Tooltip("Lo máximo que se espera a la señal de que empieza a cargarla. A quien no la da no se le espera más: se ha caído.")]
        [SerializeField, Min(0f)] float maxSignTime = 1.5f;

        readonly NetworkVariable<bool> diveActive = new NetworkVariable<bool>();
        readonly NetworkVariable<Crossing> crossing = new NetworkVariable<Crossing>();

        bool canWarnSurfacedAway;

        // Solo en el anfitrión, del cruce en curso: a dónde va, desde cuándo está en esta parte, a quién le falta cargar y quién no ha dado señal.
        int crossingLayer;
        Vector3 crossingExit;
        float phaseTime;
        readonly HashSet<ulong> loading = new HashSet<ulong>();
        readonly HashSet<ulong> silent = new HashSet<ulong>();

        public bool IsDiveActive => diveActive.Value;

        public Crossing Crossing => crossing.Value;

        /// <summary>Se está pasando de una fosa a otra: sin mandos, puertas, golpes ni gasto de oxígeno.</summary>
        public bool IsCrossing => crossing.Value.Phase != CrossingPhase.None;

        /// <summary>Segundos que tarda la imagen en taparse, y luego en volver.</summary>
        public float FadeTime => fadeTime;

        // Solo en el anfitrión.
        public event Action DiveStarted, DiveEnded, CrewGathered;

        /// <summary>Solo en el anfitrión. El submarino pasa a esta fosa, que por un portal puede ser la misma. Los vivos ya están a bordo.</summary>
        public event Action<int> Crossed;

        /// <summary>Aviso para este jugador.</summary>
        public event Action<DiveNotice> NoticeReceived;

        WorldMap Map => crew.Match.Map;

        public override void OnNetworkSpawn()
        {
            if (!IsServer)
            {
                Map.Changed += OnMapChanged;
                crossing.OnValueChanged += OnCrossingChanged;
            }
        }

        public override void OnNetworkDespawn()
        {
            Map.Changed -= OnMapChanged;
            crossing.OnValueChanged -= OnCrossingChanged;
        }

        // Reglas, solo en el anfitrión

        void FixedUpdate()
        {
            if (!IsSpawned || !IsServer)
            {
                return;
            }

            // Antes de mirar el atraque: tras un portal, el fin normal de la inmersión llega en este mismo paso.
            if (IsCrossing)
            {
                UpdateCrossing();
            }
            else if (diveActive.Value)
            {
                TryCross();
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

                var playerDepth = SeaLevel.DepthOf(avatar.HostPosition);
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

        // Cruces

        void TryCross()
        {
            var position = vessel.HostPosition;
            if (crew.Portals.IsInside(position))
            {
                // El muelle está en la primera fosa: desde ella no hay nada que cargar.
                if (Map.Layer == 0)
                {
                    CrossPortal();
                }
                else
                {
                    StartCrossing(0, default, isPortal: true);
                }
            }
            else if (Map.TryFindCrossing(position, out var layer, out var exit))
            {
                StartCrossing(layer, exit, isPortal: false);
            }
        }

        void CrossPortal()
        {
            BringAboard();
            Crossed?.Invoke(0);
            vessel.ReturnToDock(crew.Portals.CrossTime);
            NotifyAll(DiveNotice.PortalCrossed);
        }

        void StartCrossing(int layer, Vector3 exit, bool isPortal)
        {
            crossingLayer = layer;
            crossingExit = exit;
            phaseTime = Time.fixedTime;
            vessel.StartCrossing();
            crossing.Value = new Crossing
            {
                Number = (byte)(crossing.Value.Number + 1),
                Phase = CrossingPhase.Leaving,
                IsPortal = isPortal
            };
        }

        void UpdateCrossing()
        {
            var elapsed = Time.fixedTime - phaseTime;
            if (crossing.Value.Phase == CrossingPhase.Leaving)
            {
                if (elapsed >= fadeTime + fadeMargin)
                {
                    Arrive();
                }

                return;
            }

            // A quien se va no se le espera.
            loading.RemoveWhere(id => crew.FindAvatar(id) == null);
            if (elapsed >= maxSignTime)
            {
                loading.ExceptWith(silent);
            }

            if (DiveRules.ShouldEndCrossing(elapsed, loading.Count, minLoadTime, maxLoadTime))
            {
                vessel.EndCrossing();
                SetPhase(CrossingPhase.None);
            }
        }

        // Todo en el mismo paso: la baliza y los demás equipos ven a la vez la fosa nueva y al submarino en ella.
        void Arrive()
        {
            phaseTime = Time.fixedTime;
            loading.Clear();
            silent.Clear();
            foreach (var avatar in crew.Avatars)
            {
                if (!avatar.IsOwner)
                {
                    loading.Add(avatar.OwnerClientId);
                    silent.Add(avatar.OwnerClientId);
                }
            }

            BringAboard();
            SetPhase(CrossingPhase.Arriving);
            if (crossing.Value.IsPortal)
            {
                Crossed?.Invoke(crossingLayer);
                vessel.ReturnToDock(0f);
                return;
            }

            crew.Bodies.LoseOutside();
            Crossed?.Invoke(crossingLayer);
            vessel.HoldAt(crossingExit);
        }

        void SetPhase(CrossingPhase phase)
        {
            var current = crossing.Value;
            current.Phase = phase;
            crossing.Value = current;
        }

        // En los clientes. Sale antes de cargar, que deja el equipo parado: WorldMap espera un fotograma.
        void OnCrossingChanged(Crossing previous, Crossing current)
        {
            if (current.Phase == CrossingPhase.Arriving)
            {
                LoadingRpc(current.Number);
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void LoadingRpc(byte number, RpcParams rpcParams = default)
        {
            if (number == crossing.Value.Number)
            {
                silent.Remove(rpcParams.Receive.SenderClientId);
            }
        }

        // En los clientes, con la fosa ya cargada.
        void OnMapChanged()
        {
            if (IsCrossing)
            {
                LoadedRpc(crossing.Value.Number);
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void LoadedRpc(byte number, RpcParams rpcParams = default)
        {
            if (number == crossing.Value.Number)
            {
                loading.Remove(rpcParams.Receive.SenderClientId);
            }
        }

        // A los vivos. A quien ya va a bordo no se le mueve.
        void BringAboard()
        {
            vessel.PeriscopeSeat.Clear();
            foreach (var avatar in crew.Avatars)
            {
                if (avatar.IsAlive && !avatar.IsAboard)
                {
                    avatar.MoveTo(passages.FindCabinPoint(avatar.OwnerClientId));
                }
            }
        }

        /// <summary>Solo en el anfitrión, al terminar la partida. Las reglas se paran hasta <see cref="Restart"/>, y con ellas un cruce a medias.</summary>
        public void Stop()
        {
            enabled = false;
            SetPhase(CrossingPhase.None);
        }

        /// <summary>Solo en el anfitrión. Sin inmersión y con las reglas en marcha otra vez.</summary>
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

using System;
using System.Collections.Generic;
using Submarine.Loot;
using Submarine.Piloting;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>
    /// Muertes, vuelta a la vida, jugadores ausentes, guardado, fin y partida nueva. Todo lo decide el anfitrión, con <see cref="MatchRules"/>.
    /// </summary>
    public sealed class MatchController : NetworkBehaviour
    {
        // Segundos sin más ruedas para dar por terminado un depósito. Llegan cada LootSettings.DepositInterval.
        const float DepositSaveDelay = 0.5f;
        const float Never = float.PositiveInfinity;

        // Metros por encima del cuerpo que llevaba el muerto: en el mismo punto no se distinguirían.
        const float BodySpacing = 0.6f;

        [SerializeField] Vessel vessel;
        [SerializeField] Passages passages;
        [SerializeField] Crew crew;
        [SerializeField] DiveController dive;
        [SerializeField] ReturnBeacon beacon;
        [SerializeField] LootField loot;
        [SerializeField] Trunk trunk;
        [SerializeField] DiverSettings settings;

        readonly NetworkVariable<MatchInfo> info = new NetworkVariable<MatchInfo>();

        // Solo en el anfitrión. Los ausentes, por identificador de jugador.
        readonly Dictionary<string, PlayerState> absent = new Dictionary<string, PlayerState>();
        readonly List<string> awaitedNames = new List<string>();
        string lastDeathName = string.Empty;
        float lastDeathDepth;

        // Solo en el anfitrión. Los datos cargados, hasta que el submarino y el botín están en la red.
        SaveFile saveFile;
        SaveData loaded;
        float saveTime = Never;

        // En este equipo, en tiempo real. Quien entra después no ve la destrucción.
        float destructionStart = float.NegativeInfinity;

        public MatchInfo Info => info.Value;

        /// <summary>Lo que falta para dejar de esperar.</summary>
        public float SecondsLeft => Mathf.Max(0f, (float)(info.Value.Deadline - NetworkManager.ServerTime.Time));

        /// <summary>El submarino acaba de destruirse: la partida ya ha terminado, pero aún no se enseña su pantalla.</summary>
        public bool IsDestructing => info.Value.IsDestroyed && DestructionProgress < 1f;

        /// <summary>De 0 a 1, desde que se destruyó.</summary>
        public float DestructionProgress => Mathf.Clamp01((Time.unscaledTime - destructionStart) / settings.DestructionTime);

        public override void OnNetworkSpawn()
        {
            info.OnValueChanged += OnInfoChanged;
            if (IsServer)
            {
                dive.DiveStarted += OnDiveStarted;
                dive.DiveEnded += OnDiveEnded;
                dive.CrewGathered += OnCrewGathered;
                dive.PortalCrossed += OnPortalCrossed;
                crew.Store.Traded += Save;
                trunk.CogAdded += OnCogAdded;
                crew.Hull.FaultOpened += OnFaultOpened;
                crew.Hull.Destroyed += OnHullDestroyed;
            }
        }

        // Ya están en la red el submarino, la tienda y el botín, y la sesión aún no está abierta: nadie ve el cambio.
        protected override void OnInSceneObjectsSpawned()
        {
            if (!IsServer)
            {
                return;
            }

            if (loaded != null)
            {
                RestoreWorld();
            }

            crew.Portals.Distribute();
        }

        void RestoreWorld()
        {
            crew.Store.SetMoney(loaded.Money);
            vessel.SetSpeedLevel(loaded.SpeedLevel);
            vessel.RestoreEnergy(loaded.Energy);
            trunk.SetCogs(loaded.Cogs);
            loot.Restore(loaded.Loot);
            if (!loaded.HasScrap)
            {
                loot.AddScrap();
            }

            loaded = null;
        }

        public override void OnNetworkDespawn()
        {
            info.OnValueChanged -= OnInfoChanged;
            if (IsServer)
            {
                dive.DiveStarted -= OnDiveStarted;
                dive.DiveEnded -= OnDiveEnded;
                dive.CrewGathered -= OnCrewGathered;
                dive.PortalCrossed -= OnPortalCrossed;
                crew.Store.Traded -= Save;
                trunk.CogAdded -= OnCogAdded;
                crew.Hull.FaultOpened -= OnFaultOpened;
                crew.Hull.Destroyed -= OnHullDestroyed;
            }
        }

        void OnInfoChanged(MatchInfo previous, MatchInfo current)
        {
            if (current.IsDestroyed && !previous.IsDestroyed)
            {
                destructionStart = Time.unscaledTime;
            }
        }

        // Reglas, solo en el anfitrión

        void FixedUpdate()
        {
            // Sin nadie registrado, el anfitrión aún está entrando.
            if (!IsSpawned || !IsServer || info.Value.Phase == MatchPhase.Ended || crew.Avatars.Count == 0)
            {
                return;
            }

            if (dive.IsDiveActive)
            {
                crew.Bodies.UpdateRescue();
            }

            UpdatePhase();
            if (info.Value.Phase == MatchPhase.Playing && !dive.IsDiveActive)
            {
                ReviveDue();
            }

            if (Time.fixedTime >= saveTime)
            {
                Save();
            }
        }

        void UpdatePhase()
        {
            var current = info.Value;
            var next = MatchRules.Evaluate(crew.CountAlive(), CountAbsentAlive());
            if (next == MatchPhase.Waiting && current.Phase == MatchPhase.Waiting && SecondsLeft == 0f)
            {
                next = MatchPhase.Ended;
            }

            if (next == current.Phase)
            {
                return;
            }

            switch (next)
            {
                case MatchPhase.Playing:
                    info.Value = default;
                    break;
                case MatchPhase.Waiting:
                    StartWaiting();
                    break;
                case MatchPhase.Ended:
                    EndMatch();
                    break;
            }
        }

        void StartWaiting()
        {
            awaitedNames.Clear();
            foreach (var player in absent.Values)
            {
                if (IsAwaited(player))
                {
                    awaitedNames.Add(player.Name);
                }
            }

            var waiting = new MatchInfo
            {
                Phase = MatchPhase.Waiting,
                Deadline = NetworkManager.ServerTime.Time + settings.AbsenceTime
            };

            // Con tres nombres largos puede no caber.
            waiting.Names.CopyFromTruncated(MatchRules.JoinNames(awaitedNames));
            info.Value = waiting;
        }

        void OnHullDestroyed()
        {
            if (info.Value.Phase != MatchPhase.Ended)
            {
                EndMatch(isDestroyed: true);
            }
        }

        void EndMatch(bool isDestroyed = false)
        {
            // Antes de detener el submarino, que deja libres los asientos.
            info.Value = new MatchInfo
            {
                Phase = MatchPhase.Ended,
                Names = isDestroyed ? crew.NameOf(vessel.PilotSeat) : lastDeathName,
                DeathDepth = isDestroyed ? vessel.Depth : lastDeathDepth,
                Cogs = trunk.Cogs,
                IsDestroyed = isDestroyed
            };
            vessel.Stop();
            dive.enabled = false;

            // Lo último: si el disco falla, la partida ya ha terminado bien.
            saveTime = Never;
            saveFile.Delete();
        }

        int CountAbsentAlive()
        {
            var count = 0;
            foreach (var player in absent.Values)
            {
                if (IsAwaited(player))
                {
                    count++;
                }
            }

            return count;
        }

        static bool IsAwaited(PlayerState player) => player.IsAlive && !player.IsFromDisk;

        /// <summary>No hace nada fuera del anfitrión ni con la partida en curso.</summary>
        public void StartNewGame()
        {
            if (!IsServer || info.Value.Phase != MatchPhase.Ended)
            {
                return;
            }

            absent.Clear();
            crew.Bodies.Clear();
            lastDeathName = string.Empty;
            lastDeathDepth = 0f;
            vessel.Stop();
            vessel.ReturnToDock(0f);
            crew.Hull.Restore();
            crew.Repairs.Clear();
            crew.Radar.ResetRadar();
            dive.Restart();
            beacon.Clear();
            crew.Store.SetMoney(0);
            vessel.SetSpeedLevel(1);
            vessel.ResetEnergy();
            trunk.SetCogs(0);
            loot.ResetLoot();
            crew.Portals.Distribute();

            // Tras una destrucción hay vivos, en cualquier sitio y con su carga: empiezan todos igual.
            foreach (var avatar in crew.Avatars)
            {
                avatar.Inventory.TakeAll();
                ReviveAtDock(avatar);
            }

            info.Value = default;
        }

        // Muerte y vuelta a la vida, en el anfitrión

        /// <summary>
        /// Suelta lo que lleva, también un cuerpo, y deja el suyo donde está. No hace nada con la partida terminada: tras una destrucción quedan vivos.
        /// </summary>
        public void Kill(PlayerAvatar avatar)
        {
            if (info.Value.Phase == MatchPhase.Ended)
            {
                return;
            }

            var feet = avatar.HostPosition;
            var wasCarrying = crew.Bodies.PutDown(avatar);
            avatar.Vitals.Die();
            DropItems(feet, avatar.Inventory.TakeAll());
            crew.Bodies.Add(avatar, wasCarrying ? feet + Vector3.up * BodySpacing : feet);
            lastDeathName = avatar.PlayerName;
            lastDeathDepth = Water.Height - feet.y - Water.EyeHeight;
            crew.Notices.Announce(new CrewNotice
            {
                Kind = CrewNoticeKind.Died,
                PlayerName = lastDeathName,
                Depth = lastDeathDepth
            });
        }

        void OnFaultOpened(int level)
        {
            crew.Notices.Announce(new CrewNotice
            {
                Kind = CrewNoticeKind.Fault,
                Amount = crew.Hull.Settings.FaultEnergy[level - 1],
                FaultLevel = level
            });
        }

        // A media altura.
        void DropItems(Vector3 feet, Inventory items) => loot.Drop(feet + Vector3.up * (Water.EyeHeight / 2f), items);

        // Sin inmersión. Quien estaba esperando para entrar no ha muerto: pasa enseguida.
        void ReviveDue()
        {
            for (var i = 0; i < crew.Avatars.Count; i++)
            {
                var avatar = crew.Avatars[i];
                var isDue = avatar.Vitals.Life == LifeState.Waiting
                    || Time.fixedTime - avatar.Vitals.DeathTime >= settings.RespawnDelay;
                if (!avatar.IsAlive && isDue)
                {
                    crew.Bodies.Remove(avatar.Identity.Id);
                    ReviveAtDock(avatar);
                }
            }
        }

        void ReviveAll()
        {
            foreach (var avatar in crew.Avatars)
            {
                if (!avatar.IsAlive)
                {
                    ReviveAtDock(avatar);
                }
            }
        }

        void ReviveAtDock(PlayerAvatar avatar)
        {
            avatar.MoveTo(passages.FindDockPoint(avatar.OwnerClientId).position);
            avatar.Vitals.Revive();
        }

        /// <summary>Con el desfibrilador.</summary>
        /// <param name="feet">En la copia de la cabina.</param>
        public void ReviveAboard(PlayerAvatar avatar, Vector3 feet)
        {
            avatar.MoveTo(feet);
            avatar.Vitals.Revive();
        }

        // Ausentes, en el anfitrión

        /// <summary>
        /// Deja el cuerpo que lleve quien se desconecta y lo guarda. A quien esperaba para entrar no, ni con la partida terminada.
        /// </summary>
        public void Remember(PlayerAvatar avatar)
        {
            crew.Bodies.PutDown(avatar);
            if (info.Value.Phase == MatchPhase.Ended || avatar.Vitals.Life == LifeState.Waiting)
            {
                return;
            }

            absent[avatar.Identity.Id] = Capture(avatar);
            crew.Bodies.SetOwner(avatar.Identity.Id, Seat.Nobody);
        }

        static PlayerState Capture(PlayerAvatar avatar)
        {
            return new PlayerState
            {
                Name = avatar.PlayerName,
                Life = avatar.Vitals.Life,
                Position = avatar.HostPosition,
                Rotation = avatar.transform.rotation,
                Oxygen = avatar.Vitals.Oxygen,
                Items = avatar.Inventory.Items
            };
        }

        /// <summary>Con qué aparece quien entra. Si se había ido, deja de estar guardado.</summary>
        public PlayerState TakeStart(ulong clientId, string playerId)
        {
            if (info.Value.Phase == MatchPhase.Ended)
            {
                return CreateNew(clientId, LifeState.Waiting);
            }

            if (!absent.Remove(playerId, out var saved))
            {
                return CreateNew(clientId, dive.IsDiveActive ? LifeState.Waiting : LifeState.Alive);
            }

            if (!saved.IsAlive)
            {
                if (dive.IsDiveActive)
                {
                    crew.Bodies.SetOwner(playerId, clientId);
                    return saved;
                }

                crew.Bodies.Remove(playerId);
                return CreateNew(clientId, LifeState.Alive);
            }

            if (saved.IsAboard)
            {
                saved.Position = passages.FindCabinPoint(clientId);
            }
            else if (!Water.IsInWater(saved.Position) && crew.IsTaken(saved.Position, Passages.PlayerClearance))
            {
                saved.Position = passages.FindDockPoint(clientId).position;
            }

            return saved;
        }

        PlayerState CreateNew(ulong clientId, LifeState life)
        {
            var point = passages.FindDockPoint(clientId);
            return new PlayerState
            {
                Life = life,
                Position = point.position,
                Rotation = point.rotation,
                Oxygen = settings.OxygenTime
            };
        }

        // Lo que les pasa a los ausentes con la inmersión. Cada uno elige sitio libre al volver.

        void OnDiveStarted()
        {
            // Antes de mover a nadie: lo guardado es siempre de fuera de la inmersión.
            if (saveTime != Never)
            {
                Save();
            }

            // Quien ha muerto en el muelle hace un momento no se queda sin la inmersión.
            ReviveAll();
            crew.Bodies.Clear();
            foreach (var player in absent.Values)
            {
                ReviveAbsent(player);
                if (DiveRules.ShouldBringAboard(player.IsAboard, -player.Position.y, vessel.Settings))
                {
                    player.Position = passages.FindCabinPoint(0);
                }
            }
        }

        void OnCrewGathered() => BringAbsentAboard(includeSwimmers: false);

        void OnPortalCrossed() => BringAbsentAboard(includeSwimmers: true);

        void BringAbsentAboard(bool includeSwimmers)
        {
            foreach (var player in absent.Values)
            {
                if (player.IsAlive && !player.IsAboard && (includeSwimmers || !Water.IsInWater(player.Position)))
                {
                    player.Position = passages.FindCabinPoint(0);
                }
            }
        }

        void OnDiveEnded()
        {
            // Lo primero: se guarda sin averías.
            crew.Hull.Restore();
            ReviveAll();
            crew.Bodies.Clear();
            foreach (var player in absent.Values)
            {
                ReviveAbsent(player);
                ReturnCogs(player);
            }

            // Con las ruedas ya en el agua.
            crew.Portals.Distribute();
            Save();
        }

        void ReviveAbsent(PlayerState player)
        {
            if (!player.IsAlive)
            {
                player.Life = LifeState.Alive;
                player.Position = passages.FindDockPoint(0).position;
                player.Oxygen = settings.OxygenTime;
            }
        }

        // Las ruedas de quien no está vuelven a la tripulación. Las bombonas se quedan con él.
        void ReturnCogs(PlayerState player)
        {
            var before = player.Items.CountOf(LootSettings.Cog);
            if (before == 0)
            {
                return;
            }

            var isInWater = Water.IsInWater(player.Position);
            if (isInWater)
            {
                DropItems(player.Position, player.Items.RemoveAll(LootSettings.Cog));
            }
            else
            {
                // Las que no quepan siguen siendo suyas.
                while (trunk.HasRoom && player.Items.TryRemoveOne(LootSettings.Cog))
                {
                    trunk.AddCog();
                }
            }

            var returned = before - player.Items.CountOf(LootSettings.Cog);
            if (returned > 0)
            {
                crew.Notices.Announce(new CrewNotice
                {
                    Kind = isInWater ? CrewNoticeKind.CogsInWater : CrewNoticeKind.CogsInTrunk,
                    PlayerName = player.Name,
                    Cogs = returned
                });
            }
        }

        // Guardado y carga, en el anfitrión. Siempre sin inmersión en curso.

        /// <summary>Antes de crear ningún avatar. Lo que va en la red espera a <see cref="OnInSceneObjectsSpawned"/>.</summary>
        /// <param name="data">Null si la partida es nueva. No se modifica: puede hacer falta para reintentar.</param>
        public void Load(SaveFile file, SaveData data)
        {
            saveFile = file;
            loaded = data;
            if (data == null)
            {
                return;
            }

            foreach (var saved in data.Players)
            {
                var player = saved.ToState();
                ReviveAbsent(player);
                absent.Add(saved.Id, player);
            }
        }

        // No se sabe cuándo se suelta la tecla: se guarda cuando dejan de llegar ruedas.
        void OnCogAdded()
        {
            if (!dive.IsDiveActive)
            {
                saveTime = Time.fixedTime + DepositSaveDelay;
            }
        }

        void Save()
        {
            saveTime = Never;
            if (info.Value.Phase != MatchPhase.Ended && !saveFile.TryWrite(CreateSaveData()))
            {
                crew.Notices.ShowHere(new CrewNotice { Kind = CrewNoticeKind.SaveFailed });
            }
        }

        SaveData CreateSaveData()
        {
            var data = new SaveData
            {
                Version = SaveData.CurrentVersion,
                SavedAtUtc = DateTime.UtcNow.Ticks,
                Money = crew.Store.Money,
                SpeedLevel = vessel.SpeedLevel,
                Cogs = trunk.Cogs,
                Loot = new List<LootEntry>(loot.Count),
                HasScrap = true,
                Energy = vessel.CopyEnergy(),
                Players = new List<SavedPlayer>(crew.Avatars.Count + absent.Count)
            };

            for (var i = 0; i < loot.Count; i++)
            {
                data.Loot.Add(loot[i]);
            }

            foreach (var avatar in crew.Avatars)
            {
                if (avatar.Vitals.Life != LifeState.Waiting)
                {
                    data.Players.Add(SavedPlayer.From(avatar.Identity.Id, Capture(avatar)));
                }
            }

            foreach (var player in absent)
            {
                data.Players.Add(SavedPlayer.From(player.Key, player.Value));
            }

            return data;
        }
    }
}

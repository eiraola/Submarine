using System;
using System.Collections.Generic;
using Submarine.Loot;
using Submarine.Piloting;
using Submarine.World;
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
        // Segundos sin guardar nada más para dar por terminado un depósito. Llegan cada LootSettings.DepositInterval.
        const float DepositSaveDelay = 0.5f;
        const float Never = float.PositiveInfinity;

        // Segundos hasta el aviso de mapa nuevo: antes, el menú aún puede estar tapando la partida.
        const float MapNoticeDelay = 3f;

        // Metros por encima del cuerpo que llevaba el muerto: en el mismo punto no se distinguirían.
        const float BodySpacing = 0.6f;

        [SerializeField] Vessel vessel;
        [SerializeField] Passages passages;
        [SerializeField] Crew crew;
        [SerializeField] DiveController dive;
        [SerializeField] ReturnBeacon beacon;
        [SerializeField] WorldMap map;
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

        // Solo en el anfitrión. El mapa guardado ya no sale igual, o la partida es anterior a los mapas.
        bool isMapReplaced;
        readonly System.Random seeds = new System.Random();

        // Solo en el anfitrión. Las fosas que ya tienen sus algas y conchas de esta inmersión.
        readonly HashSet<int> refilledLayers = new HashSet<int>();

        // En este equipo, en tiempo real. Quien entra después no ve la destrucción.
        float destructionStart = float.NegativeInfinity;

        public MatchInfo Info => info.Value;

        public WorldMap Map => map;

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
                dive.Crossed += OnCrossed;
                crew.Store.Traded += Save;
                trunk.CogAdded += OnCogAdded;
                crew.Hull.FaultOpened += OnFaultOpened;
                crew.Hull.PressureStruck += OnPressureStruck;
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

            map.Publish();
            loot.Restore(loaded == null || isMapReplaced ? map.CreateLoot() : loaded.Loot, map.Layer);

            if (loaded != null)
            {
                RestoreCrew();
            }

            crew.Portals.Distribute();
            if (isMapReplaced)
            {
                Invoke(nameof(AnnounceMapChange), MapNoticeDelay);
            }
        }

        void AnnounceMapChange() => crew.Notices.ShowHere(new CrewNotice { Kind = CrewNoticeKind.MapChanged });

        void RestoreCrew()
        {
            crew.Store.SetMoney(loaded.Money);
            vessel.SetSpeedLevel(loaded.SpeedLevel);

            // Las partidas anteriores a F11 no lo tienen.
            vessel.SetDepthLevel(Mathf.Max(1, loaded.DepthLevel));
            vessel.SetStations(loaded.Stations);
            vessel.RestoreEnergy(loaded.Energy);
            trunk.SetCogs(loaded.Cogs);
            loaded = null;
        }

        public override void OnNetworkDespawn()
        {
            info.OnValueChanged -= OnInfoChanged;
            CancelInvoke();
            if (IsServer)
            {
                dive.DiveStarted -= OnDiveStarted;
                dive.DiveEnded -= OnDiveEnded;
                dive.CrewGathered -= OnCrewGathered;
                dive.Crossed -= OnCrossed;
                crew.Store.Traded -= Save;
                trunk.CogAdded -= OnCogAdded;
                crew.Hull.FaultOpened -= OnFaultOpened;
                crew.Hull.PressureStruck -= OnPressureStruck;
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
            crew.Hull.StopPressure();
            dive.Stop();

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
            crew.Baits.Clear();
            crew.Radar.ResetRadar();
            dive.Restart();
            beacon.Clear();
            crew.Store.SetMoney(0);
            vessel.SetSpeedLevel(1);
            vessel.SetDepthLevel(1);
            vessel.SetStations(0);
            vessel.ResetEnergy();
            trunk.SetCogs(0);
            map.Generate(PickSeed());
            map.Publish();
            loot.Restore(map.CreateLoot(), map.Layer);
            crew.Portals.Distribute();

            // Tras una destrucción hay vivos, en cualquier sitio y con su carga: empiezan todos igual.
            foreach (var avatar in crew.Avatars)
            {
                avatar.Inventory.TakeAll();
                avatar.Effects.Clear();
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
            vessel.ReleaseSeats(avatar.OwnerClientId);
            var wasCarrying = crew.Bodies.PutDown(avatar);
            avatar.Vitals.Die();
            avatar.Effects.Clear();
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

        void OnPressureStruck(float loss)
        {
            crew.Notices.Announce(new CrewNotice { Kind = CrewNoticeKind.Pressure, HullLoss = loss });
        }

        // A media altura. Dentro de una base puede no quedar nadie: sin las paredes de su sala, acabarían al otro lado.
        void DropItems(Vector3 feet, Inventory items)
        {
            map.Interiors.ShowRoomsNear(feet);
            loot.Drop(feet + Vector3.up * (Water.EyeHeight / 2f), items);
        }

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

            // Antes de revivir: el oxígeno que recibe es el de su traje.
            avatar.Suit.Reset();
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
                Items = avatar.Inventory.Items,
                Suit = avatar.Suit.Levels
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
            // El muelle puede haber cambiado desde que se guardó.
            else if (!Water.IsInWater(saved.Position)
                && (saved.IsFromDisk || crew.IsTaken(saved.Position, Passages.PlayerClearance)))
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
                Oxygen = settings.SuitOxygenTimes[0]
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

            // Después de guardar, para que lo guardado siga siendo de fuera de la inmersión.
            refilledLayers.Clear();
            RefillForage();

            // Quien ha muerto en el muelle hace un momento no se queda sin la inmersión.
            ReviveAll();
            crew.Bodies.Clear();
            foreach (var player in absent.Values)
            {
                ReviveAbsent(player);
                if (DiveRules.ShouldBringAboard(player.IsAboard, SeaLevel.DepthOf(player.Position), vessel.Settings))
                {
                    player.Position = passages.FindCabinPoint(0);
                }
            }
        }

        void OnCrewGathered() => BringAbsentAboard(includeSwimmers: false);

        void OnCrossed(int layer)
        {
            BringAbsentAboard(includeSwimmers: true);
            if (map.Layer != layer)
            {
                ChangeLayer(layer);
            }
        }

        /// <summary>
        /// Solo en el anfitrión. Carga otra fosa y la publica: los demás la cargan al recibirla. Se lleva lo que es de la anterior y
        /// saca su botín. No mueve el submarino ni a los jugadores: quien lo pide los coloca en el mismo paso.
        /// </summary>
        public void ChangeLayer(int layer)
        {
            crew.Baits.Clear();
            beacon.Hide();
            loot.ShowLayer(layer);
            map.Load(layer);
            map.Publish();
            if (dive.IsDiveActive)
            {
                RefillForage();
            }
        }

        // En cada fosa, la primera vez que se llega en la inmersión.
        void RefillForage()
        {
            if (refilledLayers.Add(map.Layer))
            {
                loot.Refill(map.ForagePoints);
            }
        }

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
            foreach (var avatar in crew.Avatars)
            {
                avatar.Effects.Clear();
            }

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
                player.Suit = default;
                player.Oxygen = settings.SuitOxygenTimes[0];
            }
        }

        // Las ruedas y el tesoro de quien no está vuelven a la tripulación. Las bombonas se quedan con él.
        void ReturnCogs(PlayerState player)
        {
            var before = player.Items.CountCogs(trunk.Settings);
            if (before == 0)
            {
                return;
            }

            var isInWater = Water.IsInWater(player.Position);
            if (isInWater)
            {
                DropItems(player.Position, player.Items.RemoveAll(LootSettings.Cog));
                DropItems(player.Position, player.Items.RemoveAll(LootSettings.Treasure));
            }
            else
            {
                // Lo que no quepa sigue siendo suyo.
                while (trunk.TryDeposit(ref player.Items, out _))
                {
                }
            }

            var returned = before - player.Items.CountCogs(trunk.Settings);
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
                map.Generate(PickSeed());
                return;
            }

            map.Generate(data.MapSeed == 0 ? PickSeed() : data.MapSeed);
            isMapReplaced = data.MapSeed == 0 || data.MapCheck != map.Check;
            foreach (var saved in data.Players)
            {
                var player = saved.ToState();
                ReviveAbsent(player);

                // Donde estaba nadando puede haber ahora roca.
                if (isMapReplaced && !player.IsAboard)
                {
                    player.Position = passages.FindDockPoint(0).position;
                }

                absent.Add(saved.Id, player);
            }
        }

        // El 0 queda para las partidas sin mapa.
        int PickSeed() => seeds.Next(1, int.MaxValue);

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
                DepthLevel = vessel.DepthLevel,
                Stations = vessel.Stations,
                Cogs = trunk.Cogs,
                Loot = loot.ListAll(),
                MapSeed = map.Plan.Seed,
                MapCheck = map.Check,
                Energy = vessel.CopyEnergy(),
                Players = new List<SavedPlayer>(crew.Avatars.Count + absent.Count)
            };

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

using System.Collections.Generic;
using Submarine.Loot;
using Submarine.Piloting;
using Submarine.World;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>
    /// La tripulación en este equipo: quién hay, dónde está y su dibujo. Los avatares llegan por aquí al resto de la escena.
    /// </summary>
    public sealed class Crew : MonoBehaviour
    {
        [SerializeField] Vessel vessel;
        [SerializeField] Radar radar;
        [SerializeField] Passages passages;
        [SerializeField] DiveController dive;
        [SerializeField] MatchController match;
        [SerializeField] LootField loot;
        [SerializeField] Trunk trunk;
        [SerializeField] Store store;
        [SerializeField] CrewNotices notices;
        [SerializeField] WaterView waterView;
        [SerializeField] HullView hullView;
        [SerializeField] Bodies bodies;
        [SerializeField] Defibrillator defibrillator;
        [SerializeField] Portals portals;
        [SerializeField] EnergyPanel energyPanel;
        [SerializeField] Hull hull;
        [SerializeField] HullEffects hullEffects;
        [SerializeField] Repairs repairs;
        [SerializeField] RepairView repairView;
        [SerializeField] Baits baits;
        [SerializeField] Dressing dressing;

        // Metros a los lados, por encima y por debajo de las salas en los que un buceador asomaría dentro.
        const float DiverMargin = 0.5f;

        // Los avatares se registran al aparecer, a veces antes que el submarino en la red.
        readonly List<PlayerAvatar> avatars = new List<PlayerAvatar>();

        // Para elegir a quién mirar, en el orden de los avatares.
        readonly List<bool> alive = new List<bool>();

        // El del observado. Si se va, en su sitio queda el siguiente.
        int observedIndex;

        public Vessel Vessel => vessel;
        public Radar Radar => radar;
        public Passages Passages => passages;
        public DiveController Dive => dive;
        public MatchController Match => match;
        public LootField Loot => loot;
        public Trunk Trunk => trunk;
        public Store Store => store;
        public CrewNotices Notices => notices;
        public Bodies Bodies => bodies;
        public Defibrillator Defibrillator => defibrillator;
        public Portals Portals => portals;
        public EnergyPanel EnergyPanel => energyPanel;
        public Hull Hull => hull;
        public Repairs Repairs => repairs;
        public Baits Baits => baits;
        public IReadOnlyList<PlayerAvatar> Avatars => avatars;

        /// <summary>Por los ojos de quién ve el jugador de este equipo si no está vivo. Null si no mira por nadie.</summary>
        public PlayerAvatar Observed { get; private set; }

        /// <summary>Si la cámara está en la cabina. Sin nadie a quien mirar se queda donde estaba.</summary>
        public bool IsViewAboard { get; private set; }

        /// <summary>El jugador de este equipo mira por el periscopio. Sigue a bordo, pero ve lo de fuera.</summary>
        public bool IsPeriscopeView { get; private set; }

        /// <summary>Si se dibujan la cabina y lo que contiene.</summary>
        public bool IsInteriorDrawn => IsViewAboard && !IsPeriscopeView;

        /// <summary>Nombre de quien ocupa el asiento, o vacío si no hay nadie.</summary>
        public string NameOf(Seat seat)
        {
            var occupant = FindAvatar(seat.OccupantId);
            return occupant == null ? string.Empty : occupant.PlayerName;
        }

        public void Register(PlayerAvatar avatar) => avatars.Add(avatar);

        public void Unregister(PlayerAvatar avatar) => avatars.Remove(avatar);

        /// <returns>Null si no está.</returns>
        public PlayerAvatar FindAvatar(ulong clientId)
        {
            foreach (var avatar in avatars)
            {
                if (avatar.OwnerClientId == clientId)
                {
                    return avatar;
                }
            }

            return null;
        }

        /// <summary>Hay un jugador vivo a menos de esta distancia del punto.</summary>
        public bool IsTaken(Vector3 point, float clearance)
        {
            foreach (var avatar in avatars)
            {
                if (avatar.IsAlive && avatar.IsNear(point, clearance))
                {
                    return true;
                }
            }

            return false;
        }

        public int CountAlive()
        {
            var count = 0;
            foreach (var avatar in avatars)
            {
                if (avatar.IsAlive)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>Los vivos. Solo en el anfitrión.</summary>
        public int CountAboardOrInWater()
        {
            var count = 0;
            foreach (var avatar in avatars)
            {
                if (avatar.IsAlive && (avatar.IsAboard || Water.IsInWater(avatar.HostPosition)))
                {
                    count++;
                }
            }

            return count;
        }

        // Dibujo. Cada fotograma y en todos los equipos: el casco y los avatares ya están interpolados.
        void LateUpdate()
        {
            // Lo primero: todo lo que sigue usa el sitio de cada uno en Unity.
            foreach (var avatar in avatars)
            {
                avatar.Place();
            }

            var local = FindLocal();
            Observed = local == null || local.IsAlive ? null : ChooseObserved(local);
            IsPeriscopeView = local != null && local.IsAlive && local.IsAtPeriscope;
            foreach (var avatar in avatars)
            {
                var isViewer = avatar == local || avatar == Observed;

                // Desde fuera, los de a bordo asomarían por la popa, más estrecha que las salas.
                // Desde dentro, los de fuera asomarían por las salas, más anchas que la caja de choque.
                var isHidden = Vessel.IsInCabin(avatar.Position) ? !IsInteriorDrawn : IsInteriorDrawn && IsInRooms(avatar.transform.position);
                avatar.PlaceBody(vessel, isViewer, isVisible: avatar.IsAlive && !isViewer && !isHidden);
            }

            // Después de colocar a todos.
            bodies.Show(local, Observed);
            if (Observed != null)
            {
                local.WatchThrough(Observed);
            }

            // El agua y los nombres necesitan la cámara ya en su sitio.
            var viewer = Camera.main;
            if (local == null || viewer == null)
            {
                return;
            }

            var watched = local.IsAlive ? local : Observed;

            // Antes de la sacudida, que mueve toda la imagen.
            repairView.Show(watched, viewer.transform);
            if (watched != null)
            {
                IsViewAboard = Vessel.IsInCabin(watched.Position);
                if (IsViewAboard)
                {
                    // Solo gira la imagen: se apunta con los ojos del avatar, no con la cámara.
                    viewer.transform.rotation *= hullEffects.Shake();
                }
            }
            else if (IsViewAboard)
            {
                // Sin nadie a quien mirar, la cámara se queda quieta y el casco puede irse sin ella.
                IsViewAboard = Vessel.Settings.Interior.Contains(Vessel.ToLocal(viewer.transform.position));
            }

            hullEffects.ShowLights();

            hullView.Show(isExteriorDrawn: !IsViewAboard, isInteriorDrawn: IsInteriorDrawn);
            waterView.Show(viewer, IsInteriorDrawn);
            dressing.Boarded = IsInteriorDrawn ? vessel : null;
            foreach (var avatar in avatars)
            {
                avatar.ShowName(viewer.transform, waterView.Visibility);
            }
        }

        bool IsInRooms(Vector3 position)
        {
            var rooms = Vessel.Settings.Interior;
            rooms.Expand(new Vector3(2f * DiverMargin, 2f * DiverMargin, 0f));
            return rooms.Contains(Vessel.ToLocal(position));
        }

        PlayerAvatar FindLocal()
        {
            foreach (var avatar in avatars)
            {
                if (avatar.IsOwner)
                {
                    return avatar;
                }
            }

            return null;
        }

        // El mismo mientras siga vivo y conectado. Si no, el siguiente.
        PlayerAvatar ChooseObserved(PlayerAvatar local)
        {
            // No basta con «== null»: el de quien se ha ido cuenta como observado hasta pasar al siguiente.
            if (Observed is null)
            {
                return local.Vitals.Life == LifeState.Waiting ? FindFirstWatched() : FindNearestAlive(local);
            }

            var index = avatars.IndexOf(Observed);
            if (index >= 0)
            {
                observedIndex = index;
                if (Observed.IsAlive)
                {
                    return Observed;
                }
            }

            return FindNextAlive(observedIndex - 1, 1);
        }

        // El piloto o, si no hay, cualquiera.
        PlayerAvatar FindFirstWatched()
        {
            var pilot = FindAvatar(vessel.PilotSeat.OccupantId);
            return pilot != null && pilot.IsAlive ? pilot : FindNextAlive(-1, 1);
        }

        // El avatar de un muerto se queda donde murió.
        PlayerAvatar FindNearestAlive(PlayerAvatar local)
        {
            PlayerAvatar nearest = null;
            var shortest = float.PositiveInfinity;
            foreach (var avatar in avatars)
            {
                var distance = Vector3.Distance(DrawnPosition(avatar), DrawnPosition(local));
                if (avatar.IsAlive && distance < shortest)
                {
                    nearest = avatar;
                    shortest = distance;
                }
            }

            return nearest;
        }

        Vector3 DrawnPosition(PlayerAvatar avatar)
        {
            var position = avatar.transform.position;
            return Vessel.IsInCabin(avatar.Position) ? vessel.ToHull(position) : position;
        }

        /// <summary>Pasa a mirar por otro vivo. No hace nada si no mira por nadie.</summary>
        /// <param name="step">1, el siguiente; -1, el anterior.</param>
        public void Watch(int step)
        {
            if (Observed != null)
            {
                Observed = FindNextAlive(observedIndex, step);
            }
        }

        PlayerAvatar FindNextAlive(int from, int step)
        {
            alive.Clear();
            foreach (var avatar in avatars)
            {
                alive.Add(avatar.IsAlive);
            }

            var index = FindNext(alive, from, step);
            return index < 0 ? null : avatars[index];
        }

        /// <summary>El primer vivo a partir de este, sin contarlo hasta dar la vuelta entera.</summary>
        /// <param name="from">Puede quedar justo fuera de la lista.</param>
        /// <param name="step">1 o -1.</param>
        /// <returns>-1 si no hay ninguno.</returns>
        public static int FindNext(IReadOnlyList<bool> alive, int from, int step)
        {
            for (var i = 1; i <= alive.Count; i++)
            {
                var index = (int)Mathf.Repeat(from + step * i, alive.Count);
                if (alive[index])
                {
                    return index;
                }
            }

            return -1;
        }
    }
}

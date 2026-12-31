using System.Collections.Generic;
using Submarine.Piloting;
using Unity.Netcode;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>
    /// Los cuerpos de los muertos: de quién son, dónde están, quién los lleva, su plazo y su dibujo. Los cambia el anfitrión.
    /// </summary>
    public sealed class Bodies : NetworkBehaviour
    {
        // Metros. De los pies del portador a la raíz, en el muelle y a bordo, para que el modelo quede apoyado.
        const float FloorOffset = 0.5f;

        // Metros a bordo: su única X, por el pasillo libre de muebles; del tabique a la raíz y, en la cabina, su única Z, entre el periscopio y el tabique.
        const float AisleSide = -0.1f;
        const float WallClearance = 1.1f;
        const float CabinPlace = 0.1f;

        [SerializeField] Crew crew;
        [SerializeField] Vessel vessel;
        [SerializeField] DiverSettings settings;

        [Tooltip("Uno por jugador. Se colocan y se activan según la lista.")]
        [SerializeField] Transform[] views;

        [Tooltip("La luz de cada uno, en el mismo orden.")]
        [SerializeField] Renderer[] lights;

        NetworkList<BodyEntry> entries;

        // Solo en el anfitrión. Identificador de jugador de cada muerto, en el mismo orden: sobrevive a una reconexión.
        readonly List<string> playerIds = new List<string>();
        ushort lastId;

        /// <summary>Por orden de muerte.</summary>
        public int Count => entries.Count;

        public BodyEntry this[int index] => entries[index];

        /// <summary>Lo que ocupa uno en la carga de quien lo lleva.</summary>
        /// <param name="maxWeight">El que puede llevar.</param>
        public int WeightFor(int maxWeight) => settings.BodyWeightOf(maxWeight);

        void Awake() => entries = new NetworkList<BodyEntry>();

        public bool TryFind(ushort id, out BodyEntry body)
        {
            var index = IndexOf(id);
            body = index < 0 ? default : entries[index];
            return index >= 0;
        }

        /// <summary>El suyo, si está muerto y conectado.</summary>
        public bool TryFindOwned(ulong clientId, out BodyEntry body)
        {
            for (var i = 0; i < entries.Count; i++)
            {
                if (entries[i].OwnerId == clientId)
                {
                    body = entries[i];
                    return true;
                }
            }

            body = default;
            return false;
        }

        /// <summary>El que lleva este jugador.</summary>
        public bool TryFindCarried(ulong clientId, out BodyEntry body)
        {
            var index = IndexOfCarried(clientId);
            body = index < 0 ? default : entries[index];
            return index >= 0;
        }

        public bool IsCarrying(ulong clientId) => IndexOfCarried(clientId) >= 0;

        /// <summary>Lo que falta para que desaparezca. Infinito si está rescatado.</summary>
        public float SecondsLeft(BodyEntry body) => Mathf.Max(0f, (float)(body.Deadline - NetworkManager.ServerTime.Time));

        int IndexOf(ushort id)
        {
            for (var i = 0; i < entries.Count; i++)
            {
                if (entries[i].Id == id)
                {
                    return i;
                }
            }

            return -1;
        }

        int IndexOfCarried(ulong clientId)
        {
            for (var i = 0; i < entries.Count; i++)
            {
                if (entries[i].IsCarried && entries[i].CarrierId == clientId)
                {
                    return i;
                }
            }

            return -1;
        }

        // Cambios, solo en el anfitrión

        /// <param name="feet">Donde ha muerto.</param>
        public void Add(PlayerAvatar avatar, Vector3 feet)
        {
            if (entries.Count == views.Length)
            {
                RemoveAt(0);
            }

            entries.Add(new BodyEntry
            {
                Id = ++lastId,
                Name = avatar.PlayerName,
                OwnerId = avatar.OwnerClientId,
                CarrierId = Seat.Nobody,
                Position = feet,
                Rotation = avatar.transform.rotation,
                Deadline = NetworkManager.ServerTime.Time + settings.BodyTime
            });
            playerIds.Add(avatar.Identity.Id);
        }

        public void Carry(ushort id, ulong clientId)
        {
            var index = IndexOf(id);
            var body = entries[index];
            body.CarrierId = clientId;
            entries[index] = body;
        }

        /// <summary>Lo deja a los pies del portador. A bordo, dentro de su sala.</summary>
        /// <returns>Falso si no llevaba ninguno.</returns>
        public bool PutDown(PlayerAvatar carrier)
        {
            // Al cerrar la sala, el submarino puede salir de la red antes que los avatares.
            var index = IsSpawned ? IndexOfCarried(carrier.OwnerClientId) : -1;
            if (index < 0)
            {
                return false;
            }

            var body = entries[index];
            var feet = carrier.HostPosition;
            var isAboard = carrier.IsAboard;
            if (!isAboard && crew.Dive.IsCrossing)
            {
                // Se desconecta mientras se funde la imagen: iba a pasar a bordo con él. Fuera, se perdería.
                feet = crew.Passages.FindCabinPoint(carrier.OwnerClientId);
                isAboard = true;
            }

            body.CarrierId = Seat.Nobody;
            if (isAboard)
            {
                body.Position = ClampToRoom(feet + Vector3.down * FloorOffset, vessel.Settings);
                body.Rotation = Quaternion.identity;

                // También aquí: puede entrar y desconectarse antes del siguiente UpdateRescue.
                body.Deadline = double.PositiveInfinity;
            }
            else
            {
                body.Position = Water.IsInWater(feet) ? feet : feet + Vector3.down * FloorOffset;
                body.Rotation = carrier.transform.rotation;
            }

            entries[index] = body;
            return true;
        }

        /// <summary>El sitio de su sala donde queda tendido, a lo largo del casco, sin atravesar tabiques ni muebles.</summary>
        /// <param name="position">La raíz, en la copia de la cabina.</param>
        public static Vector3 ClampToRoom(Vector3 position, VesselSettings settings)
        {
            var room = settings.RoomAt(position.z);
            var range = settings.RangeOf(room);
            position.x = Vessel.CabinOrigin.x + AisleSide;
            position.z = room == Room.Cabin
                ? CabinPlace
                : Mathf.Clamp(position.z, range.x + WallClearance, range.y - WallClearance);
            return position;
        }

        /// <param name="clientId"><see cref="Seat.Nobody"/> si se ha desconectado.</param>
        public void SetOwner(string playerId, ulong clientId)
        {
            var index = IsSpawned ? playerIds.IndexOf(playerId) : -1;
            if (index >= 0)
            {
                var body = entries[index];
                body.OwnerId = clientId;
                entries[index] = body;
            }
        }

        /// <summary>No hace nada si este jugador no tiene cuerpo.</summary>
        public void Remove(string playerId)
        {
            var index = playerIds.IndexOf(playerId);
            if (index >= 0)
            {
                RemoveAt(index);
            }
        }

        public void Remove(ushort id) => RemoveAt(IndexOf(id));

        void RemoveAt(int index)
        {
            entries.RemoveAt(index);
            playerIds.RemoveAt(index);
        }

        public void Clear()
        {
            entries.Clear();
            playerIds.Clear();
        }

        /// <summary>
        /// Al cruzar a otra fosa, a los que quedan fuera se les acaba el plazo. Los de a bordo, y los que lleva alguien, siguen con el suyo.
        /// </summary>
        public void LoseOutside()
        {
            for (var i = entries.Count - 1; i >= 0; i--)
            {
                if (entries[i].IsOutside)
                {
                    Lose(i);
                }
            }
        }

        void Lose(int index)
        {
            var name = entries[index].Name;
            RemoveAt(index);
            crew.Notices.Announce(new CrewNotice { Kind = CrewNoticeKind.BodyLost, PlayerName = name });
        }

        /// <summary>En cada paso de física con inmersión. Llegar a bordo va antes que el plazo: en empate, se salva.</summary>
        public void UpdateRescue()
        {
            for (var i = entries.Count - 1; i >= 0; i--)
            {
                var body = entries[i];
                if (body.IsRescued)
                {
                    continue;
                }

                if (body.IsCarried && crew.FindAvatar(body.CarrierId).IsAboard)
                {
                    body.Deadline = double.PositiveInfinity;
                    entries[i] = body;
                }
                else if (SecondsLeft(body) == 0f)
                {
                    Lose(i);
                }
            }
        }

        // Dibujo

        /// <summary>Cada fotograma, después de colocar a los avatares: el portador y el casco se mueven.</summary>
        /// <param name="local">El de este equipo, o null.</param>
        /// <param name="observed">Por quien mira, o null.</param>
        public void Show(PlayerAvatar local, PlayerAvatar observed)
        {
            for (var i = 0; i < views.Length; i++)
            {
                var isVisible = i < entries.Count && TryPlace(views[i], entries[i], local, observed);
                views[i].gameObject.SetActive(isVisible);
                if (isVisible)
                {
                    lights[i].enabled = !entries[i].IsRescued;
                }
            }
        }

        /// <returns>Falso si no se ve: a la espalda de uno mismo taparía la vista, y desde fuera asomaría por el casco.</returns>
        bool TryPlace(Transform view, BodyEntry body, PlayerAvatar local, PlayerAvatar observed)
        {
            if (body.IsCarried)
            {
                // Quien acaba de entrar puede recibir el cuerpo antes que a su portador.
                var carrier = crew.FindAvatar(body.CarrierId);
                if (carrier == null || carrier == local || carrier == observed || IsHiddenByHull(carrier.transform.position))
                {
                    return false;
                }

                view.SetPositionAndRotation(carrier.Back.position, carrier.Back.rotation);
            }
            else if (IsHiddenByHull(body.Position))
            {
                return false;
            }
            else if (Vessel.IsInCabin(body.Position))
            {
                var jump = Vector3.up * crew.Defibrillator.JumpOf(body.Id);
                view.SetPositionAndRotation(vessel.ToHull(body.Position + jump), vessel.transform.rotation * body.Rotation);
            }
            else
            {
                view.SetPositionAndRotation(body.Position, body.Rotation);
            }

            return true;
        }

        bool IsHiddenByHull(Vector3 position) => Vessel.IsInCabin(position) && !crew.IsInteriorDrawn;
    }
}

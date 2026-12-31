using Submarine.Piloting;
using Submarine.World;
using Unity.Netcode;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>
    /// Paso entre el muelle, la cabina, el agua y las bases: atraque, puertas, escalera y sitios libres.
    /// Cada jugador consulta lo mismo que decide el anfitrión, que solo añade margen por el retraso.
    /// </summary>
    public sealed class Passages : NetworkBehaviour
    {
        /// <summary>Metros entre jugadores.</summary>
        public const float PlayerClearance = 1f;

        // Cápsula del jugador, para saber si cabe.
        const float PlayerRadius = 0.3f;
        const float PlayerHeight = 1.8f;

        // Se aparece un poco por encima del suelo: a ras, el propio suelo cuenta como ocupado. El del muelle está en Y = 0.
        const float SpawnHeight = 0.05f;
        const float DockEdgeInset = 0.6f;

        // Segundos que el casco puede ir por detrás en el equipo de quien entra desde el agua.
        const float HullLag = 0.25f;

        // Sitios que se prueban, en metros: a lo largo del borde del muelle o del casco, y a los lados de la escalera.
        static readonly float[] SideOffsets = { 0f, 1f, -1f, 2f, -2f };
        static readonly float[] LadderOffsets = { 0f, 1f, -1f };

        // En la puerta de una base. La repisa no da para más: por eso ahí caben más juntos.
        static readonly float[] BaseDoorOffsets = { 0f, 0.9f, -0.9f };
        const float BaseDoorClearance = 0.8f;

        // Metros por delante de la puerta de una base donde se aparece.
        const float InsideDistance = 1.5f;
        const float LedgeDistance = 0.9f;

        // Pies de quien sale al agua, en el espacio del casco: a estribor, junto a la puerta.
        static readonly Vector3 WaterExit = new Vector3(2.6f, -0.9f, 0f);

        [SerializeField] Vessel vessel;
        [SerializeField] Crew crew;
        [SerializeField] DiverSettings settings;
        [SerializeField] BoxCollider dock;
        [SerializeField] Transform hatchOutside;
        [SerializeField] Transform cabinSpawnPoints;
        [SerializeField] Transform dockSpawnPoints;

        [Tooltip("Capa World: lo que no puede quedar entre el casco y quien sale al agua.")]
        [SerializeField] LayerMask obstacles = 1 << 6;

        [Header("Cubos verticales a los que se apunta")]
        [SerializeField] Transform doorInside;
        [SerializeField] Transform doorOutside;
        [SerializeField] Transform ladder;

        [Header("Pies de quien usa la escalera")]
        [SerializeField] Transform ladderTop;
        [SerializeField] Transform ladderBottom;

        Vector3[] cabinPoints;

        void Awake()
        {
            cabinPoints = new Vector3[cabinSpawnPoints.childCount];
            for (var i = 0; i < cabinPoints.Length; i++)
            {
                cabinPoints[i] = vessel.ToCabin(cabinSpawnPoints.GetChild(i).position);
            }
        }

        // A dónde se apunta: el punto a la altura de los ojos, o el extremo más cercano.

        /// <summary>En la copia de la cabina, igual que los ojos.</summary>
        public Vector3 FindDoorInside(Vector3 eyes)
        {
            return AtEyeHeight(vessel.ToCabin(doorInside.position), doorInside, eyes);
        }

        public Vector3 FindDoorOutside(Vector3 eyes) => AtEyeHeight(doorOutside.position, doorOutside, eyes);

        /// <summary>La del muelle, que solo está en la primera fosa.</summary>
        public bool HasLadder => ladder.gameObject.activeInHierarchy;

        public Vector3 FindLadder(Vector3 eyes) => AtEyeHeight(ladder.position, ladder, eyes);

        static Vector3 AtEyeHeight(Vector3 center, Transform cube, Vector3 eyes) => AtEyeHeight(center, cube.lossyScale.y / 2f, eyes);

        static Vector3 AtEyeHeight(Vector3 center, float halfHeight, Vector3 eyes)
        {
            center.y = Mathf.Clamp(eyes.y, center.y - halfHeight, center.y + halfHeight);
            return center;
        }

        /// <summary>La puerta solo se abre desde su lado, no a través del casco.</summary>
        public bool IsOnDoorSide(Vector3 eyes)
        {
            return vessel.transform.InverseTransformPoint(eyes).x > vessel.Settings.HullSize.x / 2f;
        }

        // Bases

        WorldInteriors Interiors => crew.Match.Map.Interiors;

        /// <summary>La puerta de una base que se tiene delante y al alcance: desde fuera, la de entrar; desde dentro, la de salir.</summary>
        /// <param name="point">A dónde se apunta.</param>
        public bool TryFindBaseDoor(Vector3 eyes, out Vector3 point) => FindBaseAtDoor(eyes, 0f, out point) != null;

        /// <summary>Pies de quien sale por la puerta de la base en la que está esta posición.</summary>
        /// <returns>La misma posición si no es de ninguna: solo llega ahí un cliente modificado.</returns>
        public Vector3 FindOutside(Vector3 position)
        {
            var interior = Interiors.Find(position);
            return interior == null ? position : FeetAt(OutsideDoorOf(interior), LedgeDistance);
        }

        /// <summary>Esta posición está dentro de una base de las que tienen tesoro, aunque ya se lo hayan llevado.</summary>
        public bool IsInTreasureBase(Vector3 position)
        {
            var interior = Interiors.Find(position);
            return interior != null && interior.Map.HasTreasure;
        }

        // Null si no hay ninguna puerta a la que llegue.
        Interior FindBaseAtDoor(Vector3 eyes, float margin, out Vector3 point)
        {
            if (WorldInteriors.IsInside(eyes))
            {
                var inside = Interiors.Find(eyes);
                point = default;
                return inside != null && IsAtBaseDoor(inside.InsideDoor, true, eyes, margin, out point) ? inside : null;
            }

            // Están muy lejos unas de otras: solo puede haber una al alcance. Las de otra fosa están apagadas, y pueden coincidir en el sitio.
            var interiors = Interiors.ByPlace;
            for (var i = 0; i < interiors.Count; i++)
            {
                if (interiors[i] != null && interiors[i].OutsideDoor.gameObject.activeInHierarchy && IsAtBaseDoor(OutsideDoorOf(interiors[i]), false, eyes, margin, out point))
                {
                    return interiors[i];
                }
            }

            point = default;
            return null;
        }

        bool IsAtBaseDoor(Pose door, bool isInside, Vector3 eyes, float margin, out Vector3 point)
        {
            point = AtEyeHeight(door.position, Interior.DoorTop / 2f, eyes);
            return IsWithinReach(eyes, point, margin) && IsInFrontOfBaseDoor(door, isInside, eyes);
        }

        /// <summary>Delante de la puerta y sin salirse de su celda: ni a través de la pared, ni desde la sala de al lado, la de arriba o la de abajo.</summary>
        /// <param name="door">Con el frente hacia donde se aparece.</param>
        /// <param name="isInside">Es la de salir, y tiene techo.</param>
        public static bool IsInFrontOfBaseDoor(Pose door, bool isInside, Vector3 eyes)
        {
            var local = Quaternion.Inverse(door.rotation) * (eyes - door.position);
            return local.z > 0f && Mathf.Abs(local.x) < Interior.InnerSize / 2f && local.y > -Interior.DoorHeight
                && (!isInside || local.y < Interior.RoomHeight - Interior.DoorHeight);
        }

        static Pose OutsideDoorOf(Interior interior) => new Pose(interior.OutsideDoor.position, interior.OutsideDoor.rotation);

        /// <summary>Donde se aparece al cruzar. Siempre hay sitio: dejar a alguien encerrado sin oxígeno sería peor que un solape.</summary>
        public Vector3 FindBaseSpot(Interior interior, bool isEntering)
        {
            var door = isEntering ? interior.InsideDoor : OutsideDoorOf(interior);
            var first = FeetAt(door, isEntering ? InsideDistance : LedgeDistance) + Vector3.up * SpawnHeight;
            return FindSpotBeside(first, door.rotation * Vector3.right, BaseDoorOffsets, BaseDoorClearance);
        }

        /// <summary>Pies de quien está delante de la puerta de una base.</summary>
        public static Vector3 FeetAt(Pose door, float distance)
        {
            return door.position + door.rotation * new Vector3(0f, -Interior.DoorHeight, distance);
        }

        // Muelle

        public bool CanDock()
        {
            return DiveRules.CanDock(vessel.Depth, HorizontalDistance(hatchOutside.position, FindDockEdge()), vessel.Settings);
        }

        /// <param name="margin">Metros que se perdonan.</param>
        public bool CanBoardFromDock(Vector3 feet, float margin = 0f)
        {
            return DiveRules.CanBoard(CanDock(), HorizontalDistance(feet, FindDockEdge()) - margin, vessel.Settings);
        }

        /// <summary>Punto del contorno del muelle más cercano a la escotilla.</summary>
        Vector3 FindDockEdge()
        {
            var hatch = hatchOutside.position;
            hatch.y = dock.bounds.center.y;
            return dock.ClosestPoint(hatch);
        }

        static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            a.y = b.y;
            return Vector3.Distance(a, b);
        }

        // Sitios libres

        /// <summary>Siempre hay uno: si están todos ocupados, se repite.</summary>
        public Vector3 FindCabinPoint(ulong clientId)
        {
            foreach (var point in cabinPoints)
            {
                if (!crew.IsTaken(point, PlayerClearance))
                {
                    return point;
                }
            }

            return cabinPoints[(int)(clientId % (ulong)cabinPoints.Length)];
        }

        /// <summary>Donde se aparece en el muelle. Siempre hay uno, igual que en la cabina.</summary>
        public Transform FindDockPoint(ulong clientId)
        {
            foreach (Transform point in dockSpawnPoints)
            {
                if (!crew.IsTaken(point.position, PlayerClearance))
                {
                    return point;
                }
            }

            return dockSpawnPoints.GetChild((int)(clientId % (ulong)dockSpawnPoints.childCount));
        }

        public bool TryFindDockSpot(out Vector3 spot)
        {
            var edge = FindDockEdge();
            var along = Vector3.Cross(Vector3.up, edge - hatchOutside.position).normalized;

            // Recortar a esta zona mete cada sitio hacia dentro, también en las esquinas.
            var walkable = dock.bounds;
            walkable.Expand(-2f * DockEdgeInset);
            foreach (var offset in SideOffsets)
            {
                spot = walkable.ClosestPoint(edge + along * offset);
                spot.y = SpawnHeight;
                if (IsFree(spot))
                {
                    return true;
                }
            }

            spot = default;
            return false;
        }

        public bool TryFindWaterSpot(out Vector3 spot)
        {
            spot = default;

            // Con la puerta en un portal, el empujón impediría volver a entrar.
            if (crew.Portals.IsTouching(hatchOutside.position))
            {
                return false;
            }

            foreach (var offset in SideOffsets)
            {
                spot = vessel.transform.TransformPoint(WaterExit + Vector3.forward * offset);
                spot.y = Mathf.Min(spot.y, Water.FloatingFeet);
                if (IsFree(spot) && !IsBehindRock(spot, offset))
                {
                    return true;
                }
            }

            spot = default;
            return false;
        }

        // El terreno solo tiene una cara: un sitio dentro de la roca parece libre, pero desde el casco se cruza la cara.
        bool IsBehindRock(Vector3 spot, float offset)
        {
            var side = new Vector3(vessel.Settings.HullSize.x / 2f, WaterExit.y, offset);
            return Physics.Linecast(vessel.transform.TransformPoint(side), spot, obstacles, QueryTriggerInteraction.Ignore);
        }

        // Si todos están ocupados, se repite el primero: los jugadores no chocan entre sí.
        Vector3 FindSpotBeside(Vector3 first, Vector3 right, float[] offsets, float clearance)
        {
            foreach (var offset in offsets)
            {
                var spot = first + right * offset;
                if (IsFree(spot, clearance))
                {
                    return spot;
                }
            }

            return first;
        }

        /// <param name="clearance">Metros hasta otro jugador.</param>
        bool IsFree(Vector3 feet, float clearance = PlayerClearance)
        {
            var bottom = feet + Vector3.up * PlayerRadius;
            var top = feet + Vector3.up * (PlayerHeight - PlayerRadius);
            return !crew.IsTaken(feet, clearance)
                && !Physics.CheckCapsule(bottom, top, PlayerRadius, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore);
        }

        // Órdenes al anfitrión. Ve al jugador con retraso: por eso cada distancia lleva un margen.

        /// <summary>Pasa a la cabina, desde el muelle o desde el agua.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void EnterRpc(RpcParams rpcParams = default)
        {
            var avatar = crew.FindAvatar(rpcParams.Receive.SenderClientId);
            if (avatar == null || !avatar.IsAlive || crew.Dive.IsCrossing || avatar.IsAboard)
            {
                return;
            }

            var feet = avatar.HostPosition;
            var canEnter = Water.IsInWater(feet)
                ? CanEnterFromWater(EyesOf(feet))
                : CanBoardFromDock(feet, vessel.Settings.LatencyMargin);
            if (canEnter)
            {
                avatar.MoveTo(FindCabinPoint(avatar.OwnerClientId));
            }
        }

        /// <summary>Sale de la cabina, al muelle si está atracado y al agua si no.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void LeaveRpc(RpcParams rpcParams = default)
        {
            var avatar = crew.FindAvatar(rpcParams.Receive.SenderClientId);
            if (avatar == null || !avatar.IsAlive || crew.Dive.IsCrossing || !avatar.IsAboard || vessel.FindSeat(avatar.OwnerClientId) != null
                || crew.Bodies.IsCarrying(avatar.OwnerClientId))
            {
                return;
            }

            var eyes = EyesOf(avatar.HostPosition);
            if (!IsWithinReach(eyes, FindDoorInside(eyes), vessel.Settings.LatencyMargin))
            {
                return;
            }

            if (CanDock() ? TryFindDockSpot(out var spot) : TryFindWaterSpot(out spot))
            {
                avatar.MoveTo(spot);
            }
        }

        /// <summary>Al otro extremo de la escalera.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void LadderRpc(RpcParams rpcParams = default)
        {
            var avatar = crew.FindAvatar(rpcParams.Receive.SenderClientId);
            if (avatar == null || !avatar.IsAlive || crew.Dive.IsCrossing || avatar.IsAboard || avatar.IsArriving)
            {
                return;
            }

            var feet = avatar.HostPosition;
            var eyes = EyesOf(feet);
            if (HasLadder && IsWithinReach(eyes, FindLadder(eyes), vessel.Settings.LatencyMargin))
            {
                var end = Water.IsInWater(feet) ? ladderTop : ladderBottom;
                avatar.MoveTo(FindSpotBeside(end.position, end.right, LadderOffsets, PlayerClearance));
            }
        }

        /// <summary>Cruza la puerta de una base. Dice hacia dónde: una segunda petición, con retraso, no deshace el cruce.</summary>
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void BaseDoorRpc(bool isEntering, RpcParams rpcParams = default)
        {
            var avatar = crew.FindAvatar(rpcParams.Receive.SenderClientId);
            if (avatar == null || !avatar.IsAlive || crew.Dive.IsCrossing || avatar.IsAboard || avatar.IsArriving || avatar.IsInBase == isEntering
                || crew.Match.Info.Phase == MatchPhase.Ended)
            {
                return;
            }

            var feet = avatar.HostPosition;
            var interior = Water.IsInWater(feet)
                ? FindBaseAtDoor(EyesOf(feet), vessel.Settings.LatencyMargin, out _)
                : null;
            if (interior == null)
            {
                return;
            }

            avatar.MoveTo(FindBaseSpot(interior, isEntering));
            if (!isEntering)
            {
                avatar.Vitals.Protect(settings.BaseExitProtection);
            }
        }

        // En marcha, quien nada ve el casco por detrás de donde lo tiene el anfitrión.
        bool CanEnterFromWater(Vector3 eyes)
        {
            var motion = vessel.State.Motion;
            var speed = new Vector2(motion.Forward, motion.Vertical).magnitude;
            var margin = vessel.Settings.LatencyMargin + speed * HullLag;
            return IsOnDoorSide(eyes) && IsWithinReach(eyes, FindDoorOutside(eyes), margin);
        }

        bool IsWithinReach(Vector3 eyes, Vector3 target, float margin)
        {
            return Vector3.Distance(eyes, target) <= settings.PassageRange + margin;
        }

        static Vector3 EyesOf(Vector3 feet) => feet + Vector3.up * Water.EyeHeight;
    }
}

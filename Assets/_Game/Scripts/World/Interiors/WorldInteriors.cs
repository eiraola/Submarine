using System;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace Submarine.World
{
    /// <summary>
    /// Monta el interior de las bases, lejos del mapa, y enciende solo las salas que alguien tiene cerca.
    /// Por la red no viaja nada: la semilla da los mapas, y las posiciones, las salas.
    /// </summary>
    public sealed class WorldInteriors : MonoBehaviour
    {
        // El mapa llega a 300 m y los interiores empiezan mucho después.
        const float MinX = 1000f;

        static readonly ProfilerMarker PlanMarker = new ProfilerMarker("Interiors.Plan");
        static readonly ProfilerMarker BuildMarker = new ProfilerMarker("Interiors.Build");
        static readonly ProfilerMarker RoomsMarker = new ProfilerMarker("Interiors.Rooms");

        // Hacia dónde está cada vecina, y el giro que lleva hasta ella un panel hecho en −Z.
        static readonly (InteriorCell Step, Quaternion Rotation)[] Faces =
        {
            (new InteriorCell(0, -1, 0), Quaternion.identity),
            (new InteriorCell(-1, 0, 0), Quaternion.Euler(0f, 90f, 0f)),
            (new InteriorCell(0, 1, 0), Quaternion.Euler(0f, 180f, 0f)),
            (new InteriorCell(1, 0, 0), Quaternion.Euler(0f, 270f, 0f)),
            (new InteriorCell(0, 0, -1), Quaternion.Euler(-90f, 0f, 0f)),
            (new InteriorCell(0, 0, 1), Quaternion.Euler(90f, 0f, 0f))
        };

        [Header("Piezas, con el centro de la celda como origen")]
        [SerializeField] GameObject floor;
        [SerializeField] GameObject floorHole;
        [SerializeField] GameObject ceiling;
        [SerializeField] GameObject ceilingHole;

        [Tooltip("En −Z, como las tres siguientes.")]
        [SerializeField] GameObject wall;
        [SerializeField] GameObject wallHole;

        [Tooltip("La pared de la entrada con la puerta de salida.")]
        [SerializeField] GameObject exit;

        [Tooltip("El marco verde del hueco que lleva a la salida.")]
        [SerializeField] GameObject exitFrame;

        [Header("Muebles, con el mismo origen. Vacío donde no hay")]
        [Tooltip("Uno por tipo de sala: entrada, dormitorio, comedor, laboratorio, almacén y máquinas. El centro de la entrada son las maletas, que también salen en otras.")]
        [SerializeField] Furniture[] furniture;
        [SerializeField] GameObject lamp;

        [Tooltip("Rayas de contar días.")]
        [SerializeField] GameObject marks;

        [Tooltip("Materiales que cambian con la distancia a la salida.")]
        [SerializeField] Tone[] tones;

        [Header("Salas")]
        [Tooltip("Metros hasta la sala a los que se enciende. Más de lo que se ve dentro.")]
        [SerializeField, Min(0f)] float showDistance = 30f;

        [Tooltip("Metros a los que se apaga. Más que el anterior, para que no cambie en el límite.")]
        [SerializeField, Min(0f)] float hideDistance = 40f;

        [Tooltip("Metros a los que se enciende en el mismo fotograma. El resto, poco a poco: en la grande son más de cien salas.")]
        [SerializeField, Min(0f)] float jumpDistance = 8f;

        [Tooltip("Milisegundos por fotograma que se gastan en encender o apagar poco a poco.")]
        [SerializeField, Min(0.1f)] float budget = 0.5f;

        readonly List<Transform> roots = new List<Transform>();
        // En el orden de Interior.FindIndex.
        readonly List<Building> buildings = new List<Building>();
        readonly List<MeshRenderer> renderers = new List<MeshRenderer>();
        InteriorMap[] maps;
        Interior[] byPlace;

        /// <summary>Uno por lugar del mapa, por capas. Null donde no hay interior.</summary>
        public IReadOnlyList<InteriorMap> Maps => maps;

        /// <summary>Lo mismo, ya en su sitio.</summary>
        public IReadOnlyList<Interior> ByPlace => byPlace;

        public static bool IsInside(Vector3 position) => position.x > MinX;

        /// <summary>El interior en el que está una posición de dentro. Null si no es de ninguno.</summary>
        public Interior Find(Vector3 position)
        {
            var left = Interior.FindIndex(position);
            foreach (var interior in byPlace)
            {
                if (interior != null && left-- == 0)
                {
                    return interior;
                }
            }

            return null;
        }

        /// <summary>De una vez, con los lugares ya en su sitio. Quita los del mapa anterior y deja las salas apagadas.</summary>
        /// <param name="places">Los de cada capa, en el orden de su tabla.</param>
        public void Generate(WorldPlan plan, IReadOnlyList<Place> places)
        {
            using (PlanMarker.Auto())
            {
                maps = Interior.CreateMaps(plan);
                byPlace = PutInPlace(maps, places);
            }

            using (BuildMarker.Auto())
            {
                Clear();
                foreach (var interior in byPlace)
                {
                    if (interior != null)
                    {
                        Build(interior);
                    }
                }
            }
        }

        /// <summary>Los interiores de unos mapas, según la puerta de cada lugar.</summary>
        public static Interior[] PutInPlace(IReadOnlyList<InteriorMap> maps, IReadOnlyList<Place> places)
        {
            var interiors = new Interior[maps.Count];
            var index = 0;
            for (var i = 0; i < interiors.Length; i++)
            {
                interiors[i] = maps[i] == null ? null : new Interior(maps[i], places[i].Door, index++);
            }

            return interiors;
        }

        /// <summary>
        /// Enciende las salas cercanas a alguno de los que miran y apaga las demás. Las que no caben en este fotograma quedan para el siguiente.
        /// </summary>
        /// <param name="viewers">Solo los que están dentro.</param>
        public void UpdateRooms(List<Vector3> viewers)
        {
            using var _ = RoomsMarker.Auto();
            var end = Time.realtimeSinceStartupAsDouble + budget / 1000.0;
            for (var i = 0; i < buildings.Count; i++)
            {
                // Sin nadie dentro ni nada encendido no hay nada que cambiar.
                if (buildings[i].ShownCount == 0 && !HasViewer(i, viewers))
                {
                    continue;
                }

                foreach (var room in buildings[i].Rooms)
                {
                    var isNear = IsNear(room, viewers, room.IsShown ? hideDistance : showDistance);
                    if (isNear == room.IsShown)
                    {
                        continue;
                    }

                    if (Time.realtimeSinceStartupAsDouble < end || (isNear && IsNear(room, viewers, jumpDistance)))
                    {
                        room.SetShown(isNear);
                    }
                }
            }
        }

        /// <summary>Hasta la siguiente actualización. Para mirar las paredes donde no hay nadie.</summary>
        public void ShowRoomsNear(Vector3 position)
        {
            foreach (var building in buildings)
            {
                foreach (var room in building.Rooms)
                {
                    if (room.IsNear(position, jumpDistance))
                    {
                        room.SetShown(true);
                    }
                }
            }
        }

        static bool HasViewer(int index, List<Vector3> viewers)
        {
            foreach (var viewer in viewers)
            {
                if (Interior.FindIndex(viewer) == index)
                {
                    return true;
                }
            }

            return false;
        }

        static bool IsNear(Room room, List<Vector3> viewers, float distance)
        {
            foreach (var viewer in viewers)
            {
                if (room.IsNear(viewer, distance))
                {
                    return true;
                }
            }

            return false;
        }

        // Una vez por partida: no pide pool. Apagados ya, porque Destroy espera al final del fotograma.
        void Clear()
        {
            foreach (var root in roots)
            {
                root.gameObject.SetActive(false);
                Destroy(root.gameObject);
            }

            roots.Clear();
            buildings.Clear();
        }

        void Build(Interior interior)
        {
            var root = new GameObject("Interior").transform;
            root.SetParent(transform, false);
            root.SetPositionAndRotation(interior.Pose.position, interior.Pose.rotation);
            roots.Add(root);
            var building = new Building();
            buildings.Add(building);
            for (var i = 0; i < interior.Map.Rooms.Length; i++)
            {
                // Apagada antes de llenarla: sus piezas no se activan hasta que haga falta.
                var view = new GameObject($"Room {i}");
                view.SetActive(false);
                view.transform.SetParent(root, false);
                building.Rooms.Add(new Room(building, view, AddPieces(interior, i, view.transform)));
                AddDecor(interior, interior.Map.Decor[i], view.transform);
            }
        }

        // Devuelve lo que ocupa la sala, desde el origen del interior.
        Bounds AddPieces(Interior interior, int index, Transform parent)
        {
            var map = interior.Map;
            var room = map.Rooms[index];
            var doors = Array.FindAll(map.Doors, door => door.RoomA == index || door.RoomB == index);
            var wayOut = Array.FindIndex(doors, door => map.Rooms[GetOther(door, index)].Distance == room.Distance - 1);
            var bounds = new Bounds(GetCenter(interior, room.Cells[0]), Vector3.one * Interior.CellSize);
            foreach (var cell in room.Cells)
            {
                var center = GetCenter(interior, cell);
                bounds.Encapsulate(new Bounds(center, Vector3.one * Interior.CellSize));
                foreach (var (step, rotation) in Faces)
                {
                    var next = cell + step;
                    if (Array.Exists(room.Cells, other => other.IsSame(next)))
                    {
                        continue;
                    }

                    var door = Array.FindIndex(doors, item => item.Joins(cell, next));
                    AddPanel(step, rotation, door >= 0, index == 0, center, parent);
                    if (door >= 0 && door == wayOut)
                    {
                        Instantiate(exitFrame, parent).transform.SetLocalPositionAndRotation(center, rotation);
                    }
                }
            }

            return bounds;
        }

        void AddDecor(Interior interior, RoomDecor decor, Transform parent)
        {
            foreach (var prop in decor.Props)
            {
                var prefab = GetPrefab(decor.Kind, prop.Part);
                if (prefab != null)
                {
                    Instantiate(prefab, parent).transform.SetLocalPositionAndRotation(GetCenter(interior, prop.Cell), Faces[prop.Turn].Rotation);
                }
            }

            if (decor.Stage > 0)
            {
                ApplyTone(decor.Stage, parent);
            }
        }

        GameObject GetPrefab(RoomKind kind, InteriorPart part) => part switch
        {
            InteriorPart.Ceiling => furniture[(int)kind].ceiling,
            InteriorPart.Center => furniture[(int)kind].center,
            InteriorPart.Side => furniture[(int)kind].side,
            InteriorPart.Suitcases => furniture[(int)RoomKind.Entrance].center,
            InteriorPart.Lamp => lamp,
            InteriorPart.Marks => marks,
            _ => throw new ArgumentOutOfRangeException(nameof(part))
        };

        // Con materiales compartidos: uno por pieza rompería el SRP Batcher.
        void ApplyTone(int stage, Transform room)
        {
            room.GetComponentsInChildren(true, renderers);
            foreach (var view in renderers)
            {
                foreach (var tone in tones)
                {
                    if (view.sharedMaterial == tone.near)
                    {
                        view.sharedMaterial = stage == InteriorDecor.LastStage ? tone.far : tone.middle;
                        break;
                    }
                }
            }
        }

        void AddPanel(InteriorCell step, Quaternion rotation, bool hasHole, bool isEntrance, Vector3 center, Transform parent)
        {
            GameObject prefab;
            if (step.Floor != 0)
            {
                rotation = Quaternion.identity;
                prefab = step.Floor < 0 ? hasHole ? floorHole : floor : hasHole ? ceilingHole : ceiling;
            }
            else if (isEntrance && step.Z < 0)
            {
                prefab = exit;
            }
            else
            {
                prefab = hasHole ? wallHole : wall;
            }

            Instantiate(prefab, parent).transform.SetLocalPositionAndRotation(center, rotation);
        }

        static Vector3 GetCenter(Interior interior, InteriorCell cell) =>
            interior.GetFloor(cell) + Vector3.up * (Interior.InnerSize / 2f);

        static int GetOther(InteriorDoor door, int room) => door.RoomA == room ? door.RoomB : door.RoomA;

        [Serializable]
        struct Furniture
        {
            public GameObject ceiling;
            public GameObject center;
            public GameObject side;
        }

        [Serializable]
        struct Tone
        {
            [Tooltip("El de los prefabs. En el último tercio, el tercero.")]
            public Material near;
            public Material middle;
            public Material far;
        }

        sealed class Building
        {
            public readonly List<Room> Rooms = new List<Room>();
            public int ShownCount;
        }

        sealed class Room
        {
            readonly Building building;
            readonly GameObject view;
            readonly Matrix4x4 toCenter;
            readonly Vector3 extents;

            public Room(Building building, GameObject view, Bounds bounds)
            {
                this.building = building;
                this.view = view;
                toCenter = Matrix4x4.Translate(-bounds.center) * view.transform.worldToLocalMatrix;
                extents = bounds.extents;
            }

            public bool IsShown { get; private set; }

            // Cada fotograma, por sala y por jugador: a mano, sin llamadas al motor.
            public bool IsNear(Vector3 position, float distance)
            {
                var local = toCenter.MultiplyPoint3x4(position);
                var x = Mathf.Max(0f, Mathf.Abs(local.x) - extents.x);
                var y = Mathf.Max(0f, Mathf.Abs(local.y) - extents.y);
                var z = Mathf.Max(0f, Mathf.Abs(local.z) - extents.z);
                return x * x + y * y + z * z < distance * distance;
            }

            public void SetShown(bool isShown)
            {
                if (isShown != IsShown)
                {
                    IsShown = isShown;
                    building.ShownCount += isShown ? 1 : -1;
                    view.SetActive(isShown);
                }
            }
        }
    }
}

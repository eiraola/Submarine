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

        // Hacia dónde está cada vecina, y el giro de lo que va en esa cara. Las cuatro primeras, en el orden de los giros de InteriorProp.
        static readonly (InteriorCell Step, Quaternion Rotation)[] Faces =
        {
            (new InteriorCell(0, -1, 0), Quaternion.identity),
            (new InteriorCell(-1, 0, 0), Quaternion.Euler(0f, 90f, 0f)),
            (new InteriorCell(0, 1, 0), Quaternion.Euler(0f, 180f, 0f)),
            (new InteriorCell(1, 0, 0), Quaternion.Euler(0f, 270f, 0f)),
            (new InteriorCell(0, 0, -1), Quaternion.identity),
            (new InteriorCell(0, 0, 1), Quaternion.identity)
        };

        [Header("Piezas, con el centro del suelo de la celda como origen y la pared en −Z")]
        [Tooltip("Paredes, suelos y techos de cada acabado.")]
        [SerializeField] Finish[] finishes;

        [Tooltip("Una por tipo de sala: entrada, dormitorio, comedor, laboratorio, almacén, máquinas y mando.")]
        [SerializeField] RoomKit[] rooms;

        [Tooltip("La pared de la entrada con la puerta de salida.")]
        [SerializeField] GameObject exit;

        [Header("Marco verde del paso que lleva a la salida")]
        [SerializeField] GameObject exitFrameWall;
        [SerializeField] GameObject exitFrameFloor;
        [SerializeField] GameObject exitFrameCeiling;

        [Header("Muebles de cualquier sala")]
        [SerializeField] GameObject luggage;
        [SerializeField] GameObject treasure;

        [Tooltip("Rayas de contar días: las normales y las del tesoro.")]
        [SerializeField] GameObject[] marks;

        [Header("Material de todas las piezas")]
        [Tooltip("El de los prefabs. Los otros dos, en el segundo tercio hacia el fondo y en el último.")]
        [SerializeField] Material near;
        [SerializeField] Material middle;
        [SerializeField] Material far;

        [Header("Salas")]
        [Tooltip("Metros hasta la sala a los que se enciende. Más de lo que se ve dentro.")]
        [SerializeField, Min(0f)] float showDistance = 24f;

        [Tooltip("Metros a los que se apaga. Más que el anterior, para que no cambie en el límite.")]
        [SerializeField, Min(0f)] float hideDistance = 30f;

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
            var decor = map.Decor[index];
            var doors = Array.FindAll(map.Doors, door => door.RoomA == index || door.RoomB == index);
            var wayOut = Array.FindIndex(doors, door => map.Rooms[GetOther(door, index)].Distance == room.Distance - 1);
            var bounds = GetBounds(interior, room.Cells[0]);
            foreach (var cell in room.Cells)
            {
                var ground = interior.GetFloor(cell);
                bounds.Encapsulate(GetBounds(interior, cell));
                for (var turn = 0; turn < Faces.Length; turn++)
                {
                    var (step, rotation) = Faces[turn];
                    var next = cell + step;
                    if (Array.Exists(room.Cells, other => other.IsSame(next)))
                    {
                        continue;
                    }

                    var door = Array.FindIndex(doors, item => item.Joins(cell, next));
                    var isExit = index == 0 && step.Z < 0;
                    Add(isExit ? exit : GetPanel(decor, cell, turn, door >= 0), ground, rotation, parent);
                    if (door >= 0 && door == wayOut)
                    {
                        Add(step.Floor == 0 ? exitFrameWall : step.Floor < 0 ? exitFrameFloor : exitFrameCeiling, ground, rotation, parent);
                    }
                }
            }

            return bounds;
        }

        void AddDecor(Interior interior, RoomDecor decor, Transform parent)
        {
            foreach (var prop in decor.Props)
            {
                if (prop.Part != InteriorPart.Window)
                {
                    Add(GetProp(rooms[(int)decor.Kind], prop), interior.GetFloor(prop.Cell), Faces[prop.Turn].Rotation, parent);
                }
            }

            if (decor.Stage > 0)
            {
                ApplyTone(decor.Stage, parent);
            }
        }

        static void Add(GameObject prefab, Vector3 ground, Quaternion rotation, Transform parent) =>
            Instantiate(prefab, parent).transform.SetLocalPositionAndRotation(ground, rotation);

        GameObject GetPanel(RoomDecor decor, InteriorCell cell, int turn, bool hasHole)
        {
            var finish = finishes[rooms[(int)decor.Kind].finish];
            var step = Faces[turn].Step;
            if (step.Floor != 0)
            {
                return step.Floor < 0 ? hasHole ? finish.floorHole : finish.floor : hasHole ? finish.ceilingHole : finish.ceiling;
            }

            var hasWindow = Array.Exists(decor.Props, prop => prop.Part == InteriorPart.Window && prop.Turn == turn && prop.Cell.IsSame(cell));
            return hasHole ? finish.door : hasWindow ? finish.window : finish.wall;
        }

        GameObject GetProp(RoomKit room, InteriorProp prop) => prop.Part switch
        {
            InteriorPart.Wall => Pick(room.walls, prop.Variant),
            InteriorPart.Corner => Pick(room.corners, prop.Variant),
            InteriorPart.Center => Pick(room.centers, prop.Variant),
            InteriorPart.Big => Pick(room.bigs, prop.Variant),
            InteriorPart.Dock => room.dock,
            InteriorPart.Luggage => luggage,
            InteriorPart.Treasure => treasure,
            InteriorPart.Lamp => room.lamp,
            InteriorPart.Marks => marks[prop.Variant],
            _ => throw new ArgumentOutOfRangeException(nameof(prop))
        };

        static GameObject Pick(GameObject[] prefabs, int variant) => prefabs[variant % prefabs.Length];

        // Con materiales compartidos: uno por pieza rompería el SRP Batcher.
        void ApplyTone(int stage, Transform room)
        {
            room.GetComponentsInChildren(true, renderers);
            foreach (var view in renderers)
            {
                if (view.sharedMaterial == near)
                {
                    view.sharedMaterial = stage == InteriorDecor.LastStage ? far : middle;
                }
            }
        }

        static Bounds GetBounds(Interior interior, InteriorCell cell) =>
            new Bounds(interior.GetFloor(cell) + Vector3.up * (Interior.RoomHeight / 2f),
                new Vector3(Interior.CellSize, Interior.CellHeight, Interior.CellSize));

        static int GetOther(InteriorDoor door, int room) => door.RoomA == room ? door.RoomB : door.RoomA;

        [Serializable]
        struct Finish
        {
            public GameObject wall;
            public GameObject door;

            [Tooltip("Vacío si no tiene. Los huecos, solo donde se cambia de piso.")]
            public GameObject window;
            public GameObject floor;
            public GameObject floorHole;
            public GameObject ceiling;
            public GameObject ceilingHole;
        }

        // Cada lista, con las variantes que se quieran.
        [Serializable]
        struct RoomKit
        {
            [Tooltip("Su puesto en la tabla de acabados.")]
            public int finish;
            public GameObject lamp;
            public GameObject[] walls;
            public GameObject[] corners;

            [Tooltip("Vacío en máquinas, que nunca lleva.")]
            public GameObject[] centers;

            [Tooltip("Entre dos celdas.")]
            public GameObject[] bigs;

            [Tooltip("Entre cuatro celdas. Solo el almacén.")]
            public GameObject dock;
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

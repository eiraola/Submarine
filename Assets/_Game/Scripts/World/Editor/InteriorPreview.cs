using System;
using UnityEditor;
using UnityEngine;

namespace Submarine.World.Editor
{
    /// <summary>Dibuja el interior de una semilla, con una lámina por piso: distancia, botín, puertas y huecos.</summary>
    public sealed class InteriorPreview : EditorWindow
    {
        /// <summary>Un tipo de base y las ruedas que reparte, mínimo y máximo.</summary>
        public readonly struct BaseType
        {
            public BaseType(string name, InteriorSettings settings, Vector2Int loot)
            {
                Name = name;
                Settings = settings;
                Loot = loot;
            }

            public string Name { get; }
            public InteriorSettings Settings { get; }
            public Vector2Int Loot { get; }
        }

        /// <summary>Con los números del juego.</summary>
        public static BaseType[] Types => new[]
        {
            LoadType("Pequeña", "Base pequeña"),
            LoadType("Mediana", "Base mediana"),
            LoadType("Grande", "Base grande")
        };

        const float WallWidth = 3f;
        const int SheetMargin = 12;

        // Parte de la celda que ocupa el paso de una puerta.
        const float DoorShare = 0.4f;

        const int WheelsPerCell = 4;
        const float WheelShare = 0.16f;
        static readonly Vector2 MinSize = new Vector2(1000f, 450f);

        static readonly Color Near = new Color32(60, 135, 135, 255);
        static readonly Color Far = new Color32(210, 60, 60, 255);
        static readonly Color Entrance = new Color32(70, 190, 120, 255);
        static readonly Color Wheel = new Color32(255, 205, 70, 255);
        static readonly Color Wall = new Color32(230, 240, 238, 255);

        [SerializeField] int type = 1;
        [SerializeField] int seed = 1;
        InteriorMap map;
        GUIStyle roomLabel;

        [MenuItem("Submarine/Mapa/Ver interior")]
        static void Open() => GetWindow<InteriorPreview>("Interior").minSize = MinSize;

        /// <summary>Con las ruedas que tocan a esa semilla, repartidas entre el mínimo y el máximo.</summary>
        public static InteriorMap Create(int type, int seed)
        {
            var target = Types[type];
            var loot = target.Loot.x + (seed & int.MaxValue) % (target.Loot.y - target.Loot.x + 1);
            return InteriorGenerator.Create(seed, target.Settings, loot);
        }

        static BaseType LoadType(string name, string placeName)
        {
            var settings = AssetDatabase.LoadAssetAtPath<WorldSettings>("Assets/_Game/Settings/WorldSettings.asset");
            foreach (var layer in settings.Layers)
            {
                foreach (var place in layer.Places)
                {
                    if (place.Name == placeName)
                    {
                        return new BaseType(name, place.Interior, place.Loot[0]);
                    }
                }
            }

            throw new InvalidOperationException($"{placeName} no está en el mapa.");
        }

        void OnEnable() => map = Create(type, seed);

        void OnGUI()
        {
            EditorGUI.BeginChangeCheck();
            type = EditorGUILayout.Popup("Tipo", type, Array.ConvertAll(Types, item => item.Name));
            seed = EditorGUILayout.IntField("Semilla", seed);
            if (EditorGUI.EndChangeCheck())
            {
                map = Create(type, seed);
            }

            EditorGUILayout.LabelField($"{map.Rooms.Length} salas · profundidad {map.Rooms[map.TreasureRoom].Distance}. "
                + "Número: puertas hasta la entrada (E). ★: la más lejana. Amarillo: ruedas. ↑ ↓: huecos.");
            var area = GUILayoutUtility.GetRect(0f, 0f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            if (Event.current.type == EventType.Repaint)
            {
                DrawFloors(area);
            }
        }

        void DrawFloors(Rect area)
        {
            roomLabel = new GUIStyle(EditorStyles.whiteMiniLabel) { clipping = TextClipping.Overflow, wordWrap = false };
            var lowest = 0;
            var highest = 0;
            foreach (var room in map.Rooms)
            {
                lowest = Math.Min(lowest, room.Cells[0].Floor);
                highest = Math.Max(highest, room.Cells[0].Floor);
            }

            // Del piso de la entrada al más alejado.
            var count = highest - lowest + 1;
            var step = lowest < 0 ? -1 : 1;
            var width = area.width / count;
            for (var i = 0; i < count; i++)
            {
                var sheet = new Rect(area.x + i * width, area.y, width, area.height);
                GUI.Label(new Rect(sheet) { height = EditorGUIUtility.singleLineHeight }, $"Piso {i * step}", EditorStyles.boldLabel);
                sheet.yMin += EditorGUIUtility.singleLineHeight;
                DrawFloor(new RectOffset(SheetMargin, SheetMargin, SheetMargin, SheetMargin).Remove(sheet), i * step);
            }
        }

        void DrawFloor(Rect sheet, int floor)
        {
            var (min, max) = GetBounds(floor);

            // En píxeles enteros: si no, se ven rayas entre las celdas de una sala.
            var size = Mathf.Floor(Mathf.Min(sheet.width / (max.x - min.x + 1), sheet.height / (max.y - min.y + 1)));
            sheet.position = new Vector2(Mathf.Round(sheet.x), Mathf.Round(sheet.y));

            // Z crece hacia arriba y la ventana hacia abajo.
            Rect GetRect(InteriorCell cell) =>
                new Rect(sheet.x + (cell.X - min.x) * size, sheet.y + (max.y - cell.Z) * size, size, size);

            for (var i = 0; i < map.Rooms.Length; i++)
            {
                if (map.Rooms[i].Cells[0].Floor == floor)
                {
                    DrawRoom(i, GetRect);
                }
            }

            foreach (var door in map.Doors)
            {
                if (door.IsShaft)
                {
                    DrawShaft(door, floor, GetRect);
                }
                else if (door.CellA.Floor == floor)
                {
                    DrawDoor(GetRect(door.CellA), GetRect(door.CellB), GetColor(door.RoomA));
                }
            }
        }

        (Vector2Int Min, Vector2Int Max) GetBounds(int floor)
        {
            var min = new Vector2Int(int.MaxValue, int.MaxValue);
            var max = new Vector2Int(int.MinValue, int.MinValue);
            foreach (var room in map.Rooms)
            {
                foreach (var cell in room.Cells)
                {
                    if (cell.Floor == floor)
                    {
                        min = Vector2Int.Min(min, new Vector2Int(cell.X, cell.Z));
                        max = Vector2Int.Max(max, new Vector2Int(cell.X, cell.Z));
                    }
                }
            }

            return (min, max);
        }

        void DrawRoom(int index, Func<InteriorCell, Rect> getRect)
        {
            var room = map.Rooms[index];
            foreach (var cell in room.Cells)
            {
                EditorGUI.DrawRect(getRect(cell), GetColor(index));
            }

            foreach (var cell in room.Cells)
            {
                DrawWalls(room, cell, getRect(cell));
            }

            var text = index == 0 ? "E" : index == map.TreasureRoom ? "★" : room.Distance.ToString();
            GUI.Label(getRect(room.Cells[0]), text, roomLabel);
            for (var i = 0; i < room.Loot; i++)
            {
                DrawWheel(getRect(room.Cells[i / WheelsPerCell]), i % WheelsPerCell);
            }
        }

        // En fila, abajo.
        static void DrawWheel(Rect cell, int index)
        {
            var size = cell.width * WheelShare;
            var x = cell.x + cell.width * (index + 0.5f) / WheelsPerCell - size / 2f;
            EditorGUI.DrawRect(new Rect(x, cell.yMax - 2f * size - WallWidth / 2f, size, size), Wheel);
        }

        static void DrawWalls(InteriorRoom room, InteriorCell cell, Rect rect)
        {
            const float half = WallWidth / 2f;
            if (!Contains(room, cell.X - 1, cell.Z))
            {
                EditorGUI.DrawRect(new Rect(rect.xMin - half, rect.y, WallWidth, rect.height), Wall);
            }

            if (!Contains(room, cell.X + 1, cell.Z))
            {
                EditorGUI.DrawRect(new Rect(rect.xMax - half, rect.y, WallWidth, rect.height), Wall);
            }

            if (!Contains(room, cell.X, cell.Z + 1))
            {
                EditorGUI.DrawRect(new Rect(rect.x, rect.yMin - half, rect.width, WallWidth), Wall);
            }

            if (!Contains(room, cell.X, cell.Z - 1))
            {
                EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - half, rect.width, WallWidth), Wall);
            }
        }

        static bool Contains(InteriorRoom room, int x, int z) => Array.Exists(room.Cells, cell => cell.X == x && cell.Z == z);

        static void DrawDoor(Rect a, Rect b, Color color)
        {
            var length = a.width * DoorShare;
            var isSideways = Mathf.Approximately(a.y, b.y);
            var size = isSideways ? new Vector2(WallWidth + 1f, length) : new Vector2(length, WallWidth + 1f);
            EditorGUI.DrawRect(new Rect((a.center + b.center - size) / 2f, size), color);
        }

        void DrawShaft(InteriorDoor door, int floor, Func<InteriorCell, Rect> getRect)
        {
            if (door.CellA.Floor != floor && door.CellB.Floor != floor)
            {
                return;
            }

            // Las dos celdas están una encima de la otra: el sitio en la lámina es el mismo.
            var other = door.CellA.Floor == floor ? door.CellB : door.CellA;
            var rect = getRect(door.CellA);
            rect.xMin = rect.center.x;
            GUI.Label(rect, other.Floor > floor ? "↑" : "↓", roomLabel);
        }

        Color GetColor(int room) =>
            room == 0 ? Entrance : Color.Lerp(Near, Far, (float)map.Rooms[room].Distance / map.Rooms[map.TreasureRoom].Distance);
    }
}

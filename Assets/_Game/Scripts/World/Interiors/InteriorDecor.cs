using System;
using System.Collections.Generic;

namespace Submarine.World
{
    /// <summary>En el orden de la tabla de salas de <see cref="WorldInteriors"/>.</summary>
    public enum RoomKind
    {
        Entrance,
        Dormitory,
        Canteen,
        Laboratory,
        Store,
        Machines,
        Control
    }

    public enum InteriorPart
    {
        /// <summary>Pegado a una pared ciega.</summary>
        Wall,

        /// <summary>Donde se juntan su pared y la siguiente.</summary>
        Corner,
        Center,

        /// <summary>A caballo entre su celda y la vecina hacia la que mira.</summary>
        Big,

        /// <summary>Donde se juntan cuatro celdas: la suya, las de su giro y el siguiente, y la de enfrente.</summary>
        Dock,

        /// <summary>No es un mueble: cambia la pared.</summary>
        Window,
        Luggage,
        Treasure,
        Lamp,
        Marks
    }

    /// <summary>Una pieza en una celda. El giro va en cuartos de vuelta desde −Z: −X, +Z y +X.</summary>
    public readonly struct InteriorProp
    {
        public InteriorProp(InteriorCell cell, InteriorPart part, int turn, int variant = 0)
        {
            Cell = cell;
            Part = part;
            Turn = turn;
            Variant = variant;
        }

        public InteriorCell Cell { get; }
        public InteriorPart Part { get; }
        public int Turn { get; }

        /// <summary>Cuál de su lista. Al pasarse del final, vuelve a empezar.</summary>
        public int Variant { get; }
    }

    /// <summary>El vestido de una sala.</summary>
    public sealed class RoomDecor
    {
        public RoomDecor(RoomKind kind, int variant, int stage, InteriorProp[] props)
        {
            Kind = kind;
            Variant = variant;
            Stage = stage;
            Props = props;
        }

        public RoomKind Kind { get; }
        public int Variant { get; }

        /// <summary>Tercio de la distancia máxima: 0, cerca de la salida; 2, al fondo.</summary>
        public int Stage { get; }

        public InteriorProp[] Props { get; }
    }

    /// <summary>
    /// Decide qué es cada sala y qué lleva. Solo con enteros: la misma semilla da lo mismo en cualquier equipo.
    /// </summary>
    public static class InteriorDecor
    {
        public const int LastStage = 2;
        public const int VariantCount = 3;

        /// <summary>El de las rayas dobles, junto al tesoro.</summary>
        public const int DoubleMarks = 1;

        const int StageCount = 3;
        const int TurnCount = 4;
        const int UsualWeight = 3;
        const int RareWeight = 1;
        const int BigRoomFactor = 2;

        // Muebles de pared por celda, como mucho.
        const int MaxWallProps = 2;

        // Puertas a las que dos salas iguales no llevan la misma variante.
        const int VariantReach = 2;

        // Por giro: hacia dónde está la vecina.
        static readonly InteriorCell[] Steps =
        {
            new InteriorCell(0, -1, 0), new InteriorCell(-1, 0, 0), new InteriorCell(0, 1, 0), new InteriorCell(1, 0, 0)
        };

        static readonly InteriorCell Below = new InteriorCell(0, 0, -1), Above = new InteriorCell(0, 0, 1);

        // Los que se sortean. La entrada y las máquinas tienen su sitio fijo.
        static readonly RoomKind[] DrawnKinds =
        {
            RoomKind.Dormitory, RoomKind.Canteen, RoomKind.Laboratory, RoomKind.Store, RoomKind.Control
        };

        /// <returns>Uno por sala, en su orden.</returns>
        public static RoomDecor[] Create(int seed, InteriorMap map)
        {
            var random = new WorldRandom(seed);
            var kinds = ChooseKinds(random, map);
            var variants = ChooseVariants(random, map, kinds);
            var taken = new HashSet<(int, int, int)>();
            foreach (var room in map.Rooms)
            {
                foreach (var cell in room.Cells)
                {
                    taken.Add((cell.X, cell.Z, cell.Floor));
                }
            }

            var rooms = new RoomDecor[kinds.Length];
            for (var i = 0; i < rooms.Length; i++)
            {
                var stage = map.Rooms[i].Distance * StageCount / (map.Rooms[map.TreasureRoom].Distance + 1);
                rooms[i] = new RoomDecor(kinds[i], variants[i], stage, new Room(random, map, taken, i, kinds[i], variants[i], stage).ListProps());
            }

            return rooms;
        }

        static RoomKind[] ChooseKinds(WorldRandom random, InteriorMap map)
        {
            // Primero las fijas, para que las demás no las repitan al lado.
            var kinds = new RoomKind?[map.Rooms.Length];
            foreach (var door in map.Doors)
            {
                if (door.IsShaft)
                {
                    kinds[door.RoomA] = RoomKind.Machines;
                    kinds[door.RoomB] = RoomKind.Machines;
                }
            }

            kinds[0] = RoomKind.Entrance;
            if (map.HasTreasure)
            {
                kinds[map.TreasureRoom] ??= RoomKind.Dormitory;
            }

            for (var i = 0; i < kinds.Length; i++)
            {
                kinds[i] ??= DrawKind(random, map, i, kinds);
            }

            return Array.ConvertAll(kinds, kind => kind.Value);
        }

        static RoomKind DrawKind(WorldRandom random, InteriorMap map, int index, RoomKind?[] kinds)
        {
            var allowed = new List<RoomKind>(DrawnKinds);
            foreach (var door in map.Doors)
            {
                if (door.RoomA == index || door.RoomB == index)
                {
                    var neighbour = kinds[door.RoomA == index ? door.RoomB : door.RoomA];
                    allowed.RemoveAll(kind => kind == neighbour);
                }
            }

            if (allowed.Count == 0)
            {
                allowed.AddRange(DrawnKinds);
            }

            var isNear = 2 * map.Rooms[index].Distance <= map.Rooms[map.TreasureRoom].Distance;
            var isBig = map.Rooms[index].Cells.Length > 1;
            var weights = allowed.ConvertAll(kind => GetWeight(kind, isNear, isBig));
            var total = 0;
            weights.ForEach(weight => total += weight);
            var left = random.Next(total);
            var chosen = 0;
            while (left >= weights[chosen])
            {
                left -= weights[chosen++];
            }

            return allowed[chosen];
        }

        static int GetWeight(RoomKind kind, bool isNear, bool isBig)
        {
            var isUsualNear = kind == RoomKind.Dormitory || kind == RoomKind.Canteen;
            var isUsual = kind != RoomKind.Control && isUsualNear == isNear;
            var needsSpace = kind == RoomKind.Canteen || kind == RoomKind.Store || kind == RoomKind.Control;
            return (isUsual ? UsualWeight : RareWeight) * (needsSpace && isBig ? BigRoomFactor : 1);
        }

        // Entre las que no usa ninguna sala igual de alrededor. Si las usan todas, la que menos.
        static int[] ChooseVariants(WorldRandom random, InteriorMap map, RoomKind[] kinds)
        {
            var variants = new int[kinds.Length];
            for (var i = 0; i < variants.Length; i++)
            {
                var uses = new int[VariantCount];
                foreach (var other in ListNearRooms(map, i))
                {
                    // Las siguientes aún no la tienen.
                    if (other < i && kinds[other] == kinds[i])
                    {
                        uses[variants[other]]++;
                    }
                }

                var free = new List<int>();
                for (var variant = 0; variant < VariantCount; variant++)
                {
                    if (Array.TrueForAll(uses, count => uses[variant] <= count))
                    {
                        free.Add(variant);
                    }
                }

                variants[i] = free[(int)random.Next(free.Count)];
            }

            return variants;
        }

        static List<int> ListNearRooms(InteriorMap map, int index)
        {
            var found = new List<int> { index };
            var start = 0;
            for (var step = 0; step < VariantReach; step++)
            {
                var end = found.Count;
                for (; start < end; start++)
                {
                    foreach (var door in map.Doors)
                    {
                        var next = door.RoomA == found[start] ? door.RoomB : door.RoomB == found[start] ? door.RoomA : index;
                        if (!found.Contains(next))
                        {
                            found.Add(next);
                        }
                    }
                }
            }

            return found;
        }

        /// <summary>Los datos de la sala que se está vistiendo.</summary>
        sealed class Room
        {
            readonly List<InteriorProp> props = new List<InteriorProp>();
            readonly WorldRandom random;
            readonly InteriorMap map;
            readonly HashSet<(int, int, int)> taken;
            readonly InteriorCell[] cells;
            readonly RoomKind kind;
            readonly int variant;
            readonly int stage;
            readonly bool isTreasureRoom;

            // En las salas de dos celdas, el lado por el que se pasa junto al mueble grande: sin muebles de pared, que lo cerrarían.
            int clearTurn = -1;

            /// <param name="taken">Las celdas de toda la base. Solo para preguntar.</param>
            public Room(WorldRandom random, InteriorMap map, HashSet<(int, int, int)> taken, int index, RoomKind kind, int variant, int stage)
            {
                this.random = random;
                this.map = map;
                this.taken = taken;
                this.kind = kind;
                this.variant = variant;
                this.stage = stage;
                cells = map.Rooms[index].Cells;
                isTreasureRoom = map.HasTreasure && index == map.TreasureRoom;
            }

            public InteriorProp[] ListProps()
            {
                AddMiddles();
                AddCorners();
                AddWalls();
                if (stage < LastStage)
                {
                    // Con giro 0 se cruzaría con la escala.
                    props.Add(new InteriorProp(cells[0], InteriorPart.Lamp, random.Range(1, TurnCount - 1)));
                }

                return props.ToArray();
            }

            void AddMiddles()
            {
                // En las de dos celdas solo cabe el del tesoro.
                if (isTreasureRoom || cells.Length != 2)
                {
                    AddCenter(cells[0], isTreasureRoom ? InteriorPart.Treasure : InteriorPart.Center, variant);
                }

                if (cells.Length == 2)
                {
                    var turn = AddBig(0, 1, variant);
                    clearTurn = (turn + 1 + 2 * random.Range(0, 1)) % TurnCount;
                }
                else if (cells.Length == 4)
                {
                    AddCenter(cells[3], InteriorPart.Center, variant + 1);
                    if (kind == RoomKind.Store && variant == 0)
                    {
                        props.Add(new InteriorProp(cells[0], InteriorPart.Dock, FindCorners(cells[0], isWall: false)[0]));
                    }
                    else
                    {
                        AddBig(0, 1, 0);
                        AddBig(2, 3, 1);
                    }
                }
            }

            // Nunca donde se cambia de piso.
            void AddCenter(InteriorCell cell, InteriorPart part, int index)
            {
                if (kind != RoomKind.Machines && !HasDoor(cell, Below) && !HasDoor(cell, Above))
                {
                    // El de la entrada, al fondo: delante se aparece.
                    var turn = kind == RoomKind.Entrance ? 0 : random.Range(0, TurnCount - 1);
                    props.Add(new InteriorProp(cell, part, turn, index));
                }
            }

            // Devuelve su giro.
            int AddBig(int from, int to, int index)
            {
                var turn = Array.FindIndex(Steps, step => (cells[from] + step).IsSame(cells[to]));
                props.Add(new InteriorProp(cells[from], InteriorPart.Big, turn, index));
                return turn;
            }

            void AddCorners()
            {
                // El equipaje, en la primera esquina de una de cada dos salas cercanas.
                var hasLuggage = kind != RoomKind.Entrance && stage == 0 && random.Range(0, 1) == 0;
                foreach (var cell in cells)
                {
                    var corners = FindCorners(cell, isWall: true);
                    Shuffle(corners);
                    var count = cells.Length == 1 ? 2 : 1;
                    for (var i = 0; i < count; i++)
                    {
                        props.Add(new InteriorProp(cell, hasLuggage ? InteriorPart.Luggage : InteriorPart.Corner, corners[i], variant));
                        hasLuggage = false;
                    }
                }
            }

            void AddWalls()
            {
                // Ningunas cerca de la salida, unas por sala después y, al fondo, unas por celda.
                var marked = stage == 1 ? (int)random.Next(cells.Length) : -1;
                var needsWindow = kind == RoomKind.Entrance || kind == RoomKind.Control;
                for (var i = 0; i < cells.Length; i++)
                {
                    var hasMarks = stage == LastStage || i == marked;
                    var withDoor = FindWalls(cells[i], hasDoor: true);
                    var free = FindWalls(cells[i], hasDoor: false);
                    Shuffle(free);

                    // La primera que da fuera, antes que ningún mueble. En las demás salas, si sobra una.
                    var hasWindow = needsWindow && TryAddWindow(cells[i], free);
                    needsWindow = needsWindow && !hasWindow;

                    // Las rayas van en una pared con puerta o en una que quede libre.
                    var kept = hasMarks && withDoor.Count == 0 ? 1 : 0;
                    for (var k = 0; k < MaxWallProps && free.Count > kept; k++)
                    {
                        var choice = free.FindIndex(turn => turn != clearTurn);
                        if (choice < 0)
                        {
                            break;
                        }

                        props.Add(new InteriorProp(cells[i], InteriorPart.Wall, free[choice], variant + k));
                        free.RemoveAt(choice);
                    }

                    if (hasMarks)
                    {
                        withDoor.AddRange(free);
                        var turn = withDoor[(int)random.Next(withDoor.Count)];
                        props.Add(new InteriorProp(cells[i], InteriorPart.Marks, turn, isTreasureRoom ? DoubleMarks : 0));
                        free.Remove(turn);
                    }

                    if (!hasWindow)
                    {
                        TryAddWindow(cells[i], free);
                    }
                }
            }

            // Solo hacia fuera de la base. El acabado de los hangares no tiene.
            bool TryAddWindow(InteriorCell cell, List<int> free)
            {
                var index = kind == RoomKind.Store || kind == RoomKind.Machines ? -1 : free.FindIndex(turn => IsOutside(cell + Steps[turn]));
                if (index < 0)
                {
                    return false;
                }

                props.Add(new InteriorProp(cell, InteriorPart.Window, free[index]));
                free.RemoveAt(index);
                return true;
            }

            bool IsOutside(InteriorCell cell) => !taken.Contains((cell.X, cell.Z, cell.Floor));

            // Los giros en los que la sala se acaba. En la entrada no cuenta la de la salida.
            List<int> FindWalls(InteriorCell cell, bool hasDoor)
            {
                var walls = new List<int>();
                for (var turn = kind == RoomKind.Entrance ? 1 : 0; turn < TurnCount; turn++)
                {
                    if (IsWall(cell, turn) && HasDoor(cell, Steps[turn]) == hasDoor)
                    {
                        walls.Add(turn);
                    }
                }

                return walls;
            }

            // Los giros que, con el siguiente, hacen una esquina de paredes o, si no, de celdas de la sala.
            List<int> FindCorners(InteriorCell cell, bool isWall)
            {
                var corners = new List<int>();
                for (var turn = 0; turn < TurnCount; turn++)
                {
                    if (IsWall(cell, turn) == isWall && IsWall(cell, (turn + 1) % TurnCount) == isWall)
                    {
                        corners.Add(turn);
                    }
                }

                return corners;
            }

            bool IsWall(InteriorCell cell, int turn) => !Array.Exists(cells, other => other.IsSame(cell + Steps[turn]));

            bool HasDoor(InteriorCell cell, InteriorCell step) => Array.Exists(map.Doors, door => door.Joins(cell, cell + step));

            // Fisher-Yates.
            void Shuffle(List<int> list)
            {
                for (var i = list.Count - 1; i > 0; i--)
                {
                    var other = (int)random.Next(i + 1);
                    (list[i], list[other]) = (list[other], list[i]);
                }
            }
        }
    }
}

using System;
using System.Collections.Generic;

namespace Submarine.World
{
    /// <summary>En el orden de la tabla de muebles de <see cref="WorldInteriors"/>.</summary>
    public enum RoomKind
    {
        Entrance,
        Dormitory,
        Canteen,
        Laboratory,
        Store,
        Machines
    }

    public enum InteriorPart
    {
        Ceiling,
        Center,
        Side,
        Suitcases,
        Lamp,
        Marks
    }

    /// <summary>Una pieza en una celda. El giro va en cuartos de vuelta desde −Z: −X, +Z y +X.</summary>
    public readonly struct InteriorProp
    {
        public InteriorProp(InteriorCell cell, InteriorPart part, int turn)
        {
            Cell = cell;
            Part = part;
            Turn = turn;
        }

        public InteriorCell Cell { get; }
        public InteriorPart Part { get; }
        public int Turn { get; }
    }

    /// <summary>El vestido de una sala.</summary>
    public sealed class RoomDecor
    {
        public RoomDecor(RoomKind kind, int stage, InteriorProp[] props)
        {
            Kind = kind;
            Stage = stage;
            Props = props;
        }

        public RoomKind Kind { get; }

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

        const int StageCount = 3;
        const int TurnCount = 4;
        const int UsualWeight = 3;
        const int RareWeight = 1;
        const int BigRoomFactor = 2;

        // Por giro: hacia dónde está la vecina.
        static readonly InteriorCell[] Steps =
        {
            new InteriorCell(0, -1, 0), new InteriorCell(-1, 0, 0), new InteriorCell(0, 1, 0), new InteriorCell(1, 0, 0)
        };

        static readonly InteriorCell Below = new InteriorCell(0, 0, -1);

        // Los que se sortean. La entrada y las máquinas tienen su sitio fijo.
        static readonly RoomKind[] DrawnKinds = { RoomKind.Dormitory, RoomKind.Canteen, RoomKind.Laboratory, RoomKind.Store };

        /// <returns>Uno por sala, en su orden.</returns>
        public static RoomDecor[] Create(int seed, InteriorMap map)
        {
            var random = new WorldRandom(seed);
            var kinds = ChooseKinds(random, map);
            var rooms = new RoomDecor[kinds.Length];
            for (var i = 0; i < rooms.Length; i++)
            {
                var stage = map.Rooms[i].Distance * StageCount / (map.Rooms[map.TreasureRoom].Distance + 1);
                rooms[i] = new RoomDecor(kinds[i], stage, ListProps(random, map, i, kinds[i], stage));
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
            var needsSpace = kind == RoomKind.Canteen || kind == RoomKind.Store;
            return (isUsualNear == isNear ? UsualWeight : RareWeight) * (needsSpace && isBig ? BigRoomFactor : 1);
        }

        static InteriorProp[] ListProps(WorldRandom random, InteriorMap map, int index, RoomKind kind, int stage)
        {
            var props = new List<InteriorProp>();
            var room = map.Rooms[index];
            var isEntrance = kind == RoomKind.Entrance;

            // El mismo en toda la sala: las tuberías siguen de una celda a otra.
            var ceilingTurn = isEntrance ? 0 : random.Range(0, 1);
            var hasSuitcases = !isEntrance && stage == 0 && random.Range(0, 1) == 0;
            foreach (var cell in room.Cells)
            {
                if (!isEntrance)
                {
                    props.Add(new InteriorProp(cell, InteriorPart.Ceiling, ceilingTurn));
                }

                if (!HasDoor(map, cell, cell + Below))
                {
                    var turn = isEntrance ? 0 : random.Range(0, TurnCount - 1);
                    props.Add(new InteriorProp(cell, hasSuitcases ? InteriorPart.Suitcases : InteriorPart.Center, turn));
                    hasSuitcases = false;
                }

                // En la entrada, a los lados de la salida.
                var sides = isEntrance ? new List<int> { 0 } : ListSideTurns(map, room, cell, kind);
                if (sides.Count > 0)
                {
                    props.Add(new InteriorProp(cell, InteriorPart.Side, sides[(int)random.Next(sides.Count)]));
                }
            }

            if (stage < LastStage)
            {
                // En uno de los lados del techo que quedan libres.
                props.Add(new InteriorProp(room.Cells[0], InteriorPart.Lamp, ceilingTurn + 1));
            }

            AddMarks(props, random, room, stage, map.HasTreasure && index == map.TreasureRoom);
            return props.ToArray();
        }

        // Ninguna cerca de la salida, un grupo por sala después y, al fondo, uno por celda. Dos junto al tesoro.
        static void AddMarks(List<InteriorProp> props, WorldRandom random, InteriorRoom room, int stage, bool isTreasureRoom)
        {
            if (stage == 0)
            {
                return;
            }

            var cells = stage == LastStage ? room.Cells : new[] { room.Cells[random.Next(room.Cells.Length)] };
            foreach (var cell in cells)
            {
                var walls = ListWalls(room, cell);
                for (var left = isTreasureRoom ? 2 : 1; left > 0; left--)
                {
                    var chosen = (int)random.Next(walls.Count);
                    props.Add(new InteriorProp(cell, InteriorPart.Marks, walls[chosen]));
                    walls.RemoveAt(chosen);
                }
            }
        }

        static List<int> ListSideTurns(InteriorMap map, InteriorRoom room, InteriorCell cell, RoomKind kind)
        {
            var walls = ListWalls(room, cell);

            // La litera y el estante, en una pared sin puerta. Lo demás, en la esquina de una pared y la siguiente.
            return kind == RoomKind.Dormitory || kind == RoomKind.Store
                ? walls.FindAll(turn => !HasDoor(map, cell, cell + Steps[turn]))
                : walls.FindAll(turn => walls.Contains((turn + 1) % TurnCount));
        }

        // Los giros en los que la sala se acaba, con puerta o sin ella. En una sala de 2 × 2, dos seguidos.
        static List<int> ListWalls(InteriorRoom room, InteriorCell cell)
        {
            var walls = new List<int>();
            for (var turn = 0; turn < TurnCount; turn++)
            {
                var next = cell + Steps[turn];
                if (!Array.Exists(room.Cells, other => other.IsSame(next)))
                {
                    walls.Add(turn);
                }
            }

            return walls;
        }

        static bool HasDoor(InteriorMap map, InteriorCell cell, InteriorCell next) =>
            Array.Exists(map.Doors, door => door.Joins(cell, next));
    }
}

using System;
using System.Collections.Generic;

namespace Submarine.World
{
    /// <summary>
    /// Reparte las salas de una base: un camino principal que recorre los pisos, ramas, algún rodeo y el botín.
    /// Solo con enteros y listas: todos los equipos sacan el mismo interior de la misma semilla.
    /// </summary>
    public sealed class InteriorGenerator
    {
        const int MaxAttempts = 500;

        // Los que se admiten al alargar ramas antes de dar el intento por perdido.
        const int MaxFailedGrowths = 3000;

        // Las que caben en el suelo de una celda.
        const int MaxLootPerCell = 4;

        // Una puerta de más por cada tantas celdas, para que haya rodeos.
        const int CellsPerLoop = 25;

        // Hasta estos cubos por piso, todas las salas son de uno: con mayores no habría profundidad.
        const int SmallFloor = 5;

        const int Free = -1;
        const int Reserved = -2;

        static readonly InteriorCell[] Sides = { new(1, 0, 0), new(-1, 0, 0), new(0, 1, 0), new(0, -1, 0) };
        static readonly InteriorCell[] Forward = { new(1, 0, 0), new(0, 1, 0) };
        static readonly InteriorCell[] Up = { new(0, 0, 1) };

        static readonly InteriorCell[] Single = { new(0, 0, 0) };
        static readonly InteriorCell[] Square = { new(0, 0, 0), new(1, 0, 0), new(0, 1, 0), new(1, 1, 0) };

        // Repetida, sale más.
        static readonly InteriorCell[][] Shapes =
        {
            Single, Single, Single, Single, Single, Single,
            new InteriorCell[] { new(0, 0, 0), new(1, 0, 0) },
            new InteriorCell[] { new(0, 0, 0), new(0, 1, 0) },
            Square, Square
        };

        readonly InteriorSettings settings;
        readonly WorldRandom random;
        readonly int loot;
        readonly int floorCount;

        // 1 si los demás pisos van hacia arriba, −1 si van hacia abajo.
        readonly int floorStep;

        // Sala de cada celda, por piso, X y Z.
        readonly int[,,] roomAt;
        readonly int[] cellsOnFloor;
        readonly List<InteriorCell[]> rooms = new List<InteriorCell[]>();
        readonly List<InteriorDoor> doors = new List<InteriorDoor>();
        readonly List<List<int>> neighbours = new List<List<int>>();

        InteriorGenerator(InteriorSettings settings, WorldRandom random, int loot)
        {
            this.settings = settings;
            this.random = random;
            this.loot = loot;
            floorCount = random.Range(settings.Floors.x, settings.Floors.y);
            floorStep = random.Next(2) == 0 ? 1 : -1;
            cellsOnFloor = new int[floorCount];
            roomAt = new int[floorCount, settings.Side, settings.Side];
            for (var floor = 0; floor < floorCount; floor++)
            {
                for (var x = 0; x < settings.Side; x++)
                {
                    for (var z = 0; z < settings.Side; z++)
                    {
                        roomAt[floor, x, z] = Free;
                    }
                }
            }
        }

        /// <summary>El primer intento válido.</summary>
        /// <param name="loot">Ruedas que se reparten.</param>
        public static InteriorMap Create(int seed, InteriorSettings settings, int loot)
        {
            var random = new WorldRandom(seed);
            for (var attempt = 0; attempt < MaxAttempts; attempt++)
            {
                var map = new InteriorGenerator(settings, random, loot).TryBuild(attempt);
                if (map != null)
                {
                    return map;
                }
            }

            throw new InvalidOperationException($"La semilla {seed} no da ningún interior válido.");
        }

        InteriorMap TryBuild(int attempt)
        {
            var middle = settings.Side / 2;
            AddRoom(new[] { new InteriorCell(middle, middle, 0) });

            // Detrás de la entrada va la puerta de salida.
            roomAt[0, middle, middle - 1] = Reserved;
            if (!TryAddMainPath() || !TryAddBranches())
            {
                return null;
            }

            AddDoors(Forward, floorCount * settings.CubesPerFloor / CellsPerLoop);
            AddDoors(Up, settings.ExtraShafts);

            var distances = MeasureDistances();
            var farthest = FindFarthest(distances);
            if (distances[farthest] < settings.MinDepth || !TryShareLoot(distances, out var lootByRoom))
            {
                return null;
            }

            var result = new InteriorRoom[rooms.Count];
            for (var i = 0; i < result.Length; i++)
            {
                result[i] = new InteriorRoom(rooms[i], distances[i], lootByRoom[i]);
            }

            return new InteriorMap(result, doors.ToArray(), farthest, attempt);
        }

        // Con un solo hueco entre cada piso y el siguiente.
        bool TryAddMainPath()
        {
            var roomsPerFloor = (settings.MinDepth + floorCount - 1) / floorCount;
            for (var floor = 0; floor < floorCount; floor++)
            {
                if (floor > 0)
                {
                    AddShaft();
                }

                for (var i = 0; i < roomsPerFloor; i++)
                {
                    if (!TryGrow(rooms.Count - 1))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        void AddShaft()
        {
            var last = rooms.Count - 1;
            var from = rooms[last][(int)random.Next(rooms[last].Length)];
            var to = from + new InteriorCell(0, 0, floorStep);
            AddRoom(new[] { to });
            AddDoor(new InteriorDoor(last, last + 1, from, to));
        }

        // Llenan cada piso. Casi siempre siguen por donde iban.
        bool TryAddBranches()
        {
            var missing = CountMissingCells();
            var failures = 0;
            var room = PickRoom();
            while (missing > 0 && failures < MaxFailedGrowths)
            {
                if (TryGrow(room))
                {
                    var added = rooms.Count - 1;
                    missing -= rooms[added].Length;
                    room = random.Next(100) < settings.BranchChance ? added : PickRoom();
                }
                else
                {
                    failures++;
                    room = PickRoom();
                }
            }

            return missing == 0;
        }

        int CountMissingCells()
        {
            var missing = 0;
            foreach (var count in cellsOnFloor)
            {
                missing += settings.CubesPerFloor - count;
            }

            return missing;
        }

        int PickRoom() => (int)random.Next(rooms.Count);

        // Pone una sala nueva junto a otra, en su mismo piso.
        bool TryGrow(int room)
        {
            var missing = settings.CubesPerFloor - cellsOnFloor[Math.Abs(rooms[room][0].Floor)];
            if (missing <= 0)
            {
                return false;
            }

            var steps = new List<(InteriorCell From, InteriorCell To)>();
            foreach (var cell in rooms[room])
            {
                foreach (var side in Sides)
                {
                    steps.Add((cell, cell + side));
                }
            }

            Shuffle(steps);
            foreach (var (from, to) in steps)
            {
                var cells = PlaceShape(PickShape(missing), to);
                if (Array.TrueForAll(cells, IsFree))
                {
                    AddRoom(cells);
                    AddDoor(new InteriorDoor(room, rooms.Count - 1, from, to));
                    return true;
                }
            }

            return false;
        }

        InteriorCell[] PickShape(int missing)
        {
            if (settings.CubesPerFloor <= SmallFloor)
            {
                return Single;
            }

            var shape = Shapes[random.Next(Shapes.Length)];
            return shape.Length <= missing ? shape : Single;
        }

        // Con una de sus celdas, al azar, en la indicada.
        InteriorCell[] PlaceShape(InteriorCell[] shape, InteriorCell target)
        {
            var origin = target - shape[random.Next(shape.Length)];
            return Array.ConvertAll(shape, cell => origin + cell);
        }

        // Puertas de más entre salas vecinas, sin acercar la sala más lejana por debajo del mínimo.
        void AddDoors(InteriorCell[] directions, int count)
        {
            var candidates = ListPossibleDoors(directions);
            Shuffle(candidates);
            foreach (var door in candidates)
            {
                if (count <= 0)
                {
                    return;
                }

                if (neighbours[door.RoomA].Contains(door.RoomB))
                {
                    continue;
                }

                AddDoor(door);
                var distances = MeasureDistances();
                if (distances[FindFarthest(distances)] < settings.MinDepth)
                {
                    RemoveLastDoor();
                }
                else
                {
                    count--;
                }
            }
        }

        List<InteriorDoor> ListPossibleDoors(InteriorCell[] directions)
        {
            var found = new List<InteriorDoor>();
            for (var room = 0; room < rooms.Count; room++)
            {
                foreach (var cell in rooms[room])
                {
                    foreach (var direction in directions)
                    {
                        var next = cell + direction;
                        var other = GetRoom(next);
                        if (other >= 0 && other != room)
                        {
                            found.Add(new InteriorDoor(room, other, cell, next));
                        }
                    }
                }
            }

            return found;
        }

        int[] MeasureDistances()
        {
            var distances = new int[rooms.Count];
            Array.Fill(distances, -1);
            distances[0] = 0;
            var pending = new Queue<int>();
            pending.Enqueue(0);
            while (pending.Count > 0)
            {
                var room = pending.Dequeue();
                foreach (var next in neighbours[room])
                {
                    if (distances[next] < 0)
                    {
                        distances[next] = distances[room] + 1;
                        pending.Enqueue(next);
                    }
                }
            }

            return distances;
        }

        // En empate, la primera.
        static int FindFarthest(int[] distances)
        {
            var farthest = 0;
            for (var i = 1; i < distances.Length; i++)
            {
                if (distances[i] > distances[farthest])
                {
                    farthest = i;
                }
            }

            return farthest;
        }

        // Una rueda en cada sala sin salida y el resto al azar, más cuanto más lejos.
        bool TryShareLoot(int[] distances, out int[] lootByRoom)
        {
            lootByRoom = new int[rooms.Count];
            var left = loot;
            for (var room = 1; room < rooms.Count; room++)
            {
                if (neighbours[room].Count == 1)
                {
                    lootByRoom[room] = 1;
                    left--;
                }
            }

            for (; left > 0; left--)
            {
                var room = PickLootRoom(distances, lootByRoom);
                if (room < 0)
                {
                    return false;
                }

                lootByRoom[room]++;
            }

            return left == 0;
        }

        // El peso es el cuadrado de la distancia: la entrada no pesa nada. Sin sitio en ninguna, −1.
        int PickLootRoom(int[] distances, int[] lootByRoom)
        {
            var total = 0L;
            for (var room = 0; room < rooms.Count; room++)
            {
                total += GetWeight(room);
            }

            if (total == 0)
            {
                return -1;
            }

            var pick = random.Next(total);
            var chosen = 0;
            while (pick >= GetWeight(chosen))
            {
                pick -= GetWeight(chosen);
                chosen++;
            }

            return chosen;

            long GetWeight(int room) =>
                lootByRoom[room] < rooms[room].Length * MaxLootPerCell ? (long)distances[room] * distances[room] : 0;
        }

        void AddRoom(InteriorCell[] cells)
        {
            foreach (var cell in cells)
            {
                var floor = Math.Abs(cell.Floor);
                roomAt[floor, cell.X, cell.Z] = rooms.Count;
                cellsOnFloor[floor]++;
            }

            rooms.Add(cells);
            neighbours.Add(new List<int>());
        }

        void AddDoor(InteriorDoor door)
        {
            doors.Add(door);
            neighbours[door.RoomA].Add(door.RoomB);
            neighbours[door.RoomB].Add(door.RoomA);
        }

        void RemoveLastDoor()
        {
            var door = doors[doors.Count - 1];
            doors.RemoveAt(doors.Count - 1);
            neighbours[door.RoomA].Remove(door.RoomB);
            neighbours[door.RoomB].Remove(door.RoomA);
        }

        bool IsFree(InteriorCell cell) => GetRoom(cell) == Free;

        // Fuera de la cuadrícula o en un piso que no existe, como la reservada: no se puede usar.
        int GetRoom(InteriorCell cell)
        {
            var floor = cell.Floor * floorStep;
            var isInside = floor >= 0 && floor < floorCount
                && cell.X >= 0 && cell.X < settings.Side && cell.Z >= 0 && cell.Z < settings.Side;
            return isInside ? roomAt[floor, cell.X, cell.Z] : Reserved;
        }

        // Fisher-Yates.
        void Shuffle<T>(List<T> list)
        {
            for (var i = list.Count - 1; i > 0; i--)
            {
                var other = (int)random.Next(i + 1);
                (list[i], list[other]) = (list[other], list[i]);
            }
        }
    }
}

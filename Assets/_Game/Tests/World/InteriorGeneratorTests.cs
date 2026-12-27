using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using Submarine.World.Editor;

namespace Submarine.World.Tests
{
    /// <summary>Lo que promete el interior de una base, sea cual sea el algoritmo.</summary>
    public sealed class InteriorGeneratorTests
    {
        const int Small = 0;
        const int Medium = 1;
        const int Large = 2;

        const int SeedCount = 1000;
        const int MaxNormalAttempts = 20;
        const int MaxLootPerCell = 4;
        const double MaxMilliseconds = 10.0;
        const double MinFarLoot = 1.5;

        // Para no bloquear el Editor.
        const double TimeLimit = 20.0;

        Stopwatch watch;

        [SetUp]
        public void StartWatch() => watch = Stopwatch.StartNew();

        [TestCase(Small)]
        [TestCase(Medium)]
        [TestCase(Large)]
        public void EverySeedGivesAValidInterior(int type)
        {
            var maps = CreateAll(type, out var milliseconds);
            for (var i = 0; i < maps.Count; i++)
            {
                AssertIsValid(maps[i], type, i + 1);
                AssertIsInTime();
            }

            var attempts = maps.ConvertAll(map => map.Attempt + 1);
            TestContext.WriteLine($"Salas: {Describe(maps.ConvertAll(map => map.Rooms.Length))}. "
                + $"Sin salida: {Describe(maps.ConvertAll(map => CountDoors(map).Skip(1).Count(count => count == 1)))}. "
                + $"Profundidad: {Describe(maps.ConvertAll(map => map.Rooms[map.TreasureRoom].Distance))}. "
                + $"Huecos: {Describe(maps.ConvertAll(map => map.Doors.Count(door => door.IsShaft)))}. "
                + $"Intentos: {Describe(attempts)}, {attempts.Average():F2} de media. Por mapa: {milliseconds:F2} ms.");
            Assert.LessOrEqual(attempts.Max(), MaxNormalAttempts);
            Assert.Less(milliseconds, MaxMilliseconds);
        }

        [TestCase(Small)]
        [TestCase(Medium)]
        [TestCase(Large)]
        public void ThereIsMoreLootFarFromTheEntrance(int type)
        {
            var maps = CreateAll(type, out _);
            var all = CompareLoot(maps, 1);
            var connected = CompareLoot(maps, 2);
            TestContext.WriteLine($"Ruedas por sala, lejanas entre cercanas: {all:F2}. Solo salas con más de una puerta: {connected:F2}.");
            Assert.GreaterOrEqual(all, MinFarLoot);
            Assert.GreaterOrEqual(connected, MinFarLoot);
        }

        [Test]
        public void TheSameSeedGivesTheSameInteriorInAnyOrder()
        {
            var seeds = new[] { 1, -20, int.MaxValue };
            for (var type = Small; type <= Large; type++)
            {
                var hashes = Array.ConvertAll(seeds, seed => GetHash(InteriorPreview.Create(type, seed)));
                Assert.That(hashes, Is.Unique);
                for (var i = seeds.Length - 1; i >= 0; i--)
                {
                    Assert.AreEqual(hashes[i], GetHash(InteriorPreview.Create(type, seeds[i])));
                }
            }
        }

        // Sacados también con .NET fuera de Unity. Si cambian, cambian todos los interiores y dejan de valer los guardados.
        [TestCase(Small, 1, -1188899149)]
        [TestCase(Medium, 2, -1940145176)]
        [TestCase(Large, 3, -1356385813)]
        public void TheInteriorIsFixed(int type, int seed, int hash) =>
            Assert.AreEqual(hash, GetHash(InteriorPreview.Create(type, seed)));

        [Test]
        public void TooLittleLootForTheDeadEndsIsAnError() =>
            Assert.Throws<InvalidOperationException>(() => InteriorGenerator.Create(1, InteriorPreview.Types[Small].Settings, 0));

        void AssertIsInTime() => Assert.Less(watch.Elapsed.TotalSeconds, TimeLimit, "Demasiado lento");

        List<InteriorMap> CreateAll(int type, out double milliseconds)
        {
            var maps = new List<InteriorMap>();
            var start = watch.Elapsed;
            for (var seed = 1; seed <= SeedCount; seed++)
            {
                maps.Add(InteriorPreview.Create(type, seed));
                AssertIsInTime();
            }

            milliseconds = (watch.Elapsed - start).TotalMilliseconds / SeedCount;
            return maps;
        }

        static void AssertIsValid(InteriorMap map, int type, int seed)
        {
            var settings = InteriorPreview.Types[type].Settings;
            var message = $"{InteriorPreview.Types[type].Name}, semilla {seed}";
            var roomByCell = AssertCells(map, settings, message);
            AssertDoors(map, settings, roomByCell, message);
            AssertDistances(map, settings, message);
            AssertLoot(map, type, seed, message);
        }

        static Dictionary<(int X, int Z, int Floor), int> AssertCells(InteriorMap map, InteriorSettings settings, string message)
        {
            var roomByCell = new Dictionary<(int X, int Z, int Floor), int>();
            for (var i = 0; i < map.Rooms.Length; i++)
            {
                var cells = map.Rooms[i].Cells;
                foreach (var cell in cells)
                {
                    var isInside = cell.X >= 0 && cell.X < settings.Side && cell.Z >= 0 && cell.Z < settings.Side;
                    Assert.IsTrue(isInside, $"{message}: fuera de la cuadrícula");
                    Assert.IsTrue(roomByCell.TryAdd(Key(cell), i), $"{message}: celda repetida");
                }

                Assert.AreEqual(cells.Length, CountConnected(cells), $"{message}: sala partida");
            }

            var entrance = map.Rooms[0];
            Assert.AreEqual(1, entrance.Cells.Length, message);
            Assert.AreEqual(0, entrance.Cells[0].Floor, message);
            Assert.IsFalse(roomByCell.ContainsKey((entrance.Cells[0].X, entrance.Cells[0].Z - 1, 0)), $"{message}: salida tapada");

            var floors = roomByCell.Keys.GroupBy(cell => cell.Floor).ToDictionary(group => group.Key, group => group.Count());
            Assert.That(floors.Count, Is.InRange(settings.Floors.x, settings.Floors.y), message);
            Assert.AreEqual(floors.Count - 1, floors.Keys.Max() - floors.Keys.Min(), $"{message}: falta un piso");
            Assert.IsTrue(floors.Keys.Max() == 0 || floors.Keys.Min() == 0, $"{message}: la entrada queda en medio");
            Assert.That(floors.Values, Is.All.EqualTo(settings.CubesPerFloor), message);
            return roomByCell;
        }

        static void AssertDoors(InteriorMap map, InteriorSettings settings,
            Dictionary<(int X, int Z, int Floor), int> roomByCell, string message)
        {
            var pairs = new HashSet<(int, int)>();
            var shafts = new Dictionary<int, int>();
            foreach (var door in map.Doors)
            {
                Assert.AreNotEqual(door.RoomA, door.RoomB, message);
                Assert.AreEqual(door.RoomA, roomByCell[Key(door.CellA)], message);
                Assert.AreEqual(door.RoomB, roomByCell[Key(door.CellB)], message);
                Assert.IsTrue(AreNeighbours(door.CellA, door.CellB), message);
                Assert.IsTrue(pairs.Add((Math.Min(door.RoomA, door.RoomB), Math.Max(door.RoomA, door.RoomB))), $"{message}: puerta repetida");
                if (door.IsShaft)
                {
                    var lower = Math.Min(door.CellA.Floor, door.CellB.Floor);
                    shafts[lower] = shafts.TryGetValue(lower, out var count) ? count + 1 : 1;
                }
            }

            var floorCount = roomByCell.Count / settings.CubesPerFloor;
            Assert.AreEqual(floorCount - 1, shafts.Count, $"{message}: pisos sin unir");
            Assert.LessOrEqual(shafts.Values.Sum(), floorCount - 1 + settings.ExtraShafts, message);
        }

        static void AssertDistances(InteriorMap map, InteriorSettings settings, string message)
        {
            var distances = MeasureDistances(map);
            CollectionAssert.AreEqual(distances, map.Rooms.Select(room => room.Distance), message);
            Assert.GreaterOrEqual(distances.Min(), 0, $"{message}: sala sin acceso");
            Assert.GreaterOrEqual(distances.Max(), settings.MinDepth, message);
            Assert.AreEqual(Array.IndexOf(distances, distances.Max()), map.TreasureRoom, message);
        }

        static void AssertLoot(InteriorMap map, int type, int seed, string message)
        {
            var doors = CountDoors(map);
            Assert.AreEqual(0, map.Rooms[0].Loot, message);
            for (var i = 1; i < map.Rooms.Length; i++)
            {
                var room = map.Rooms[i];
                Assert.That(room.Loot, Is.InRange(doors[i] == 1 ? 1 : 0, room.Cells.Length * MaxLootPerCell), message);
            }

            var range = InteriorPreview.Types[type].Loot;
            Assert.AreEqual(range.x + seed % (range.y - range.x + 1), map.Rooms.Sum(room => room.Loot), message);
        }

        // Ruedas por sala de las lejanas entre las de las cercanas, en el conjunto de los mapas y sin la entrada.
        static double CompareLoot(List<InteriorMap> maps, int minDoors)
        {
            var loot = new double[2];
            var rooms = new double[2];
            foreach (var map in maps)
            {
                var doors = CountDoors(map);
                var depth = map.Rooms[map.TreasureRoom].Distance;
                for (var i = 1; i < map.Rooms.Length; i++)
                {
                    if (doors[i] >= minDoors)
                    {
                        var side = 2 * map.Rooms[i].Distance > depth ? 1 : 0;
                        loot[side] += map.Rooms[i].Loot;
                        rooms[side]++;
                    }
                }
            }

            return loot[1] / rooms[1] / (loot[0] / rooms[0]);
        }

        static int[] CountDoors(InteriorMap map)
        {
            var doors = new int[map.Rooms.Length];
            foreach (var door in map.Doors)
            {
                doors[door.RoomA]++;
                doors[door.RoomB]++;
            }

            return doors;
        }

        // Por pasadas y sin mirar cómo lo hace el generador.
        static int[] MeasureDistances(InteriorMap map)
        {
            var distances = new int[map.Rooms.Length];
            Array.Fill(distances, -1);
            distances[0] = 0;
            for (var depth = 0; Array.IndexOf(distances, depth) >= 0; depth++)
            {
                foreach (var door in map.Doors)
                {
                    if (distances[door.RoomA] == depth && distances[door.RoomB] < 0)
                    {
                        distances[door.RoomB] = depth + 1;
                    }
                    else if (distances[door.RoomB] == depth && distances[door.RoomA] < 0)
                    {
                        distances[door.RoomA] = depth + 1;
                    }
                }
            }

            return distances;
        }

        static int CountConnected(InteriorCell[] cells)
        {
            var reached = new List<InteriorCell> { cells[0] };
            for (var i = 0; i < reached.Count; i++)
            {
                reached.AddRange(cells.Where(cell => cell.Floor == reached[i].Floor
                    && AreNeighbours(cell, reached[i]) && !reached.Contains(cell)).ToArray());
            }

            return reached.Count;
        }

        static bool AreNeighbours(InteriorCell a, InteriorCell b) =>
            Math.Abs(a.X - b.X) + Math.Abs(a.Z - b.Z) + Math.Abs(a.Floor - b.Floor) == 1;

        static (int X, int Z, int Floor) Key(InteriorCell cell) => (cell.X, cell.Z, cell.Floor);

        static string Describe(List<int> values)
        {
            var sorted = values.OrderBy(value => value).ToArray();
            return $"{sorted[0]}/{sorted[sorted.Length / 2]}/{sorted[sorted.Length - 1]}";
        }

        static int GetHash(InteriorMap map)
        {
            var hash = map.TreasureRoom;
            foreach (var room in map.Rooms)
            {
                hash = WorldRandom.Hash(hash, room.Distance, room.Loot);
                foreach (var cell in room.Cells)
                {
                    hash = WorldRandom.Hash(hash, cell.X, cell.Z, cell.Floor);
                }
            }

            foreach (var door in map.Doors)
            {
                hash = WorldRandom.Hash(hash, door.RoomA, door.RoomB);
                hash = WorldRandom.Hash(hash, door.CellA.X, door.CellA.Z, door.CellA.Floor);
                hash = WorldRandom.Hash(hash, door.CellB.X, door.CellB.Z, door.CellB.Floor);
            }

            return hash;
        }
    }
}

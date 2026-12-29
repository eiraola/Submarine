using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace Submarine.World.Tests
{
    /// <summary>Qué es cada sala y qué lleva. Si cada mueble cabe en su zona, en InteriorKitTests.</summary>
    public sealed class InteriorDecorTests
    {
        const int SeedCount = 200;
        const int MaxPropsPerCell = 7;

        static readonly string[] Bases = { "Base pequeña", "Base mediana", "Base grande" };

        // En el orden de los giros.
        static readonly InteriorCell[] Steps =
        {
            new InteriorCell(0, -1, 0), new InteriorCell(-1, 0, 0), new InteriorCell(0, 1, 0), new InteriorCell(1, 0, 0)
        };

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void EveryRoomFollowsTheRules(int type)
        {
            var rooms = new int[Enum.GetValues(typeof(RoomKind)).Length];
            var most = 0;
            var repeated = 0;
            for (var seed = 1; seed <= SeedCount; seed++)
            {
                var map = Create(type, seed);
                Assert.AreEqual(map.Rooms.Length, map.Decor.Length);
                for (var i = 0; i < map.Rooms.Length; i++)
                {
                    var message = $"Semilla {seed}, sala {i}";
                    AssertKind(map, i, message);
                    AssertProps(map, i, message);
                    repeated += AssertVariant(map, i, message) ? 1 : 0;
                    rooms[(int)map.Decor[i].Kind]++;
                }

                most = Math.Max(most, map.Decor.Sum(decor => decor.Props.Length));
            }

            TestContext.WriteLine($"Salas por tipo: {string.Join(" ", rooms)}. Objetos en una base, como mucho: {most}. Variantes repetidas cerca: {repeated}.");
        }

        [Test]
        public void TheSameSeedGivesTheSameDecor()
        {
            for (var type = 0; type < Bases.Length; type++)
            {
                for (var seed = 1; seed <= 20; seed++)
                {
                    Assert.AreEqual(GetHash(Create(type, seed)), GetHash(Create(type, seed)), $"Tipo {type}, semilla {seed}");
                }
            }
        }

        // Si cambian sin querer, dos versiones con el mismo número verían muebles distintos.
        [TestCase(0, 1, -1396256948)]
        [TestCase(1, 2, -1595714807)]
        [TestCase(2, 3, 212067116)]
        public void TheDecorOfASeedDoesNotChange(int type, int seed, int expected) =>
            Assert.AreEqual(expected, GetHash(Create(type, seed)));

        static void AssertKind(InteriorMap map, int index, string message)
        {
            var kind = map.Decor[index].Kind;
            var hasShaft = Array.Exists(map.Doors, door => door.IsShaft && (door.RoomA == index || door.RoomB == index));
            if (index == 0)
            {
                Assert.AreEqual(RoomKind.Entrance, kind, message);
                return;
            }

            Assert.AreNotEqual(RoomKind.Entrance, kind, message);
            Assert.AreEqual(hasShaft, kind == RoomKind.Machines, message);
            if (hasShaft)
            {
                return;
            }

            if (map.HasTreasure && index == map.TreasureRoom)
            {
                Assert.AreEqual(RoomKind.Dormitory, kind, message);
                return;
            }

            var neighbours = map.Doors.Where(door => door.RoomA == index || door.RoomB == index)
                .Select(door => map.Decor[door.RoomA == index ? door.RoomB : door.RoomA].Kind).ToArray();
            if (neighbours.Contains(kind))
            {
                // Solo si no quedaba otro para esta sala o, si se sorteó antes, para la vecina.
                Assert.IsTrue(HasNoOtherKind(map, index) || map.Doors.Any(door => (door.RoomA == index || door.RoomB == index)
                    && map.Decor[door.RoomA].Kind == map.Decor[door.RoomB].Kind
                    && HasNoOtherKind(map, door.RoomA == index ? door.RoomB : door.RoomA)), $"{message}: repetida al lado");
            }
        }

        static bool HasNoOtherKind(InteriorMap map, int index) => map.Doors
            .Where(door => door.RoomA == index || door.RoomB == index)
            .Select(door => map.Decor[door.RoomA == index ? door.RoomB : door.RoomA].Kind)
            .Where(kind => kind != RoomKind.Entrance && kind != RoomKind.Machines).Distinct().Count() == 5;

        // La misma a una o dos puertas, solo si las tres estaban ya y es de las menos usadas. Devuelve si se repite.
        static bool AssertVariant(InteriorMap map, int index, string message)
        {
            var near = ListNeighbours(map, index);
            near = near.Concat(near.SelectMany(other => ListNeighbours(map, other))).Distinct().ToArray();
            var uses = new int[InteriorDecor.VariantCount];
            foreach (var other in near.Where(other => other < index && map.Decor[other].Kind == map.Decor[index].Kind))
            {
                uses[map.Decor[other].Variant]++;
            }

            Assert.AreEqual(uses.Min(), uses[map.Decor[index].Variant], $"{message}: variante repetida");
            return uses.Min() > 0;
        }

        static int[] ListNeighbours(InteriorMap map, int index) => map.Doors.Where(door => door.RoomA == index || door.RoomB == index)
            .Select(door => door.RoomA == index ? door.RoomB : door.RoomA).ToArray();

        static void AssertProps(InteriorMap map, int index, string message)
        {
            var room = map.Rooms[index];
            var decor = map.Decor[index];
            var isTreasure = map.HasTreasure && index == map.TreasureRoom;
            Assert.AreEqual(decor.Stage < 2 ? 1 : 0, Count(decor, InteriorPart.Lamp), message);
            Assert.LessOrEqual(Count(decor, InteriorPart.Luggage), index > 0 && decor.Stage == 0 ? 1 : 0, message);
            Assert.AreEqual(isTreasure && decor.Kind == RoomKind.Dormitory ? 1 : 0, Count(decor, InteriorPart.Treasure), message);
            Assert.AreEqual(decor.Stage == 0 ? 0 : decor.Stage == 1 ? 1 : room.Cells.Length, Count(decor, InteriorPart.Marks), message);
            Assert.IsTrue(decor.Props.All(prop => prop.Part != InteriorPart.Marks || prop.Variant == (isTreasure ? 1 : 0)), $"{message}: rayas dobles");
            Assert.AreEqual(room.Cells.Length + (room.Cells.Length == 1 ? 1 : 0),
                Count(decor, InteriorPart.Corner) + Count(decor, InteriorPart.Luggage), $"{message}: esquinas");
            foreach (var prop in decor.Props)
            {
                AssertPlace(map, room, decor.Kind, prop, message);
            }

            // Junto al mueble grande se pasa por un lado: sin nada en esa pared de las dos celdas.
            if (room.Cells.Length == 2)
            {
                var big = decor.Props.Single(prop => prop.Part == InteriorPart.Big).Turn;
                var used = decor.Props.Where(prop => prop.Part == InteriorPart.Wall).Select(prop => prop.Turn).ToArray();
                Assert.IsFalse(used.Contains((big + 1) % 4) && used.Contains((big + 3) % 4), $"{message}: sin paso entre celdas");
            }

            foreach (var cell in room.Cells)
            {
                var props = decor.Props.Where(prop => prop.Cell.IsSame(cell)).ToArray();
                Assert.LessOrEqual(props.Count(prop => prop.Part != InteriorPart.Window), MaxPropsPerCell, message);
                Assert.LessOrEqual(props.Count(prop => IsMiddle(prop.Part)), 1, $"{message}: dos en el centro");
                Assert.LessOrEqual(props.Count(prop => prop.Part == InteriorPart.Wall), 2, message);

                // Una sola cosa en cada pared y en cada esquina.
                var onWalls = props.Where(prop => IsOnWall(prop.Part)).Select(prop => prop.Turn).ToArray();
                Assert.AreEqual(onWalls.Length, onWalls.Distinct().Count(), $"{message}: dos en la misma pared");
                var corners = props.Where(prop => prop.Part == InteriorPart.Corner || prop.Part == InteriorPart.Luggage).Select(prop => prop.Turn).ToArray();
                Assert.AreEqual(corners.Length, corners.Distinct().Count(), $"{message}: dos en la misma esquina");
            }
        }

        static void AssertPlace(InteriorMap map, InteriorRoom room, RoomKind kind, InteriorProp prop, string message)
        {
            message = $"{message}, {prop.Part}";
            var cell = prop.Cell;
            var next = (prop.Turn + 1) % 4;
            var beside = cell + Steps[prop.Turn];
            Assert.IsTrue(room.Cells.Any(other => other.IsSame(cell)), message);
            switch (prop.Part)
            {
                case InteriorPart.Wall:
                case InteriorPart.Window:
                    Assert.IsTrue(IsWall(room, cell, prop.Turn) && !HasDoor(map, cell, Steps[prop.Turn]), $"{message}: tapa una puerta");
                    Assert.IsFalse(kind == RoomKind.Entrance && prop.Turn == 0, $"{message}: tapa la salida");
                    if (prop.Part == InteriorPart.Window)
                    {
                        Assert.IsFalse(map.Rooms.Any(other => other.Cells.Any(item => item.IsSame(beside))), $"{message}: no da fuera");
                        Assert.IsTrue(kind != RoomKind.Store && kind != RoomKind.Machines, $"{message}: el hangar no tiene");
                    }

                    break;
                case InteriorPart.Marks:
                    Assert.IsTrue(IsWall(room, cell, prop.Turn), message);
                    break;
                case InteriorPart.Corner:
                case InteriorPart.Luggage:
                    Assert.IsTrue(IsWall(room, cell, prop.Turn) && IsWall(room, cell, next), $"{message}: sin esquina");
                    break;
                case InteriorPart.Center:
                case InteriorPart.Treasure:
                    Assert.AreNotEqual(RoomKind.Machines, kind, message);
                    Assert.IsFalse(HasDoor(map, cell, new InteriorCell(0, 0, 1)) || HasDoor(map, cell, new InteriorCell(0, 0, -1)), $"{message}: en un hueco");
                    break;
                case InteriorPart.Big:
                    Assert.IsFalse(IsWall(room, cell, prop.Turn), $"{message}: en una pared");
                    break;
                case InteriorPart.Dock:
                    Assert.AreEqual(RoomKind.Store, kind, message);
                    Assert.IsFalse(IsWall(room, cell, prop.Turn) || IsWall(room, cell, next), $"{message}: en una pared");
                    break;
            }
        }

        static bool IsMiddle(InteriorPart part) => part == InteriorPart.Center || part == InteriorPart.Treasure;

        static bool IsOnWall(InteriorPart part) => part == InteriorPart.Wall || part == InteriorPart.Window || part == InteriorPart.Marks;

        static bool HasDoor(InteriorMap map, InteriorCell cell, InteriorCell step) => map.Doors.Any(door => door.Joins(cell, cell + step));

        static bool IsWall(InteriorRoom room, InteriorCell cell, int turn) => !room.Cells.Any(other => other.IsSame(cell + Steps[turn]));

        static int Count(RoomDecor decor, InteriorPart part) => decor.Props.Count(prop => prop.Part == part);

        static InteriorMap Create(int type, int seed)
        {
            var settings = AssetDatabase.LoadAssetAtPath<WorldSettings>("Assets/_Game/Settings/WorldSettings.asset");
            return Interior.CreateMap(seed, settings.Layers.SelectMany(layer => layer.Places).First(place => place.Name == Bases[type]), 0);
        }

        static int GetHash(InteriorMap map)
        {
            var hash = 0;
            foreach (var decor in map.Decor)
            {
                hash = WorldRandom.Hash(hash, (int)decor.Kind, decor.Stage, decor.Variant);
                foreach (var prop in decor.Props)
                {
                    hash = WorldRandom.Hash(hash, (int)prop.Part, prop.Turn, prop.Variant);
                    hash = WorldRandom.Hash(hash, prop.Cell.X, prop.Cell.Z, prop.Cell.Floor);
                }
            }

            return hash;
        }
    }
}

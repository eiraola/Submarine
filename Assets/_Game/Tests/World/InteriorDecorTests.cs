using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Submarine.World.Tests
{
    /// <summary>Qué es cada sala, qué lleva y si cada mueble cabe en su zona.</summary>
    public sealed class InteriorDecorTests
    {
        const int SeedCount = 200;
        const int MaxPropsPerCell = 5;
        const float HalfHeight = Interior.InnerSize / 2f;
        const float Tolerance = 0.005f;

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
            for (var seed = 1; seed <= SeedCount; seed++)
            {
                var map = Create(type, seed);
                Assert.AreEqual(map.Rooms.Length, map.Decor.Length);
                for (var i = 0; i < map.Rooms.Length; i++)
                {
                    var message = $"Semilla {seed}, sala {i}";
                    AssertKind(map, i, message);
                    AssertProps(map, i, message);
                    rooms[(int)map.Decor[i].Kind]++;
                }

                most = Math.Max(most, map.Decor.Sum(decor => decor.Props.Length));
            }

            TestContext.WriteLine($"Salas por tipo: {string.Join(" ", rooms)}. Objetos en una base, como mucho: {most}.");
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
        [TestCase(0, 1, 1273945180)]
        [TestCase(1, 2, -247958674)]
        [TestCase(2, 3, 1030809333)]
        public void TheDecorOfASeedDoesNotChange(int type, int seed, int expected) =>
            Assert.AreEqual(expected, GetHash(Create(type, seed)));

        // Vale también para un modelo que sustituya al provisional.
        [Test]
        public void EveryPieceFitsInItsPlace()
        {
            foreach (var kind in Enum.GetNames(typeof(RoomKind)))
            {
                var isEntrance = kind == nameof(RoomKind.Entrance);
                if (!isEntrance)
                {
                    AssertFits($"Prop{kind}Ceiling", IsInCeiling);
                }

                AssertFits($"Prop{kind}Center", point => IsInCenter(point) && (!isEntrance || point.z >= 0.4f - Tolerance));
                AssertFits($"Prop{kind}Side", point => isEntrance ? IsInCorner(new Vector3(-Mathf.Abs(point.x), point.y, point.z))
                    : kind == nameof(RoomKind.Dormitory) || kind == nameof(RoomKind.Store) ? IsOnWall(point) : IsInCorner(point));
            }

            AssertFits("PropLamp", IsInCeiling);
            AssertFits("PropMarks", IsFlat);
        }

        // La altura, desde el suelo.
        static bool IsInCeiling(Vector3 point) => IsBetween(point.y, 3.95f, Interior.InnerSize) && IsBetween(Mathf.Abs(point.z), 1.6f, 2.3f)
            && Mathf.Abs(point.x) <= Interior.CellSize / 2f + Tolerance;

        static bool IsInCenter(Vector3 point) =>
            IsBetween(point.y, 0f, 0.8f) && Mathf.Max(Mathf.Abs(point.x), Mathf.Abs(point.z)) <= 1.2f + Tolerance;

        static bool IsInCorner(Vector3 point) => IsBetween(point.y, 1.9f, Interior.InnerSize)
            && IsBetween(point.x, -HalfHeight, 0.7f - HalfHeight) && IsBetween(point.z, -HalfHeight, 0.7f - HalfHeight);

        static bool IsOnWall(Vector3 point) => IsBetween(point.y, 1.9f, Interior.InnerSize)
            && IsBetween(point.z, -HalfHeight, 0.7f - HalfHeight) && Mathf.Abs(point.x) <= HalfHeight + Tolerance;

        static bool IsFlat(Vector3 point) => IsBetween(point.y, 1.2f, 1.7f)
            && IsBetween(point.z, -HalfHeight, 0.05f - HalfHeight) && IsBetween(point.x, -2.3f, -1.6f);

        static bool IsBetween(float value, float min, float max) => value >= min - Tolerance && value <= max + Tolerance;

        // Los vértices de sus mallas y las esquinas de sus colisiones.
        static void AssertFits(string name, Func<Vector3, bool> isInside)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Interiors/{name}.prefab");
            Assert.IsNotNull(prefab, name);
            var points = new List<Vector3>();
            foreach (var filter in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                points.AddRange(filter.sharedMesh.vertices.Select(filter.transform.TransformPoint));
            }

            foreach (var collider in prefab.GetComponentsInChildren<Collider>(true))
            {
                Assert.IsInstanceOf<BoxCollider>(collider, $"{name}: solo cajas de colisión");
                Assert.AreEqual(LayerMask.NameToLayer("World"), collider.gameObject.layer, $"{name}: la colisión va en la capa World");
            }

            foreach (var box in prefab.GetComponentsInChildren<BoxCollider>(true))
            {
                for (var corner = 0; corner < 8; corner++)
                {
                    var side = new Vector3((corner & 1) - 0.5f, (corner >> 1 & 1) - 0.5f, (corner >> 2) - 0.5f);
                    points.Add(box.transform.TransformPoint(box.center + Vector3.Scale(box.size, side)));
                }
            }

            Assert.IsNotEmpty(points, name);
            foreach (var point in points)
            {
                var fromFloor = point + Vector3.up * HalfHeight;
                Assert.IsTrue(isInside(fromFloor), $"{name}: {fromFloor.ToString("F2")} queda fuera de su zona");
            }
        }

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
            .Where(kind => kind != RoomKind.Entrance && kind != RoomKind.Machines).Distinct().Count() == 4;

        static void AssertProps(InteriorMap map, int index, string message)
        {
            var room = map.Rooms[index];
            var decor = map.Decor[index];
            Assert.LessOrEqual(decor.Props.Length, MaxPropsPerCell * room.Cells.Length, message);
            Assert.AreEqual(decor.Stage < 2 ? 1 : 0, Count(decor, InteriorPart.Lamp), message);
            Assert.LessOrEqual(Count(decor, InteriorPart.Suitcases), index > 0 && decor.Stage == 0 ? 1 : 0, message);
            var perCell = map.HasTreasure && index == map.TreasureRoom ? 2 : 1;
            Assert.AreEqual(decor.Stage == 0 ? 0 : decor.Stage == 1 ? 1 : perCell * room.Cells.Length, Count(decor, InteriorPart.Marks), message);
            foreach (var cell in room.Cells)
            {
                var props = decor.Props.Where(prop => prop.Cell.IsSame(cell)).ToArray();
                Assert.LessOrEqual(props.Length, MaxPropsPerCell, message);
                Assert.AreEqual(index == 0 ? 0 : 1, props.Count(prop => prop.Part == InteriorPart.Ceiling), message);

                var hasHole = map.Doors.Any(door => door.Joins(cell, cell + new InteriorCell(0, 0, -1)));
                Assert.AreEqual(hasHole ? 0 : 1, props.Count(prop => prop.Part == InteriorPart.Center || prop.Part == InteriorPart.Suitcases), message);
                AssertSide(map, room, cell, decor.Kind, props.Where(prop => prop.Part == InteriorPart.Side).ToArray(), message);

                var marks = props.Where(prop => prop.Part == InteriorPart.Marks).Select(prop => prop.Turn).ToArray();
                Assert.AreEqual(marks.Length, marks.Distinct().Count(), $"{message}: rayas en la misma pared");
                Assert.IsTrue(marks.All(turn => IsWall(room, cell, turn)), $"{message}: rayas sin pared");
            }
        }

        static void AssertSide(InteriorMap map, InteriorRoom room, InteriorCell cell, RoomKind kind, InteriorProp[] sides, string message)
        {
            if (kind == RoomKind.Dormitory || kind == RoomKind.Store)
            {
                var blind = Enumerable.Range(0, 4)
                    .Where(turn => IsWall(room, cell, turn) && !map.Doors.Any(door => door.Joins(cell, cell + Steps[turn]))).ToArray();
                Assert.AreEqual(blind.Length > 0 ? 1 : 0, sides.Length, message);
                Assert.IsTrue(sides.All(side => blind.Contains(side.Turn)), $"{message}: tapa una puerta");
                return;
            }

            Assert.AreEqual(1, sides.Length, message);
            var turn = sides[0].Turn;
            Assert.IsTrue(kind == RoomKind.Entrance ? turn == 0 : IsWall(room, cell, turn) && IsWall(room, cell, (turn + 1) % 4), $"{message}: sin esquina");
        }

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
                hash = WorldRandom.Hash(hash, (int)decor.Kind, decor.Stage);
                foreach (var prop in decor.Props)
                {
                    hash = WorldRandom.Hash(hash, (int)prop.Part, prop.Turn);
                    hash = WorldRandom.Hash(hash, prop.Cell.X, prop.Cell.Z, prop.Cell.Floor);
                }
            }

            return hash;
        }
    }
}

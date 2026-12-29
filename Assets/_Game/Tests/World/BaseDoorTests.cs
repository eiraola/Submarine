using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Submarine.Loot;
using Submarine.Player;
using Submarine.World.Editor;
using UnityEditor;
using UnityEngine;

namespace Submarine.World.Tests
{
    /// <summary>El paso por la puerta de una base y lo que se suelta dentro.</summary>
    public sealed class BaseDoorTests
    {
        // Una puerta cualquiera, girada: con el frente hacia fuera.
        static readonly Pose Outside = new Pose(new Vector3(40f, -300f, -70f), Quaternion.Euler(0f, 130f, 0f));

        // Lejos del límite entre dentro y fuera.
        static readonly Vector3 Water = new Vector3(40f, -300f, -70f), Inside = new Vector3(1500f, -300f, 0f),
            Cabin = new Vector3(0f, 1000f, 0f);

        readonly List<GameObject> created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            created.ForEach(Object.DestroyImmediate);
            created.Clear();
        }

        // La mirada no cambia al cruzar.
        [Test]
        public void TheDoorIsBehindOnBothSides()
        {
            var interior = CreateInterior();
            var entering = Outside.rotation * Vector3.back;
            Assert.Greater(Vector3.Dot(entering, Outside.position - Passages.FeetAt(Outside, 1f)), 0f, "Antes de entrar");
            AssertBehind(interior.InsideDoor, true, Passages.FeetAt(interior.InsideDoor, 1.5f), entering);
            AssertBehind(Outside, false, Passages.FeetAt(Outside, 0.9f), interior.InsideDoor.rotation * Vector3.back);
        }

        [TestCase(0f, 0f, 1.5f, true, TestName = "Delante")]
        [TestCase(2.2f, 1f, 0.5f, true, TestName = "En la esquina de la entrada")]
        [TestCase(0f, 0f, -0.5f, false, TestName = "Detrás")]
        [TestCase(3.2f, 0f, 0.5f, false, TestName = "En la sala de al lado")]
        [TestCase(0f, -1.7f, 0.5f, false, TestName = "En la sala de abajo")]
        [TestCase(0f, 1.9f, 0.5f, false, TestName = "En la sala de arriba")]
        public void TheDoorIsUsedOnlyFromItsRoom(float right, float up, float forward, bool expected)
        {
            var eyes = Outside.position + Outside.rotation * new Vector3(right, up, forward);
            Assert.AreEqual(expected, Passages.IsInFrontOfBaseDoor(Outside, true, eyes));
        }

        // Fuera no hay techo: se entra también desde algo más arriba.
        [Test]
        public void TheOutsideDoorHasNoCeiling() =>
            Assert.IsTrue(Passages.IsInFrontOfBaseDoor(Outside, false, Outside.position + Outside.rotation * new Vector3(0f, 1.9f, 0.5f)));

        [Test]
        public void ThePositionFromBeforeTheDoorDoesNotCount()
        {
            // Nada más dar la orden, y con ella ya terminada si aún llega la de antes.
            Assert.IsTrue(PlayerAvatar.IsStale(Water, Inside, true));
            Assert.IsTrue(PlayerAvatar.IsStale(Water, Inside, false), "Al entrar");
            Assert.IsTrue(PlayerAvatar.IsStale(Inside, Water, false), "Al salir");
            Assert.IsTrue(PlayerAvatar.IsStale(Inside, Cabin, false), "Portal con gente dentro");
            Assert.IsFalse(PlayerAvatar.IsStale(Inside + Vector3.right, Inside, false));
            Assert.IsFalse(PlayerAvatar.IsStale(Water + Vector3.right, Water, false));
        }

        [Test]
        public void ProtectionIsNeverShortened()
        {
            var vitals = Create("Vitals").AddComponent<PlayerVitals>();
            Assert.IsFalse(vitals.IsProtected);
            vitals.Protect(2f);
            Assert.IsTrue(vitals.IsProtected);
            vitals.Protect(-1f);
            Assert.IsTrue(vitals.IsProtected);
        }

        // Con sus paredes y su repisa. Solo hay tres sitios: el cuarto repite el primero, pero nunca antes.
        [TestCase(true, TestName = "Cuatro entran a la vez")]
        [TestCase(false, TestName = "Cuatro salen a la vez")]
        public void WhoCrossesDoesNotAppearOnTopOfAnother(bool isEntering)
        {
            var interiors = CreateInteriors(out _);
            var passages = CreatePassages(interiors, out var crew);
            foreach (var interior in interiors.ByPlace)
            {
                if (interior == null)
                {
                    continue;
                }

                interiors.ShowRoomsNear(interior.InsideDoor.position);
                var spots = new List<Vector3>();
                for (var i = 0; i < 4; i++)
                {
                    var spot = passages.FindBaseSpot(interior, isEntering);
                    var shared = spots.FindAll(other => Vector3.Distance(other, spot) < 0.8f).Count;
                    Assert.AreEqual(i < 3 ? 0 : 1, shared, $"Jugador {i + 1}, base en z={interior.Pose.position.z}");
                    spots.Add(spot);
                    var avatar = Create($"Player {i + 1}").AddComponent<PlayerAvatar>();
                    Set(avatar, "vitals", avatar.gameObject.AddComponent<PlayerVitals>());
                    avatar.transform.position = spot;
                    crew.Register(avatar);
                }
            }
        }

        // Donde solo llega un cliente modificado.
        [Test]
        public void InsideButOutOfEveryBaseThereIsNoDoor()
        {
            var passages = CreatePassages(CreateInteriors(out _), out _);
            foreach (var z in new[] { -5000f, 5000f })
            {
                var position = new Vector3(1500f, -300f, z);
                Assert.IsFalse(passages.TryFindBaseDoor(position, out _));
                Assert.AreEqual(position, passages.FindOutside(position));
            }
        }

        // El tiburón ronda las puertas de las medianas y la grande, no las de las pequeñas.
        [Test]
        public void OnlyTheBasesWithTreasureAttractTheShark()
        {
            var interiors = CreateInteriors(out _);
            var passages = CreatePassages(interiors, out _);
            var index = 0;
            var found = 0;
            foreach (var layer in TestMaps.Get(1).Plan.Layers)
            {
                foreach (var type in layer.Settings.Places)
                {
                    var interior = interiors.ByPlace[index++];
                    if (interior != null)
                    {
                        var isAttracting = passages.IsInTreasureBase(interior.InsideDoor.position);
                        Assert.AreEqual(!type.Name.Contains("pequeña"), isAttracting, type.Name);
                        found += isAttracting ? 1 : 0;
                    }
                }
            }

            Assert.AreEqual(3, found);
            Assert.IsFalse(passages.IsInTreasureBase(new Vector3(1500f, -300f, 5000f)), "Fuera de toda base");
        }

        // Un ausente, pegado a cada pared de cada celda y sin nadie cerca: las salas se encienden justo antes de soltarlo.
        [Test]
        public void WhatAnAbsentPlayerDropsStaysInItsRoom()
        {
            var interiors = CreateInteriors(out var interior);
            var loot = Create("Loot").AddComponent<LootField>();
            var fields = new SerializedObject(loot);
            fields.FindProperty("obstacles").intValue = LayerMask.GetMask("World");
            fields.ApplyModifiedPropertiesWithoutUndo();
            var find = typeof(LootField).GetMethod("FindDropPoint", BindingFlags.NonPublic | BindingFlags.Instance);

            Assert.Greater(CountOutside(), 0, "Con las salas apagadas se saldría");
            Assert.AreEqual(0, CountOutside(interiors));

            int CountOutside(WorldInteriors shown = null)
            {
                var count = 0;
                foreach (var room in interior.Map.Rooms)
                {
                    foreach (var cell in room.Cells)
                    {
                        if (shown != null)
                        {
                            WorldInteriorsTests.FinishRooms(shown, new List<Vector3>());
                            shown.ShowRoomsNear(interior.ToWorld(interior.GetFloor(cell)));
                        }

                        foreach (var side in new[] { Vector3.left, Vector3.right, Vector3.back, Vector3.forward })
                        {
                            var isOpen = System.Array.Exists(interior.Map.Doors, door => door.Joins(cell, Next(cell, side)))
                                || System.Array.Exists(room.Cells, other => other.IsSame(Next(cell, side)));
                            var center = interior.GetFloor(cell) + side * (Interior.InnerSize / 2f - 0.45f) + Vector3.up * 0.8f;
                            for (var slot = 0; slot < Inventory.SlotCount && !isOpen; slot++)
                            {
                                var point = (Vector3)find.Invoke(loot, new object[] { interior.ToWorld(center), slot });
                                var local = Quaternion.Inverse(interior.Pose.rotation) * (point - interior.Pose.position);
                                count += Vector3.Dot(local - interior.GetFloor(cell), side) > Interior.InnerSize / 2f ? 1 : 0;
                            }
                        }
                    }
                }

                return count;
            }
        }

        static InteriorCell Next(InteriorCell cell, Vector3 side) => cell + new InteriorCell((int)side.x, (int)side.z, 0);

        static void AssertBehind(Pose door, bool isInside, Vector3 feet, Vector3 look)
        {
            var eyes = feet + Vector3.up * 1.6f;
            Assert.IsTrue(Passages.IsInFrontOfBaseDoor(door, isInside, eyes));
            Assert.Less(Vector3.Dot(look, (door.position - eyes).normalized), -0.9f);
        }

        Passages CreatePassages(WorldInteriors interiors, out Crew crew)
        {
            var root = Create("Crew");
            var map = root.AddComponent<WorldMap>();
            Set(map, "interiors", interiors);
            var match = root.AddComponent<MatchController>();
            Set(match, "map", map);
            crew = root.AddComponent<Crew>();
            Set(crew, "match", match);
            var passages = root.AddComponent<Passages>();
            Set(passages, "crew", crew);
            return passages;
        }

        static void Set(Object target, string field, Object value)
        {
            var fields = new SerializedObject(target);
            fields.FindProperty(field).objectReferenceValue = value;
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        Interior CreateInterior()
        {
            var door = Create("Door").transform;
            door.SetPositionAndRotation(Outside.position, Outside.rotation);
            var plan = TestMaps.Get(1).Plan;
            return new Interior(System.Array.Find(Interior.CreateMaps(plan), map => map != null), door, 0);
        }

        // En la escena abierta, lejos de todo: LootField mira la física de verdad, no la de una escena de prueba.
        WorldInteriors CreateInteriors(out Interior interior)
        {
            var plan = TestMaps.Get(1).Plan;
            var places = new List<Place>();
            var root = Create("Places").transform;
            foreach (var layer in plan.Layers)
            {
                for (var i = 0; i < layer.Places.Count; i++)
                {
                    places.Add(Place.Create(layer.PrefabOf(i), layer.Places[i], root));
                }
            }

            var interiors = Create("Interiors").AddComponent<WorldInteriors>();
            InteriorKitBuilder.Connect(interiors);
            interiors.Generate(plan, places);
            interior = System.Array.Find(new List<Interior>(interiors.ByPlace).ToArray(), item => item != null);
            return interiors;
        }

        GameObject Create(string name)
        {
            var item = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            created.Add(item);
            return item;
        }
    }
}

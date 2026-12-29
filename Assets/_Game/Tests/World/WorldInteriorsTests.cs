using System;
using System.Collections.Generic;
using NUnit.Framework;
using Submarine.Loot;
using Submarine.World.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace Submarine.World.Tests
{
    /// <summary>Los interiores ya montados, con sus colisiones. Cada caso, cinco semillas.</summary>
    public sealed class WorldInteriorsTests
    {
        const int SeedsPerCase = 5;
        const int InteriorCount = 5;

        // Lo que ocupa un nadador, de pie, con su margen.
        const float BodyRadius = 0.38f;
        const float BodyHeight = 1.8f;

        // Por el centro del paso, con algo más.
        const float CrossingRadius = 0.4f;

        // Lo libre alrededor del botín, 0,3 menos un roce: el anillo entre muebles es más estrecho que un nadador.
        const float LootRadius = 0.29f;

        static readonly InteriorCell[] Steps =
        {
            new InteriorCell(1, 0, 0), new InteriorCell(-1, 0, 0), new InteriorCell(0, 1, 0),
            new InteriorCell(0, -1, 0), new InteriorCell(0, 0, 1), new InteriorCell(0, 0, -1)
        };

        Scene scene;

        [SetUp]
        public void OpenScene() => scene = EditorSceneManager.NewPreviewScene();

        [TearDown]
        public void CloseScene() => EditorSceneManager.ClosePreviewScene(scene);

        [TestCase(1)]
        [TestCase(6)]
        [TestCase(11)]
        [TestCase(16)]
        [TestCase(21)]
        [TestCase(26)]
        [TestCase(31)]
        [TestCase(36)]
        [TestCase(41)]
        [TestCase(46)]
        public void TheRoomsAreClosedExceptAtTheirDoors(int firstSeed) => ForEachInterior(firstSeed, (interior, message) =>
        {
            HideProps(interior);
            foreach (var room in interior.Map.Rooms)
            {
                foreach (var cell in room.Cells)
                {
                    foreach (var step in Steps)
                    {
                        var next = cell + step;
                        var isOpen = Array.Exists(room.Cells, other => other.IsSame(next));
                        var hasHole = Array.Exists(interior.Map.Doors, door => door.Joins(cell, next));
                        AssertFace(interior, cell, step, isOpen, hasHole, message);
                    }
                }
            }
        });

        [TestCase(1)]
        [TestCase(6)]
        [TestCase(11)]
        [TestCase(16)]
        [TestCase(21)]
        [TestCase(26)]
        [TestCase(31)]
        [TestCase(36)]
        [TestCase(41)]
        [TestCase(46)]
        public void ASwimmerCrossesEveryDoorAndShaft(int firstSeed) => ForEachInterior(firstSeed, (interior, message) =>
        {
            var half = Vector3.up * (BodyHeight / 2f - CrossingRadius);
            foreach (var door in interior.Map.Doors)
            {
                // A la altura del centro de la puerta y de un anillo de botín al otro. En los dos sentidos:
                // una consulta no ve el lado de atrás de lo que ya toca.
                var a = interior.GetFloor(door.CellA) + Vector3.up * (Interior.DoorTop / 2f);
                var b = interior.GetFloor(door.CellB) + Vector3.up * (Interior.DoorTop / 2f);
                var inset = door.IsShaft ? Vector3.zero : (b - a).normalized * 1.65f;
                a = interior.ToWorld(a + inset);
                b = interior.ToWorld(b - inset);
                foreach (var (from, to) in new[] { (a, b), (b, a) })
                {
                    Assert.IsFalse(scene.GetPhysicsScene().CapsuleCast(from - half, from + half, CrossingRadius, (to - from).normalized,
                        out _, (to - from).magnitude), $"{message}: puerta de {door.RoomA} a {door.RoomB} tapada");
                }
            }
        });

        [TestCase(1)]
        [TestCase(6)]
        [TestCase(11)]
        [TestCase(16)]
        [TestCase(21)]
        [TestCase(26)]
        [TestCase(31)]
        [TestCase(36)]
        [TestCase(41)]
        [TestCase(46)]
        public void EveryLootPointIsFreeAndOnTheFloor(int firstSeed) => ForEachInterior(firstSeed, (interior, message) =>
        {
            foreach (var room in interior.Map.Rooms)
            {
                var points = interior.ListLootPoints(room);
                Assert.AreEqual(8 * room.Cells.Length, points.Count);
                foreach (var point in points)
                {
                    // Un poco por encima, para no tocar el suelo.
                    var bottom = point + Vector3.up * (LootRadius + 0.02f);
                    Assert.AreEqual(0, scene.GetPhysicsScene().OverlapCapsule(bottom, bottom + Vector3.up * (BodyHeight - 2f * LootRadius),
                        LootRadius, new Collider[1], Physics.AllLayers, QueryTriggerInteraction.Ignore), $"{message}: punto tapado");
                    Assert.IsTrue(scene.GetPhysicsScene().Raycast(point + Vector3.up * 0.1f, Vector3.down, 0.11f), $"{message}: punto en el aire");
                }
            }
        });

        [TestCase(1)]
        [TestCase(6)]
        [TestCase(11)]
        [TestCase(16)]
        [TestCase(21)]
        [TestCase(26)]
        [TestCase(31)]
        [TestCase(36)]
        [TestCase(41)]
        [TestCase(46)]
        public void TheGreenLeadsToTheEntranceByTheShortestWay(int firstSeed) => ForEachInterior(firstSeed, (interior, message) =>
        {
            var root = FindRoot(interior);
            var next = new int[interior.Map.Rooms.Length];
            for (var i = 0; i < next.Length; i++)
            {
                next[i] = FollowFrame(interior, root.GetChild(i), i, message);
            }

            for (var i = 1; i < next.Length; i++)
            {
                var room = i;
                for (var step = 0; step < interior.Map.Rooms[i].Distance; step++)
                {
                    Assert.AreNotEqual(0, room, $"{message}: demasiado corto");
                    room = next[room];
                }

                Assert.AreEqual(0, room, $"{message}: desde la sala {i} no se llega");
            }
        });

        [TestCase(1)]
        [TestCase(26)]
        public void TheLootOfABaseIsInItsRooms(int firstSeed)
        {
            var settings = LoadSettings();
            for (var seed = firstSeed; seed < firstSeed + 25; seed++)
            {
                var plan = WorldPlanner.Create(seed, settings);
                var types = ListTypes(settings);
                var interiors = WorldInteriors.PutInPlace(Interior.CreateMaps(plan), CreatePlaces(plan));
                for (var index = 0; index < interiors.Length; index++)
                {
                    var interior = interiors[index];
                    if (interior == null)
                    {
                        continue;
                    }

                    var loot = WorldMap.CreateInteriorLoot(new WorldRandom(seed), interior, types[index]);
                    var treasures = types[index].Loot.Count > LootSettings.Treasure ? 1 : 0;
                    var free = new HashSet<Vector3>();
                    for (var i = 0; i < interior.Map.Rooms.Length; i++)
                    {
                        var points = interior.ListLootPoints(interior.Map.Rooms[i]);
                        Assert.AreEqual(interior.Map.Rooms[i].Loot, CountAt(loot, points, LootSettings.Cog), $"Semilla {seed}, sala {i}");
                        Assert.AreEqual(i == interior.Map.TreasureRoom ? treasures : 0, CountAt(loot, points, LootSettings.Treasure),
                            $"Semilla {seed}, sala {i}: tesoro");
                        if (i == 0)
                        {
                            Assert.AreEqual(0, CountAt(loot, points, LootSettings.Cog + 1), $"Semilla {seed}: bombona en la entrada");
                        }
                    }

                    Assert.IsTrue(loot.TrueForAll(entry => free.Add(entry.Position)), $"Semilla {seed}: dos en el mismo sitio");
                }
            }
        }

        [Test]
        public void OnlyTheRoomsNearSomeoneAreShown()
        {
            var interiors = Build(1);

            // La grande: la única con más salas alrededor de las que caben en un fotograma.
            var interior = Array.Find(ToArray(interiors.ByPlace), item => item != null);
            foreach (var other in interiors.ByPlace)
            {
                if (other != null && other.Map.Rooms.Length > interior.Map.Rooms.Length)
                {
                    interior = other;
                }
            }

            var root = FindRoot(interior);
            Assert.AreEqual(0, CountShown(root), "Recién montado");

            var viewers = new List<Vector3> { GetCenter(interior, interior.Map.Rooms[0].Cells[0]) };
            interiors.UpdateRooms(viewers);
            AssertIsShownWithin(8f, "En el mismo fotograma");
            var shownAtOnce = CountShown(root);
            FinishRooms(interiors, viewers);
            Assert.Less(shownAtOnce, CountShown(root), "Alguna queda para los fotogramas siguientes");
            for (var i = 0; i < root.childCount; i++)
            {
                var distance = GetDistance(i);
                Assert.AreEqual(distance < 24f, root.GetChild(i).gameObject.activeSelf, $"Sala {i}, a {distance} m");
            }

            // Entre los 24 y los 30 m sigue como estaba.
            var shown = CountShown(root);
            viewers[0] += Vector3.up * 5f;
            FinishRooms(interiors, viewers);
            Assert.GreaterOrEqual(CountShown(root), shown);
            Assert.That(() => interiors.UpdateRooms(viewers), Is.Not.AllocatingGCMemory());

            viewers.Clear();
            FinishRooms(interiors, viewers);
            Assert.AreEqual(0, CountShown(root), "Sin nadie");
            interiors.ShowRoomsNear(interior.InsideDoor.position);
            Assert.Greater(CountShown(root), 0, "A petición");
            AssertIsShownWithin(5f, "A petición, desde la puerta");

            void AssertIsShownWithin(float reach, string message)
            {
                for (var i = 0; i < root.childCount; i++)
                {
                    Assert.IsTrue(GetDistance(i) >= reach || root.GetChild(i).gameObject.activeSelf, $"{message}: sala {i}");
                }
            }

            float GetDistance(int room)
            {
                var distance = float.MaxValue;
                foreach (var cell in interior.Map.Rooms[room].Cells)
                {
                    var box = new Bounds(interior.GetFloor(cell) + Vector3.up * (Interior.RoomHeight / 2f),
                        new Vector3(Interior.CellSize, Interior.CellHeight, Interior.CellSize));
                    distance = Mathf.Min(distance, Mathf.Sqrt(box.SqrDistance(Vector3.up * (Interior.RoomHeight / 2f))));
                }

                return distance;
            }
        }

        // Varios fotogramas seguidos, hasta que no queda ninguna por encender ni apagar.
        internal static void FinishRooms(WorldInteriors interiors, List<Vector3> viewers)
        {
            for (var i = 0; i < 300; i++)
            {
                interiors.UpdateRooms(viewers);
            }
        }

        [Test]
        public void TheDoorsAreAtTheSameHeightAndFaceOppositeWays()
        {
            var interiors = Build(1);
            var found = 0;
            foreach (var interior in interiors.ByPlace)
            {
                if (interior == null)
                {
                    continue;
                }

                var inside = interior.InsideDoor;
                Assert.AreEqual(interior.OutsideDoor.position.y, inside.position.y, 0.001f);
                Assert.Less(Vector3.Dot(interior.OutsideDoor.forward, inside.forward), -0.999f);
                Assert.IsTrue(WorldInteriors.IsInside(inside.position));
                Assert.IsFalse(WorldInteriors.IsInside(interior.OutsideDoor.position));
                Assert.AreSame(interior, interiors.Find(inside.position));
                found++;
            }

            Assert.AreEqual(InteriorCount, found);
        }

        [Test]
        public void TheCheckChangesIfADoorOrARoomMoves()
        {
            var prefab = Array.Find(ToArray(LoadSettings().Layers[0].Places), type => type.HasInterior).Prefabs[0];
            var place = Object.Instantiate(prefab);
            SceneManager.MoveGameObjectToScene(place.gameObject, scene);
            var cell = new InteriorCell(0, 0, 0);
            var next = new InteriorCell(1, 0, 0);
            var check = GetCheck(cell, next, 1);
            Assert.AreEqual(check, GetCheck(cell, next, 1));
            Assert.AreNotEqual(check, GetCheck(cell, new InteriorCell(0, 1, 0), 1), "Sala");
            Assert.AreNotEqual(check, GetCheck(cell, next, 2), "Botín");
            Assert.AreNotEqual(check, GetCheck(next, cell, 1), "Puerta");
            Assert.AreNotEqual(check, GetCheck(cell, next, 1, 1), "Giro de un mueble");
            Assert.AreNotEqual(check, GetCheck(cell, next, 1, 0, 1), "Variante de un mueble");

            place.Door.localPosition += Vector3.right * 0.01f;
            Assert.AreNotEqual(check, GetCheck(cell, next, 1), "Puerta de fuera");
            place.Door.localPosition -= Vector3.right * 0.01f;
            Assert.AreEqual(check, GetCheck(cell, next, 1));
            place.Door.localRotation = Quaternion.Euler(0f, 5f, 0f);
            Assert.AreNotEqual(check, GetCheck(cell, next, 1), "Frente");

            int GetCheck(InteriorCell a, InteriorCell b, int loot, int turn = 0, int variant = 0)
            {
                var rooms = new[] { new InteriorRoom(new[] { a }, 0, 0), new InteriorRoom(new[] { b }, 1, loot) };
                var table = new InteriorProp(cell, InteriorPart.Center, turn, variant);
                var map = new InteriorMap(rooms, new[] { new InteriorDoor(0, 1, a, b) }, 1, 0)
                {
                    Decor = new[] { new RoomDecor(RoomKind.Entrance, 0, 0, new[] { table }) }
                };
                return Interior.AddToCheck(1, map, place);
            }
        }

        // Los rayos chocarían con los muebles antes de llegar a la pared.
        void HideProps(Interior interior)
        {
            foreach (Transform room in FindRoot(interior))
            {
                foreach (Transform piece in room)
                {
                    if (!IsPanel(piece))
                    {
                        piece.gameObject.SetActive(false);
                    }
                }
            }

            Physics.SyncTransforms();
        }

        static bool IsPanel(Transform piece) => piece.name.StartsWith("Wall") || piece.name.StartsWith("Floor") || piece.name.StartsWith("Ceiling")
            || piece.name.StartsWith("ExitWall");

        // Rayos desde el centro de la celda, en rejilla y hasta los bordes de la cara.
        void AssertFace(Interior interior, InteriorCell cell, InteriorCell step, bool isOpen, bool hasHole, string message)
        {
            const int count = 9;
            var physics = scene.GetPhysicsScene();
            var center = GetCenter(interior, cell);
            var isShaft = step.Floor != 0;
            var direction = interior.Pose.rotation * new Vector3(step.X, step.Floor, step.Z);

            // El borde de la cara, sin tocar las contiguas, y a lo alto o a lo largo.
            var sideways = Vector3.Cross(interior.Pose.rotation * (isShaft ? Vector3.right : Vector3.up), direction);
            var other = interior.Pose.rotation * (isShaft ? Vector3.right : Vector3.up);
            var edge = isShaft ? 2.8f : 1.45f;
            for (var i = 0; i < count; i++)
            {
                for (var j = 0; j < count; j++)
                {
                    var u = Mathf.Lerp(-2.8f, 2.8f, i / (count - 1f));
                    var v = Mathf.Lerp(-edge, edge, j / (count - 1f));
                    var isInHole = hasHole && (isShaft ? Mathf.Max(Mathf.Abs(u), Mathf.Abs(v)) < Interior.ShaftSize / 2f
                        : Mathf.Abs(u) < Interior.DoorWidth / 2f && v < Interior.DoorTop - Interior.RoomHeight / 2f);
                    var reach = isShaft ? Interior.CellHeight / 2f + 0.05f : Interior.CellSize / 2f;
                    var isHit = physics.Raycast(center + sideways * u + other * v, direction, reach);
                    if (isHit != (!isOpen && !isInHole))
                    {
                        Assert.Fail($"{message}: celda {cell.X},{cell.Z},{cell.Floor}, hacia {step.X},{step.Z},{step.Floor}, en {u:F2};{v:F2}");
                    }
                }
            }
        }

        // La sala a la que lleva el único marco verde de una sala. En la entrada no hay.
        static int FollowFrame(Interior interior, Transform view, int index, string message)
        {
            Transform frame = null;
            foreach (Transform piece in view)
            {
                if (piece.name.StartsWith("ExitFrame"))
                {
                    Assert.IsNull(frame, $"{message}: dos marcos en la sala {index}");
                    frame = piece;
                }
            }

            Assert.AreEqual(index == 0, frame == null, $"{message}: marco de la sala {index}");
            if (frame == null)
            {
                return 0;
            }

            var step = frame.name.StartsWith("ExitFrameFloor") ? Vector3.down * Interior.CellHeight
                : frame.name.StartsWith("ExitFrameCeiling") ? Vector3.up * Interior.CellHeight
                : frame.localRotation * Vector3.back * Interior.CellSize;
            return Array.FindIndex(interior.Map.Rooms, room => Array.Exists(room.Cells,
                cell => (interior.GetFloor(cell) - frame.localPosition - step).magnitude < 0.1f));
        }

        void ForEachInterior(int firstSeed, Action<Interior, string> check)
        {
            for (var seed = firstSeed; seed < firstSeed + SeedsPerCase; seed++)
            {
                var interiors = Build(seed);
                foreach (var interior in interiors.ByPlace)
                {
                    if (interior == null)
                    {
                        continue;
                    }

                    foreach (Transform room in FindRoot(interior))
                    {
                        room.gameObject.SetActive(true);
                    }

                    Physics.SyncTransforms();
                    check(interior, $"Semilla {seed}, interior en z={interior.Pose.position.z}");
                }

                Object.DestroyImmediate(interiors.gameObject);
            }
        }

        WorldInteriors Build(int seed)
        {
            var plan = WorldPlanner.Create(seed, LoadSettings());
            var interiors = new GameObject("Interiors").AddComponent<WorldInteriors>();
            SceneManager.MoveGameObjectToScene(interiors.gameObject, scene);
            InteriorKitBuilder.Connect(interiors);
            interiors.Generate(plan, CreatePlaces(plan));
            return interiors;
        }

        List<Place> CreatePlaces(WorldPlan plan)
        {
            var root = new GameObject("Places").transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, scene);
            var places = new List<Place>();
            foreach (var layer in plan.Layers)
            {
                for (var i = 0; i < layer.Places.Count; i++)
                {
                    places.Add(Place.Create(layer.PrefabOf(i), layer.Places[i], root));
                }
            }

            return places;
        }

        Transform FindRoot(Interior interior)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (Transform child in root.transform)
                {
                    if (child.name == "Interior" && (child.position - interior.Pose.position).magnitude < 0.01f)
                    {
                        return child;
                    }
                }
            }

            throw new InvalidOperationException("Interior sin montar");
        }

        static Vector3 GetCenter(Interior interior, InteriorCell cell) =>
            interior.ToWorld(interior.GetFloor(cell) + Vector3.up * (Interior.RoomHeight / 2f));

        static int CountAt(List<LootEntry> loot, List<Vector3> points, int item) => loot.FindAll(entry => entry.Stack.Item == item
            && points.Exists(point => (point + Vector3.up * Place.GetLootHeight(item) - entry.Position).magnitude < 0.01f)).Count;

        static int CountShown(Transform root)
        {
            var count = 0;
            foreach (Transform room in root)
            {
                count += room.gameObject.activeSelf ? 1 : 0;
            }

            return count;
        }

        static List<WorldPlaceSettings> ListTypes(WorldSettings settings)
        {
            var types = new List<WorldPlaceSettings>();
            foreach (var layer in settings.Layers)
            {
                types.AddRange(layer.Places);
            }

            return types;
        }

        static T[] ToArray<T>(IReadOnlyList<T> items) => new List<T>(items).ToArray();

        static WorldSettings LoadSettings() =>
            AssetDatabase.LoadAssetAtPath<WorldSettings>("Assets/_Game/Settings/WorldSettings.asset");
    }
}

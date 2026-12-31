using System.Reflection;
using NUnit.Framework;
using Submarine.Fauna;
using Submarine.World;
using Unity.Collections.LowLevel.Unsafe;
using UnityEditor;
using UnityEngine;

namespace Submarine.Piloting.Tests
{
    public sealed class FaunaTests
    {
        // Metros, del centro del atún al extremo de su cola. Medido en el modelo.
        const float TunaReach = 1.34f;

        static FishBehavior LoadTuna() => AssetDatabase.LoadAssetAtPath<FishBehavior>("Assets/_Game/Settings/TunaBehavior.asset");

        static FaunaSettings Load() => AssetDatabase.LoadAssetAtPath<FaunaSettings>("Assets/_Game/Settings/FaunaSettings.asset");

        static FishEntry CreateLeg(double start, Vector3 from, Vector3 to) => new FishEntry
        {
            StartTime = start,
            TargetId = Seat.Nobody,
            From = from,
            To = to,
            Duration = 4f,
            Id = 7,
            State = FishState.Swim
        };

        static void AssertNear(Vector3 expected, Vector3 actual) => Assert.Less(Vector3.Distance(expected, actual), 0.001f, actual.ToString("F4"));

        // Fila

        [Test]
        public void EntryTakesFiftySixBytes() => Assert.AreEqual(56, UnsafeUtility.SizeOf<FishEntry>());

        // Netcode no envía un cambio que Equals no vea.
        [Test]
        public void EqualsSeesEveryField()
        {
            Assert.AreEqual(10, typeof(FishEntry).GetFields(BindingFlags.Public | BindingFlags.Instance).Length);
            AssertDiffers(nameof(FishEntry.StartTime), 1.5);
            AssertDiffers(nameof(FishEntry.TargetId), 2ul);
            AssertDiffers(nameof(FishEntry.From), Vector3.one);
            AssertDiffers(nameof(FishEntry.To), Vector3.one);
            AssertDiffers(nameof(FishEntry.Duration), 5f);
            AssertDiffers(nameof(FishEntry.Id), (ushort)8);
            AssertDiffers(nameof(FishEntry.State), FishState.Charge);
            AssertDiffers(nameof(FishEntry.Charge), (byte)1);
            AssertDiffers(nameof(FishEntry.Species), FaunaField.Shark);
            AssertDiffers(nameof(FishEntry.Gone), (byte)1);
        }

        static void AssertDiffers(string field, object value)
        {
            object changed = CreateLeg(0, Vector3.zero, Vector3.zero);
            typeof(FishEntry).GetField(field).SetValue(changed, value);
            Assert.IsFalse(CreateLeg(0, Vector3.zero, Vector3.zero).Equals((FishEntry)changed), field);
        }

        [TestCase(99, 0f)]
        [TestCase(100, 0f)]
        [TestCase(101, 2f)]
        [TestCase(103, 6f)]
        [TestCase(104, 8f)]
        [TestCase(500, 8f)]
        public void StaysInsideItsLeg(double time, float x)
        {
            AssertNear(new Vector3(x, -50f, 0f), CreateLeg(100, new Vector3(0f, -50f, 0f), new Vector3(8f, -50f, 0f)).PositionAt(time));
        }

        // Sin IA, un grupo aparece así.
        [TestCase(99)]
        [TestCase(100)]
        [TestCase(101)]
        public void StaysStillWithoutDuration(double time)
        {
            var leg = CreateLeg(100, Vector3.one, Vector3.one);
            leg.Duration = 0f;
            AssertNear(Vector3.one, leg.PositionAt(time));
        }

        // Curvas

        [TestCase(0f, 4)]
        [TestCase(10f, 4)]
        [TestCase(17f, 4)]
        [TestCase(18f, 5)]
        [TestCase(50f, 7)]
        [TestCase(100f, 10)]
        [TestCase(250f, 10)]
        [TestCase(300f, 10)]
        [TestCase(327f, 10)]
        [TestCase(328f, 9)]
        [TestCase(450f, 7)]
        [TestCase(492f, 7)]
        [TestCase(493f, 6)]
        [TestCase(499.9f, 6)]
        [TestCase(500f, 4)]
        [TestCase(749f, 4)]
        [TestCase(751f, 3)]
        [TestCase(1000f, 3)]
        [TestCase(1249f, 3)]
        [TestCase(1251f, 2)]
        [TestCase(1499f, 2)]
        [TestCase(1500f, 2)]
        [TestCase(3500f, 2)]
        [TestCase(5500f, 2)]
        public void CountsShoalsByDepth(float depth, int shoals)
        {
            Assert.AreEqual(shoals, FaunaRules.CountAt(LayerAt(depth).ShoalPoints, depth));
        }

        [Test]
        public void EachTrenchHasFishDownToItsFloor()
        {
            var world = AssetDatabase.LoadAssetAtPath<WorldSettings>("Assets/_Game/Settings/WorldSettings.asset");
            var layers = Load().Layers;
            Assert.AreEqual(world.Layers.Count, layers.Count);
            for (var i = 0; i < layers.Count; i++)
            {
                Assert.AreEqual(world.GetSurface(i) - world.Layers[i].Floor, layers[i].MaxDepth);
            }
        }

        // La de la fosa que tiene esa profundidad.
        static FaunaLayer LayerAt(float depth) => Load().Layers[depth < 500f ? 0 : depth < 1500f ? 1 : depth < 3500f ? 2 : 3];

        // Formación

        [Test]
        public void ShoalFitsInItsRadiusWithRoomBetweenFish()
        {
            var tuna = LoadTuna();
            for (ushort id = 1; id <= 40; id++)
            {
                for (var time = 0f; time < tuna.SwayTime; time += 0.5f)
                {
                    for (var i = 0; i < tuna.GroupSize; i++)
                    {
                        var offset = FaunaRules.FormationOffset(id, i, 5000d + time, tuna);
                        Assert.LessOrEqual(offset.magnitude + TunaReach, tuna.Radius);
                        for (var other = 0; other < i; other++)
                        {
                            Assert.Greater(Vector3.Distance(offset, FaunaRules.FormationOffset(id, other, 5000d + time, tuna)), 2f);
                        }
                    }
                }
            }
        }

        [TestCase(0f, 0, 0f)]
        [TestCase(99f, 0, 0f)]
        [TestCase(100f, 1, 90f)]
        [TestCase(299f, 1, 90f)]
        [TestCase(300f, 1, 60f)]
        [TestCase(420f, 2, 45f)]
        [TestCase(499.9f, 2, 45f)]
        [TestCase(500f, 1, 60f)]
        [TestCase(832f, 1, 60f)]
        [TestCase(833f, 2, 45f)]
        [TestCase(1167f, 3, 30f)]
        [TestCase(1500f, 3, 30f)]
        [TestCase(5500f, 3, 30f)]
        public void SharksComeByDepth(float depth, int max, float wait)
        {
            var tier = FaunaRules.TierAt(LayerAt(depth).SharkTiers, depth);
            Assert.AreEqual(max, tier.Max);
            Assert.AreEqual(wait, tier.Wait);
        }

        // Esperas de los tiburones

        static bool Step(SharkWaits waits, float wait, double now)
        {
            var isDue = waits.Count(1, wait, now);
            waits.EndStep();
            return isDue;
        }

        [Test]
        public void SharkComesAfterTheWholeWait()
        {
            var waits = new SharkWaits();
            Assert.IsFalse(Step(waits, 90f, 1000));
            Assert.IsFalse(Step(waits, 90f, 1089.9));
            Assert.IsTrue(Step(waits, 90f, 1090));
        }

        [Test]
        public void ShorterWaitReplacesTheLongerOne()
        {
            var waits = new SharkWaits();
            Step(waits, 90f, 1000);
            Step(waits, 60f, 1010);
            Assert.AreEqual(60d, waits.LeftFor(1, 1010));

            // Ya le quedaba menos: no cambia. Subir tampoco la alarga.
            Step(waits, 45f, 1050);
            Assert.AreEqual(20d, waits.LeftFor(1, 1050));
            Step(waits, 90f, 1060);
            Assert.AreEqual(10d, waits.LeftFor(1, 1060));
        }

        [Test]
        public void WaitStartsAgainAfterASharkOrAfterLeaving()
        {
            var waits = new SharkWaits();
            Step(waits, 90f, 1000);
            waits.Restart(1);
            Step(waits, 90f, 1080);
            Assert.AreEqual(90d, waits.LeftFor(1, 1080));

            // Un paso sin contarlo: tiene los suyos, ha salido del agua o ha muerto.
            waits.EndStep();
            Assert.IsNull(waits.LeftFor(1, 1100));
            Assert.IsFalse(Step(waits, 90f, 1200));
        }

        [Test]
        public void EachPlayerWaitsOnTheirOwn()
        {
            var waits = new SharkWaits();
            waits.Count(1, 90f, 1000);
            waits.EndStep();
            waits.Count(1, 90f, 1050);
            waits.Count(2, 90f, 1050);
            waits.EndStep();
            waits.Delay(1, 1052);
            Assert.AreEqual(2d, waits.LeftFor(1, 1050));
            Assert.AreEqual(90d, waits.LeftFor(2, 1050));
        }

        // Dibujo

        // La niebla mide hacia delante: en una esquina, el fondo es menor que la distancia.
        /// <param name="fromDrawDepth">Metros de fondo, contados desde el límite hacia delante.</param>
        [TestCase(0f, -0.1f, true)]
        [TestCase(0f, 0.1f, false)]
        [TestCase(45f, -0.1f, true)]
        [TestCase(45f, 0.1f, false)]
        public void FishIsVisibleByCameraDepth(float side, float fromDrawDepth, bool expected)
        {
            AssertVisible(side, Load().DrawDepth + fromDrawDepth, expected);
        }

        [TestCase(-1.2f, true)]
        [TestCase(-1.3f, false)]
        public void FishBesideTheCameraIsVisibleUpToItsNose(float depth, bool expected)
        {
            AssertVisible(5f, depth, expected);
        }

        /// <param name="fromDrawDistance">Metros de distancia, contados desde el límite a la cámara.</param>
        [TestCase(-1f, true)]
        [TestCase(1f, false)]
        public void FishInTheCornerIsVisibleByDistance(float fromDrawDistance, bool expected)
        {
            var settings = Load();
            var depth = settings.DrawDepth - 0.1f;
            var distance = settings.DrawDistance + fromDrawDistance;
            AssertVisible(Mathf.Sqrt(distance * distance - depth * depth), depth, expected);
        }

        static void AssertVisible(float side, float depth, bool expected)
        {
            var camera = Quaternion.Euler(20f, 70f, 0f);
            Assert.AreEqual(expected, FaunaRules.IsVisible(camera * new Vector3(side, 0f, depth), camera * Vector3.forward, Load(), LoadTuna()));
        }

        // Ni el pez más alejado de un grupo devuelto podría verse.
        [Test]
        public void VisibleFishAreNeverGivenBack()
        {
            var settings = Load();
            var tuna = LoadTuna();
            Assert.IsTrue(FaunaRules.NeedsViews(false, settings.DrawDistance + tuna.Radius, settings, tuna));
        }

        // El aviso sale del tiburón dibujado: si se oye, no ha vuelto al pool.
        [Test]
        public void SharkIsHeardOnlyWhileOutOfThePool()
        {
            var voice = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Shark.prefab").GetComponent<AudioSource>();
            Assert.AreEqual(40f, voice.maxDistance);
            Assert.AreEqual(AudioRolloffMode.Linear, voice.rolloffMode);
            Assert.Less(voice.maxDistance, Load().DrawDistance);
        }

        /// <param name="fromDrawDistance">Metros del centro del grupo, contados desde el límite. Son 3,7 de radio y 5 de margen.</param>
        [TestCase(false, 3f, true)]
        [TestCase(false, 4f, false)]
        [TestCase(true, 4f, true)]
        [TestCase(true, 8f, true)]
        [TestCase(true, 9f, false)]
        public void FarShoalsGiveBackTheirFish(bool hasViews, float fromDrawDistance, bool expected)
        {
            var settings = Load();
            Assert.AreEqual(expected, FaunaRules.NeedsViews(hasViews, settings.DrawDistance + fromDrawDistance, settings, LoadTuna()));
        }

        // Con el centro en el mínimo, los de delante se encendían en pantalla más cerca.
        [Test]
        public void NoFishAppearsNearerThanTheMinimum()
        {
            var settings = Load();
            var tuna = LoadTuna();
            var layer = settings.Layers[0];
            var paths = new FishPaths(0, 0);
            var anchor = new Vector3(0f, -200f, 0f);
            for (var i = 0; i < 200; i++)
            {
                Assert.IsTrue(paths.TryFindSpawn(anchor, new[] { anchor }, layer, tuna, settings, out var point));
                var distance = Vector3.Distance(anchor, point);
                Assert.GreaterOrEqual(distance - tuna.Radius, layer.MinSpawnDistance - 0.001f);
                Assert.LessOrEqual(distance, layer.MaxSpawnDistance + 0.001f);
            }
        }

        // Rumbos

        [Test]
        public void CoursesOpenLittleByLittleAlsoWhenVertical()
        {
            foreach (var direction in new[] { Vector3.forward, new Vector3(1f, -0.5f, 2f).normalized, Vector3.up, Vector3.down })
            {
                AssertNear(direction, FaunaRules.CourseOf(direction, 0));
                for (var attempt = 1; attempt <= 12; attempt++)
                {
                    var angle = Vector3.Angle(direction, FaunaRules.CourseOf(direction, attempt));
                    Assert.AreEqual((attempt + 1) / 2 * 30f, angle, 0.1f);
                }
            }
        }

        [TestCase(-20f, 1f, 10f, 6f)]
        [TestCase(-20f, 0.5f, 10f, 10f)]
        [TestCase(-20f, 0.5f, 30f, 12f)]
        [TestCase(-95f, -1f, 10f, 1f)]
        [TestCase(-20f, 0f, 10f, 10f)]
        [TestCase(-10f, 1f, 10f, 0f)]
        public void HeightsCutTheLeg(float height, float rise, float distance, float expected)
        {
            var course = new Vector3(Mathf.Sqrt(1f - rise * rise), rise, 0f);
            Assert.AreEqual(expected, FaunaRules.LimitByHeight(height, course, distance, -96f, -14f), 0.001f);
        }

        // Tramos en un cliente

        [Test]
        public void EarlyLegWaitsForItsTime()
        {
            var turn = new Vector3(8f, 0f, 0f);
            var group = new FishGroup(CreateLeg(100, Vector3.zero, turn));
            var next = CreateLeg(104, turn, new Vector3(8f, 0f, 8f));
            group.Receive(next, 103);
            group.Receive(next, 103);
            AssertNear(new Vector3(6f, 0f, 0f), group.CenterAt(103));

            group.Advance(104);
            AssertNear(turn, group.CenterAt(104));
            AssertNear(new Vector3(8f, 0f, 4f), group.CenterAt(106));
        }

        [Test]
        public void LateLegIsReachedWithoutJumping()
        {
            var group = new FishGroup(CreateLeg(100, Vector3.zero, new Vector3(8f, 0f, 0f)));
            group.Receive(CreateLeg(102, new Vector3(4f, 0f, 0f), new Vector3(4f, 0f, 8f)), 103);
            AssertNear(new Vector3(6f, 0f, 0f), group.CenterAt(103));
            AssertNear(new Vector3(4f, 0f, 2.5f), group.CenterAt(103.25));
        }

        [Test]
        public void AnotherLegAppliesThePendingOne()
        {
            var group = new FishGroup(CreateLeg(100, Vector3.zero, new Vector3(8f, 0f, 0f)));
            group.Receive(CreateLeg(104, new Vector3(8f, 0f, 0f), new Vector3(8f, 0f, 8f)), 103);
            var last = CreateLeg(105, new Vector3(8f, 0f, 2f), Vector3.zero);
            group.Receive(last, 103);
            Assert.AreEqual(104, group.Current.StartTime);

            group.Advance(105);
            Assert.IsTrue(group.Current.Equals(last));
        }
    }
}

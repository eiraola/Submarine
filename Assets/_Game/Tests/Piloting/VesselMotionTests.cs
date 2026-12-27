using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Submarine.Piloting.Tests
{
    public sealed class VesselMotionTests
    {
        const float DeltaTime = 0.02f;
        const float Tolerance = 0.001f;
        const float FullPower = 1f;

        static readonly VesselControls Released = default;

        VesselSettings settings;

        [SetUp]
        public void SetUp() => settings = ScriptableObject.CreateInstance<VesselSettings>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(settings);

        [Test]
        public void ReachesEachMaximumInTheExpectedTime()
        {
            AssertReachesMaximum(new VesselControls { Forward = 1f }, 50f / 3.6f, 50f / 3.6f / 2f);
            AssertReachesMaximum(new VesselControls { Turn = 1f }, 20f, 2f);
            AssertReachesMaximum(new VesselControls { Vertical = 1f }, 10f, 10f / 3.3f);
        }

        [Test]
        public void BackwardLeftAndDownReachTheSameMaximum()
        {
            var motion = Run(default, new VesselControls { Forward = -1f, Turn = -1f, Vertical = -1f }, 10f);

            Assert.AreEqual(-Level(1).MaxSpeed, motion.Forward);
            Assert.AreEqual(-settings.MaxTurnSpeed, motion.Turn);
            Assert.AreEqual(-settings.MaxVerticalSpeed, motion.Vertical);
        }

        [Test]
        public void DiagonalInputStillReachesTheMaximum()
        {
            var motion = Run(default, new VesselControls { Forward = 0.7f, Turn = 0.7f }, 10f);

            Assert.AreEqual(Level(1).MaxSpeed, motion.Forward);
            Assert.AreEqual(settings.MaxTurnSpeed, motion.Turn);
        }

        // Soltar las teclas y quedarse sin piloto dan los mismos mandos: todos a cero.
        [Test]
        public void ReleasingKeepsForwardAndTurnButStopsVertical()
        {
            var motion = new VesselMotion { Forward = 8f, Turn = -5f, Vertical = -10f };

            motion = Run(motion, Released, 1.5f);
            Assert.AreEqual(-5.05f, motion.Vertical, Tolerance);

            motion = Run(motion, Released, 2f);
            Assert.AreEqual(8f, motion.Forward);
            Assert.AreEqual(-5f, motion.Turn);
            Assert.AreEqual(0f, motion.Vertical);
        }

        [TestCase(1.9f, 0f)]
        [TestCase(-1.9f, 0f)]
        [TestCase(2.1f, 2.1f)]
        [TestCase(-2.1f, -2.1f)]
        public void ReleasingForwardBelowTheMarginGivesExactZero(float kmh, float expectedKmh)
        {
            var motion = new VesselMotion { Forward = kmh / 3.6f };
            motion.Step(Released, DeltaTime, settings, Level(1), FullPower);
            Assert.AreEqual(expectedKmh / 3.6f, motion.Forward);
        }

        [TestCase(2.9f, 0f)]
        [TestCase(-2.9f, 0f)]
        [TestCase(3f, 3f)]
        [TestCase(-3f, -3f)]
        public void ReleasingTurnBelowTheMarginGivesExactZero(float turn, float expected)
        {
            var motion = new VesselMotion { Turn = turn };
            motion.Step(Released, DeltaTime, settings, Level(1), FullPower);
            Assert.AreEqual(expected, motion.Turn);
        }

        // El piloto lee el giro con retraso, tarda en reaccionar y suelta la tecla contraria pasado de tiempo.
        [TestCase(20f)]
        [TestCase(-20f)]
        public void ADelayedPilotStopsTheTurnInOneOrTwoPresses(float turn)
        {
            const float readingDelay = 0.1f;
            const float reactionTime = 0.2f;
            const float releaseAt = 3f;
            const int maxPresses = 2;

            var motion = new VesselMotion { Turn = turn };
            for (var press = 0; press < maxPresses && motion.Turn != 0f; press++)
            {
                motion = PressOppositeTurn(motion, readingDelay + reactionTime, releaseAt);
                motion = Run(motion, Released, 1f);
            }

            Assert.AreEqual(0f, motion.Turn);
        }

        [Test]
        public void TheMarginDoesNotPreventStartingFromRest()
        {
            var motion = new VesselMotion();
            motion.Step(new VesselControls { Forward = 1f, Turn = -1f }, DeltaTime, settings, Level(1), FullPower);

            Assert.AreEqual(0.04f, motion.Forward, Tolerance);
            Assert.AreEqual(-0.2f, motion.Turn, Tolerance);
        }

        [Test]
        public void TheOppositeKeyBrakesAndThenReverses()
        {
            var motion = new VesselMotion { Forward = 4f, Turn = 10f, Vertical = 1f };
            var opposite = new VesselControls { Forward = -1f, Turn = -1f, Vertical = -1f };

            motion = Run(motion, opposite, 0.5f);
            Assert.AreEqual(3f, motion.Forward, Tolerance);
            Assert.AreEqual(5f, motion.Turn, Tolerance);
            Assert.AreEqual(-0.65f, motion.Vertical, Tolerance);

            motion = Run(motion, opposite, 2.5f);
            Assert.AreEqual(-2f, motion.Forward, Tolerance);
            Assert.AreEqual(-20f, motion.Turn, Tolerance);
            Assert.AreEqual(-8.9f, motion.Vertical, Tolerance);
        }

        [Test]
        public void LevelTwoReachesSeventyInSevenSecondsAndStaysThere()
        {
            const float maximum = 70f / 3.6f;
            var forward = new VesselControls { Forward = 1f };
            AssertReachesMaximum(forward, maximum, 7f, 2);

            Assert.AreEqual(maximum, Run(default, forward, 20f, 2).Forward, Tolerance);
            Assert.AreEqual(-maximum, Run(default, new VesselControls { Forward = -1f }, 20f, 2).Forward, Tolerance);
        }

        [Test]
        public void TurnAndVerticalAreTheSameInBothLevels()
        {
            var controls = new VesselControls { Turn = 1f, Vertical = -1f };
            foreach (var seconds in new[] { 1f, 10f })
            {
                var first = Run(default, controls, seconds);
                var second = Run(default, controls, seconds, 2);
                Assert.AreEqual(first.Turn, second.Turn);
                Assert.AreEqual(first.Vertical, second.Vertical);
            }
        }

        [Test]
        public void UpgradingWhileMovingDoesNotJump()
        {
            var forward = new VesselControls { Forward = 1f };
            var atMaximum = Run(default, forward, 10f);

            var upgraded = Run(atMaximum, forward, DeltaTime, 2);
            Assert.AreEqual(atMaximum.Forward + Level(2).Acceleration * DeltaTime, upgraded.Forward, Tolerance);

            Assert.AreEqual(atMaximum.Forward, Run(atMaximum, Released, DeltaTime, 2).Forward);
        }

        // Energía

        [TestCase(1, 0, 0f, 0f)]
        [TestCase(1, 4, 25f, 1f)]
        [TestCase(1, 6, 37.5f, 1.5f)]
        [TestCase(1, 8, 50f, 2f)]
        [TestCase(2, 6, 42f, 1.68f)]
        [TestCase(2, 10, 70f, 2.8f)]
        public void EnergyScalesMaximumAndAcceleration(int level, int units, float maximumKmh, float acceleration)
        {
            var power = Power(level, units);
            foreach (var direction in new[] { 1f, -1f })
            {
                var controls = new VesselControls { Forward = direction };
                Assert.AreEqual(direction * acceleration, Run(default, controls, 1f, level, power).Forward, Tolerance);
                Assert.AreEqual(direction * maximumKmh / 3.6f, Run(default, controls, 10f, level, power).Forward, Tolerance);
            }
        }

        [TestCase(1)]
        [TestCase(4)]
        [TestCase(6)]
        [TestCase(8)]
        public void TheMaximumTakesTheSameTimeWithAnyEnergy(int units)
        {
            var power = Power(1, units);
            var maximum = Level(1).MaxSpeed * power;
            var forward = new VesselControls { Forward = 1f };

            Assert.Less(Run(default, forward, 6.8f, 1, power).Forward, maximum - Tolerance);
            Assert.AreEqual(maximum, Run(default, forward, 7.1f, 1, power).Forward, Tolerance);
        }

        [TestCase(0f)]
        [TestCase(1f)]
        [TestCase(-1f)]
        public void WithoutEnergyItBrakesAtFullRateUntilItStops(float control)
        {
            var motion = new VesselMotion { Forward = Level(1).MaxSpeed };
            var controls = new VesselControls { Forward = control };

            Assert.AreEqual(Level(1).MaxSpeed - 2f, Run(motion, controls, 1f, 1, 0f).Forward, Tolerance);
            Assert.AreEqual(0f, Run(motion, controls, 7.1f, 1, 0f).Forward);
        }

        [TestCase(0f, 1f)]
        [TestCase(1f, 1f)]
        [TestCase(0f, -1f)]
        [TestCase(-1f, -1f)]
        public void LoweringTheMaximumBrakesDownToIt(float control, float direction)
        {
            var power = Power(1, 6);
            var motion = new VesselMotion { Forward = direction * Level(1).MaxSpeed };
            var controls = new VesselControls { Forward = control };

            Assert.AreEqual(direction * (Level(1).MaxSpeed - 2f), Run(motion, controls, 1f, 1, power).Forward, Tolerance);
            Assert.AreEqual(direction * 37.5f / 3.6f, Run(motion, controls, 1.8f, 1, power).Forward, Tolerance);
            Assert.AreEqual(direction * 37.5f / 3.6f, Run(motion, controls, 10f, 1, power).Forward, Tolerance);
        }

        [Test]
        public void RaisingTheMaximumDoesNotAccelerateByItself()
        {
            var motion = Run(default, new VesselControls { Forward = 1f }, 10f, 1, Power(1, 4));
            Assert.AreEqual(motion.Forward, Run(motion, Released, 5f).Forward);
        }

        [Test]
        public void TheOppositeKeyBrakesAtFullRateAndThenReversesWithLessEnergy()
        {
            var motion = new VesselMotion { Forward = 2f };
            var backward = new VesselControls { Forward = -1f };
            var power = Power(1, 4);

            Assert.AreEqual(1f, Run(motion, backward, 0.5f, 1, power).Forward, Tolerance);
            Assert.AreEqual(-1f, Run(motion, backward, 2f, 1, power).Forward, Tolerance);

            // Un paso casi parado: gasta un cuarto en frenar y el resto ya acelera hacia atrás.
            var slow = new VesselMotion { Forward = 0.01f };
            Assert.AreEqual(-0.015f, Run(slow, backward, DeltaTime, 1, power).Forward, Tolerance);
        }

        [TestCase(1)]
        [TestCase(4)]
        [TestCase(6)]
        [TestCase(8)]
        public void LevelTwoIsBetterWithTheSameUnits(int units)
        {
            var forward = new VesselControls { Forward = 1f };
            foreach (var seconds in new[] { 1f, 10f })
            {
                var first = Run(default, forward, seconds, 1, Power(1, units));
                var second = Run(default, forward, seconds, 2, Power(2, units));
                Assert.Greater(second.Forward, first.Forward);
            }
        }

        [Test]
        public void TurnAndVerticalDoNotDependOnEnergy()
        {
            var controls = new VesselControls { Turn = 1f, Vertical = 1f };
            foreach (var seconds in new[] { 1f, 10f })
            {
                var full = Run(default, controls, seconds);
                var empty = Run(default, controls, seconds, 1, 0f);
                Assert.AreEqual(full.Turn, empty.Turn);
                Assert.AreEqual(full.Vertical, empty.Vertical);
            }
        }

        [Test]
        public void TheAssetHasTheAgreedSpeedLevels()
        {
            var asset = AssetDatabase.LoadAssetAtPath<VesselSettings>("Assets/_Game/Settings/VesselSettings.asset");

            Assert.AreEqual(2, asset.SpeedLevels.Count);
            AssertLevel(asset.SpeedLevels[0], 50f, 2f, 0);
            AssertLevel(asset.SpeedLevels[1], 70f, 2.8f, 1000);
            Assert.AreEqual(settings.MaxVerticalSpeed, asset.MaxVerticalSpeed);
            Assert.AreEqual(settings.VerticalAcceleration, asset.VerticalAcceleration);
        }

        static void AssertLevel(SpeedLevel level, float maxSpeedKmh, float acceleration, int price)
        {
            Assert.AreEqual(maxSpeedKmh, level.MaxSpeedKmh);
            Assert.AreEqual(acceleration, level.Acceleration);
            Assert.AreEqual(price, level.Price);
        }

        float Power(int level, int units) => (float)units / settings.DemandOf(EnergySystem.Movement, level);

        SpeedLevel Level(int level) => settings.SpeedLevels[level - 1];

        void AssertReachesMaximum(VesselControls controls, float maximum, float seconds, int level = 1)
        {
            var before = Run(default, controls, seconds - 0.1f, level);
            Assert.Less(Total(before), maximum - Tolerance);

            var after = Run(default, controls, seconds + 0.1f, level);
            Assert.AreEqual(maximum, Total(after), Tolerance);
        }

        // En estas pruebas solo se mueve un eje.
        static float Total(VesselMotion motion) => motion.Forward + motion.Turn + motion.Vertical;

        VesselMotion PressOppositeTurn(VesselMotion motion, float totalDelay, float releaseAt)
        {
            var opposite = new VesselControls { Turn = -Mathf.Sign(motion.Turn) };
            var delayedTurns = new Queue<float>();
            for (var i = 0; i < Mathf.RoundToInt(totalDelay / DeltaTime); i++)
            {
                delayedTurns.Enqueue(motion.Turn);
            }

            while (Mathf.Abs(delayedTurns.Dequeue()) > releaseAt)
            {
                motion.Step(opposite, DeltaTime, settings, Level(1), FullPower);
                delayedTurns.Enqueue(motion.Turn);
            }

            return motion;
        }

        VesselMotion Run(VesselMotion motion, VesselControls controls, float seconds, int level = 1, float power = FullPower)
        {
            var steps = Mathf.RoundToInt(seconds / DeltaTime);
            for (var i = 0; i < steps; i++)
            {
                motion.Step(controls, DeltaTime, settings, Level(level), power);
            }

            return motion;
        }
    }
}

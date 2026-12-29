using NUnit.Framework;
using Submarine.Player;
using UnityEngine;

namespace Submarine.Piloting.Tests
{
    /// <summary>Cómo se anima el buzo de un jugador.</summary>
    public sealed class DiverTests
    {
        const float Frame = 1f / 60f;
        const float RunFrom = 1.5f;

        [TestCase(true, false, 0f, DiverPose.Seated)]
        [TestCase(false, true, 0f, DiverPose.Floating)]
        [TestCase(false, true, 3f, DiverPose.Swimming)]
        [TestCase(false, false, 0f, DiverPose.Standing)]
        [TestCase(false, false, 1f, DiverPose.Walking)]
        [TestCase(false, false, 4f, DiverPose.Running)]
        public void ChoosesPose(bool isSeated, bool isInWater, float speed, DiverPose expected)
        {
            Assert.AreEqual(expected, DiverAnimation.ChoosePose(isSeated, isInWater, speed, RunFrom));
        }

        [TestCase(30f, 30f, true)]
        [TestCase(29.1f, 30f, true)]
        [TestCase(30.2f, 30f, true)] // un cliente, con su reloj algo atrasado
        [TestCase(28.9f, 30f, false)] // repetir más tarde reinicia el tiempo
        [TestCase(0f, 30f, false)]
        [TestCase(30f, 90f, false)] // el de 90 s alarga el de 30 recién comido
        [TestCase(90f, 30f, false)] // y al revés, lo dice «Ya tienes un efecto más largo»
        public void ASecondPressDoesNotSpendAnotherMeal(float secondsLeft, float effectTime, bool expected)
        {
            Assert.AreEqual(expected, PlayerEffects.HasJustBegun(secondsLeft, effectTime));
        }

        [Test]
        public void MeasuresWalkingButNotTeleports()
        {
            var velocity = Vector3.zero;
            for (var i = 0; i < 60; i++)
            {
                velocity = DiverAnimation.Smooth(velocity, Vector3.forward * (4f * Frame), Frame);
            }

            Assert.AreEqual(4f, velocity.z, 0.01f);

            // Sentarse está a menos de un metro.
            Assert.AreEqual(Vector3.zero, DiverAnimation.Smooth(Vector3.zero, Vector3.right * 0.9f, Frame));
        }
    }
}

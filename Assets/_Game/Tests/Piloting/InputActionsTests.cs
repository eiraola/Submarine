using NUnit.Framework;
using UnityEngine.InputSystem;

namespace Submarine.Piloting.Tests
{
    public sealed class InputActionsTests
    {
        [TestCase("Player/Interact", "<Keyboard>/e")]
        [TestCase("Player/Ascend", "<Keyboard>/leftShift")]
        [TestCase("Player/Descend", "<Keyboard>/leftCtrl")]
        [TestCase("Player/SwimUp", "<Keyboard>/space")]
        [TestCase("Player/Sweep", "<Keyboard>/f")]
        [TestCase("Player/Dock", "<Keyboard>/f")]
        [TestCase("Player/WatchNext", "<Mouse>/leftButton")]
        [TestCase("Player/WatchPrevious", "<Mouse>/rightButton")]
        [TestCase("Player/EnergyAdd", "<Mouse>/leftButton")]
        [TestCase("Player/EnergyRemove", "<Mouse>/rightButton")]
        [TestCase("Player/Slot1", "<Keyboard>/1")]
        [TestCase("Player/Slot2", "<Keyboard>/2")]
        [TestCase("Player/Slot3", "<Keyboard>/3")]
        [TestCase("Player/Slot4", "<Keyboard>/4")]
        [TestCase("Player/Slot5", "<Keyboard>/5")]
        [TestCase("Player/Slot6", "<Keyboard>/6")]
        [TestCase("Player/Slot7", "<Keyboard>/7")]
        [TestCase("Player/Slot8", "<Keyboard>/8")]
        [TestCase("Player/Slot9", "<Keyboard>/9")]
        [TestCase("Player/Slot10", "<Keyboard>/0")]
        [TestCase("Player/PeriscopeSide", "<Keyboard>/f")]
        [TestCase("Player/Attack", "<Mouse>/leftButton")]
        public void ActsOnPressWithItsKey(string actionName, string expectedPath)
        {
            var action = InputSystem.actions.FindAction(actionName, throwIfNotFound: true);

            // Una interacción como Hold retrasaría la respuesta a la tecla.
            Assert.IsEmpty(action.interactions);
            Assert.GreaterOrEqual(action.GetBindingIndex(path: expectedPath), 0);
        }

        [Test]
        public void TheHarpoonOnlyShootsWithTheLeftClick()
        {
            var bindings = InputSystem.actions.FindAction("Player/Attack", throwIfNotFound: true).bindings;

            Assert.AreEqual(1, bindings.Count);
            Assert.AreEqual("<Mouse>/leftButton", bindings[0].path);
        }
    }
}

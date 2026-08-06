using Game.Battle;
using Game.GameFlow;
using NUnit.Framework;
using System.Reflection;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class ActionBattleControllerRoomRegistrationTests
    {
        [Test]
        public void RegisterRoom_TracksEachRuntimeRoomOnlyOnce()
        {
            var controllerObject = new GameObject("BattleController");
            var roomObject = new GameObject("RuntimeRoom");

            try
            {
                ActionBattleController controller = controllerObject.AddComponent<ActionBattleController>();
                Room room = roomObject.AddComponent<Room>();

                Assert.That(controller.RegisterRoom(null), Is.False);
                Assert.That(controller.RegisterRoom(room), Is.True);
                Assert.That(controller.RegisterRoom(room), Is.False);
                Assert.That(controller.UnregisterRoom(room), Is.True);
                Assert.That(controller.UnregisterRoom(room), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(roomObject);
                Object.DestroyImmediate(controllerObject);
            }
        }

        [Test]
        public void UnregisterRoom_DetachesCandidateWithoutAbortingActiveEncounter()
        {
            var controllerObject = new GameObject("BattleController");
            var roomObject = new GameObject("RuntimeRoom");

            try
            {
                ActionBattleController controller = controllerObject.AddComponent<ActionBattleController>();
                Room room = roomObject.AddComponent<Room>();
                Assert.That(controller.RegisterRoom(room), Is.True);
                typeof(ActionBattleController)
                    .GetField("_activeRoom", BindingFlags.Instance | BindingFlags.NonPublic)
                    ?.SetValue(controller, room);

                Assert.That(controller.UnregisterRoom(room), Is.True);
                Assert.That(controller.ActiveRoom, Is.SameAs(room));
            }
            finally
            {
                Object.DestroyImmediate(roomObject);
                Object.DestroyImmediate(controllerObject);
            }
        }

        [Test]
        public void AbortActiveRoomForFloorRegeneration_IsSafeWithoutAnActiveBattle()
        {
            var controllerObject = new GameObject("BattleController");

            try
            {
                ActionBattleController controller = controllerObject.AddComponent<ActionBattleController>();

                Assert.DoesNotThrow(() => controller.AbortActiveRoomForFloorRegeneration());
                Assert.That(controller.ActiveRoom, Is.Null);
                Assert.That(controller.Context, Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(controllerObject);
            }
        }

        [Test]
        public void NotifyActionModeResumed_IsIdempotentWithoutAnActiveEncounter()
        {
            var controllerObject = new GameObject("BattleController");

            try
            {
                ActionBattleController controller =
                    controllerObject.AddComponent<ActionBattleController>();

                Assert.DoesNotThrow(() => controller.NotifyActionModeResumed());
                Assert.DoesNotThrow(() => controller.NotifyActionModeResumed());
                Assert.That(
                    controller.ReinforcementState,
                    Is.EqualTo(RoomReinforcementState.Exhausted));
                Assert.That(controller.PendingReinforcementReservationCount, Is.Zero);
            }
            finally
            {
                Object.DestroyImmediate(controllerObject);
            }
        }
    }
}

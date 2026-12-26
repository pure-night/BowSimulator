using System;
using System.Linq;
using System.Reflection;
using BowSimulator.Core;
using NUnit.Framework;

namespace BowSimulator.Tests.EditMode.Core
{
    public sealed class ExecutionFlowTests
    {
        private static string[] Calls(string type, string method, int parameterCount = -1)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var target = typeof(RangeGame).Assembly.GetTypes().Single(t => t.Name == type)
                .GetMethods(flags).Single(m => m.Name == method &&
                    (parameterCount < 0 || m.GetParameters().Length == parameterCount));
            return MethodCalls.Read(target).Select(m => m.DeclaringType.Name + "." + m.Name).ToArray();
        }

        private static void InOrder(string[] calls, params string[] expected)
        {
            TestContext.WriteLine(string.Join(" > ", calls));
            CollectionAssert.AreEqual(expected, calls.Where(expected.Contains).ToArray());
        }

        [Test]
        public void OneStepAndSevenStagesWithMotionBeforeCandidatePreparation()
        {
            InOrder(Calls("WeaponManager", "StepFrame"), "WeaponControllerBehaviour.StepFrame");
            InOrder(Calls("WeaponControllerBehaviour", "StepFrame"), "WeaponExecutionSession.Step");
            var stages = Calls("WeaponExecutionSession", "Step");
            InOrder(stages,
                "HandTrackingMonitor.Update", "HandTrackingMonitor.Update",
                "GripInputDetector.Update", "GripInputDetector.Update",
                "SafetyLockController.Update", "WeaponExecutionSession.AdvanceRig",
                "WeaponExecutionSession.EvaluateBowAlignmentAndWallBlock",
                "WeaponExecutionSession.HandleReleaseAndFiring", "WeaponExecutionSession.HandleRetrieveGrabAndNock");
            int afterNock = Array.IndexOf(stages, "WeaponExecutionSession.HandleRetrieveGrabAndNock") + 1;
            Assert.AreEqual("WeaponExecutionSession.TryGetStringHand", stages[afterNock]);
            Assert.AreEqual("IWeaponLoadingProcedure.get_HasLoadedProjectile", stages[afterNock + 1]);
            InOrder(Calls("WeaponExecutionSession", "AdvanceRig"), "IFrameMotion.Move", "IFrameMotion.PrepareHands");
            InOrder(Calls("GameManager", "Prepare"), "EquipmentManager.Follow",
                "GameManager.PrepareHand", "GameManager.PrepareHand");
            InOrder(Calls("GameManager", "PrepareHand"), "EquipmentManager.Prepare", "ProjectileManager.Prepare");
        }

        [Test]
        public void FrameHasOneOrderedOutputPassAndOnlyDeviceTickReadsAndVibrates()
        {
            var manual = Calls("GameManager", "Tick", 7);
            InOrder(manual, "UIManager.ConsumeMenuInput", "HandBridge.ToWorld", "HandBridge.ToWorld",
                "RangeTravel.Sample", "WeaponManager.StepFrame", "EquipmentManager.Apply", "ProjectileManager.Apply",
                "RangeTravel.Finish", "UIManager.Present", "SaveManager.SaveIfDue");
            InOrder(Calls("UIManager", "Present"), "TeleportGuide.Draw", "HandBridge.Draw", "HandBridge.Draw",
                "RangeScoreboard.Touch", "MarkerVisual.SetVisible", "MarkerVisual.ShowFor");
            var device = Calls("GameManager", "Tick", 1);
            InOrder(device, "InputManager.ReadHand", "InputManager.ReadHand", "GameManager.Tick",
                "InputManager.ApplyHaptics");
            InOrder(Calls("InputManager", "ApplyHaptics"), "RangeHaptics.Evaluate",
                "InputManager.Vibrate", "InputManager.Vibrate");
            Assert.IsFalse(manual.Any(m => m.StartsWith("InputManager.", StringComparison.Ordinal)));
            Assert.IsFalse(manual.Concat(device).Any(m => m.EndsWith(".StepSimulation", StringComparison.Ordinal)));
        }
    }
}

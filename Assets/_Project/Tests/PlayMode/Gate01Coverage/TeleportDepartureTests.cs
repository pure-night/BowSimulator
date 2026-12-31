using System;
using BowSimulator.Tests.PlayMode.Core;
using BowSimulator.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace BowSimulator.Tests.PlayMode.Gate01Coverage
{
    /// <summary>R0-D4: 스틱을 놓은 프레임에 목적지를 정하고 0.1초 암전 뒤에 이동합니다.</summary>
    public sealed class TeleportDepartureTests : RangeSceneTest
    {
        private const float FadeSeconds = 0.1f;
        private const float FloorToleranceMeters = 0.001f;
        private static readonly Vector3 AimDirection = new Vector3(-1f, -0.5f, 0f);
        private static readonly Vector3 OtherDirection = new Vector3(-0.6f, -0.8f, -0.4f);

        private bool IsDeparting => FlowProbe.Read<bool>(Travel, "_isDeparting");
        private Vector3 Destination => FlowProbe.Read<Vector3>(Travel, "_destination");

        private static HandPlan LeftHand => HandPlan.At(new Vector3(-2.3f, 1.1f, -4.2f), Vector3.forward);

        private WeaponFrameOutput StepStick(Vector2 stick, Vector3 direction, HandPlan? left = null, bool canPlay = true)
        {
            var right = HandPlan.At(new Vector3(-2.3f, 1.2f, -4.3f), direction);
            right.Stick = stick;
            return Step(left ?? LeftHand, right, canPlay);
        }

        private void StepNeutral() => StepStick(Vector2.zero, OtherDirection);

        private void AimTeleport()
        {
            StepNeutral();
            for (int i = 0; i < 4; i++) StepStick(Vector2.up, AimDirection);
            Assert.IsTrue(Travel.HasArc);
            Assert.IsTrue(Travel.IsValid, "시험 자리의 목적지가 유효해야 합니다.");
        }

        private Vector3 ReleaseStick()
        {
            AimTeleport();
            Vector3 origin = RigRoot.position;
            StepStick(Vector2.zero, AimDirection);
            Assert.IsTrue(IsDeparting);
            Assert.That(Vector3.Distance(RigRoot.position, origin), Is.LessThan(1e-5f), "놓은 프레임에는 움직이지 않습니다.");
            Assert.AreEqual(0f, Travel.Opacity);
            return Travel.Arc.End;
        }

        private static float FloorDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        [Test]
        public void DestinationIsFixedOnReleaseAndTravelHappensWhenDark()
        {
            Vector3 origin = RigRoot.position;
            Vector3 end = ReleaseStick();
            Assert.That(Vector3.Distance(Destination, end), Is.LessThan(1e-5f));
            Assert.Greater(FloorDistance(EyePosition, end), 1f);

            int frames = 0;
            float opacity = 0f;
            while (RigRoot.position == origin)
            {
                Assert.Less(frames, 20, "이동하지 않았습니다.");
                StepNeutral();
                frames++;
                Assert.GreaterOrEqual(Travel.Opacity, opacity, "암전 중에는 계속 어두워져야 합니다.");
                opacity = Travel.Opacity;
                Assert.AreEqual(opacity >= 1f, RigRoot.position != origin, $"놓은 뒤 {frames}프레임, 어두움 {opacity}");
            }
            TestContext.WriteLine($"목적지 확정 뒤 {frames}프레임({frames * FrameSeconds:F4}초)에 이동, 목적지 {end:F4}, 도착 눈 위치 {EyePosition:F4}");
            Assert.That(frames * FrameSeconds, Is.InRange(FadeSeconds - 1e-4f, FadeSeconds + FrameSeconds + 1e-4f));
            Assert.AreEqual(1f, Travel.Opacity);
            Assert.IsFalse(IsDeparting);
            Assert.Less(FloorDistance(EyePosition, end), FloorToleranceMeters, "놓은 뒤 조준을 바꿔도 목적지는 그대로입니다.");

            Vector3 arrived = RigRoot.position;
            for (int i = 0; i < 12; i++) StepNeutral();
            Assert.AreEqual(0f, Travel.Opacity);
            Assert.That(Vector3.Distance(RigRoot.position, arrived), Is.LessThan(1e-5f), "이동은 한 번뿐입니다.");
        }

        private void Lock(DepartureLock cause)
        {
            var left = LeftHand;
            switch (cause)
            {
                case DepartureLock.Menu:
                    left.IsMenuHeld = true;
                    StepStick(Vector2.zero, OtherDirection, left);
                    Assert.IsTrue(Game.IsSettingsOpen);
                    break;
                case DepartureLock.Headset:
                    StepStick(Vector2.zero, OtherDirection, canPlay: false);
                    break;
                case DepartureLock.LeftHandLoss:
                    left.IsDisconnected = true;
                    StepStick(Vector2.zero, OtherDirection, left);
                    break;
                case DepartureLock.AppPause:
                    Game.SendMessage("OnApplicationPause", true);
                    StepNeutral();
                    Game.SendMessage("OnApplicationPause", false);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(cause));
            }
        }

        [Test]
        public void SafetyLockWhileFadingCancelsTheDeparture([Values] DepartureLock cause, [Values(0, 1, 4, 7)] int fadedFrames)
        {
            Vector3 origin = RigRoot.position;
            ReleaseStick();
            for (int i = 0; i < fadedFrames; i++) StepNeutral();
            Assert.IsTrue(IsDeparting);
            Assert.AreEqual(origin, RigRoot.position);

            Lock(cause);
            Assert.IsFalse(IsDeparting);
            if (cause == DepartureLock.Menu)
            {
                StepNeutral();
                var left = LeftHand;
                left.IsMenuHeld = true;
                StepStick(Vector2.zero, OtherDirection, left);
                Assert.IsFalse(Game.IsSettingsOpen);
            }
            for (int i = 0; i < 30; i++)
            {
                StepNeutral();
                Assert.AreEqual(origin, RigRoot.position, $"잠금 뒤 {i}프레임에 늦게 이동했습니다.");
            }
            Assert.AreEqual(0f, Travel.Opacity, "취소하면 화면이 다시 밝아져야 합니다.");

            // 잠금이 풀린 뒤 새로 조준하면 정상으로 이동한다.
            Vector3 end = ReleaseStick();
            for (int i = 0; i < 10; i++) StepNeutral();
            Assert.Less(FloorDistance(EyePosition, end), FloorToleranceMeters);
        }
    }
}

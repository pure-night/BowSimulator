using System.Collections.Generic;
using BowSimulator.Weapons;
using UnityEngine;

namespace BowSimulator.Tests.EditMode.Weapons
{
    internal sealed class WeaponTestHarness
    {
        public const float DefaultDeltaTime = 1f / 80f;

        private readonly List<GrabCandidate> _leftCandidates = new List<GrabCandidate>();
        private readonly List<GrabCandidate> _rightCandidates = new List<GrabCandidate>();
        private double _currentTime;

        public WeaponProfile Profile { get; }
        public BowInteractionConfig Config { get; }
        public WeaponExecutionSession Session { get; }
        public double CurrentTime => _currentTime;

        public WeaponTestHarness(
            WeaponProfile profile = null,
            BowInteractionConfig config = null,
            IWeaponLoadingProcedure loadingProcedure = null,
            IWeaponFireSignal fireSignal = null,
            IWeaponObstacleQuery obstacleQuery = null,
            int personalMaxDrawCm = BowInteractionConfig.DefaultPersonalMaxDrawCm,
            GripMode leftMode = GripMode.Hold,
            GripMode rightMode = GripMode.Hold)
        {
            Profile = profile != null ? profile : WeaponProfile.CreateDefaultLongbow();
            Config = config != null ? config : BowInteractionConfig.CreateDefault();
            Session = new WeaponExecutionSession(
                Profile,
                Config,
                loadingProcedure,
                fireSignal,
                obstacleQuery,
                personalMaxDrawCm,
                leftMode,
                rightMode);
        }

        public void Dispose()
        {
            Object.DestroyImmediate(Profile);
            Object.DestroyImmediate(Config);
        }

        public WeaponFrameOutput Step(
            HandFrameInput left,
            HandFrameInput right,
            float dt = DefaultDeltaTime,
            Vector3 headPos = default,
            Quaternion? headRot = null,
            bool isMenuOpen = false,
            bool isHeadsetWorn = true,
            bool isHeadsetTrackingValid = true,
            bool isSystemOverlay = false,
            bool externalFireSignal = false,
            bool externalLoadRequested = false)
        {
            _currentTime += dt;
            WeaponFrameInput frame = new WeaponFrameInput
            {
                DeltaTime = dt,
                CurrentTime = _currentTime,
                HeadCenterPosition = headPos,
                HeadRotation = headRot ?? Quaternion.identity,
                IsHeadsetWorn = isHeadsetWorn,
                IsHeadsetTrackingValid = isHeadsetTrackingValid,
                IsSystemOverlayActive = isSystemOverlay,
                IsSettingsMenuOpen = isMenuOpen,
                LeftHand = left,
                RightHand = right,
                ExternalFireSignal = externalFireSignal,
                ExternalLoadProjectileRequested = externalLoadRequested
            };
            return Session.Step(in frame);
        }

        public WeaponFrameOutput GrabBowAndNockArrow(
            HandSide bowHand,
            NockSide targetSide,
            Vector3 bowPos,
            Quaternion bowRot,
            out HandFrameInput bowInput,
            out HandFrameInput stringInput,
            float dt = DefaultDeltaTime)
        {
            HandSide stringHand = bowHand == HandSide.Left ? HandSide.Right : HandSide.Left;
            Vector3 restingNock = bowPos + bowRot * Profile.GetLocalRestingNockPosition();
            float sideSign = targetSide == NockSide.Left ? -1f : 1f;
            Vector3 arrowForward = (bowRot * (Vector3.forward + Vector3.right * (sideSign * 0.06f))).normalized;
            Vector3 arrowStartPos = restingNock + bowRot * (Vector3.right * (sideSign * 0.20f));

            // Frame 1: Idle with released grips
            bowInput = HandFrameInput.CreateConnected(bowPos, bowRot, 0f);
            stringInput = HandFrameInput.CreateConnected(arrowStartPos, bowRot, 0f);
            StepByRole(bowHand, bowInput, stringInput, dt);

            // Frame 2: Grab bow with bowHand, grab arrow from quiver with stringHand
            List<GrabCandidate> bowCands = bowHand == HandSide.Left ? _leftCandidates : _rightCandidates;
            List<GrabCandidate> strCands = stringHand == HandSide.Left ? _leftCandidates : _rightCandidates;
            bowCands.Clear();
            strCands.Clear();
            bowCands.Add(new GrabCandidate(GrabCandidateKind.GroundBow, 100, bowPos, true));
            strCands.Add(new GrabCandidate(GrabCandidateKind.WornQuiverArrow, 200, arrowStartPos, true));

            bowInput.GripValue = 0.85f;
            bowInput.GrabCandidates = bowCands;
            stringInput.GripValue = 0.85f;
            stringInput.GrabCandidates = strCands;
            StepByRole(bowHand, bowInput, stringInput, dt);

            bowCands.Clear();
            strCands.Clear();

            // Release trigger for Toggle mode hands so next press acts as release
            if (Session.GetConfiguredGripMode(bowHand) == GripMode.Toggle)
            {
                bowInput.GripValue = 0f;
            }

            if (Session.GetConfiguredGripMode(stringHand) == GripMode.Toggle)
            {
                stringInput.GripValue = 0f;
            }

            // Frame 3: Move arrow nock to resting nock -> auto-nocks!
            stringInput.Position = restingNock;
            stringInput.HasExplicitArrowPose = true;
            stringInput.ArrowNockPosition = restingNock;
            stringInput.ArrowForward = arrowForward;
            return StepByRole(bowHand, bowInput, stringInput, dt);
        }

        public WeaponFrameOutput StepByRole(
            HandSide bowHand,
            HandFrameInput bowInput,
            HandFrameInput stringInput,
            float dt = DefaultDeltaTime,
            Vector3 headPos = default,
            Quaternion? headRot = null,
            bool isMenuOpen = false,
            bool isHeadsetWorn = true,
            bool isHeadsetTrackingValid = true,
            bool isSystemOverlay = false,
            bool externalFireSignal = false,
            bool externalLoadRequested = false)
        {
            HandFrameInput left = bowHand == HandSide.Left ? bowInput : stringInput;
            HandFrameInput right = bowHand == HandSide.Left ? stringInput : bowInput;
            return Step(
                left,
                right,
                dt,
                headPos,
                headRot,
                isMenuOpen,
                isHeadsetWorn,
                isHeadsetTrackingValid,
                isSystemOverlay,
                externalFireSignal,
                externalLoadRequested);
        }

        public static float GetReleaseGripValueForMode(GripMode mode)
        {
            return mode == GripMode.Hold ? 0f : 0.85f;
        }

        public static float GetHoldGripValueForMode(GripMode mode)
        {
            return mode == GripMode.Hold ? 0.85f : 0f;
        }
    }
}

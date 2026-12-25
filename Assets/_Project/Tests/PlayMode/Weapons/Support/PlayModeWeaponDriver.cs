using System.Collections.Generic;
using BowSimulator.Weapons;
using UnityEngine;

namespace BowSimulator.Tests.PlayMode.Weapons
{
    internal sealed class PlayModeWeaponDriver
    {
        public const float FixedDeltaTime = 1f / 80f;

        private readonly List<GrabCandidate> _leftCands = new List<GrabCandidate>();
        private readonly List<GrabCandidate> _rightCands = new List<GrabCandidate>();
        private double _simTime;

        public GameObject HostObject { get; }
        public WeaponControllerBehaviour Controller { get; }
        public WeaponProfile Profile { get; }
        public BowInteractionConfig Config { get; }
        public List<ArrowShotResult> FiredShots { get; } = new List<ArrowShotResult>();

        public PlayModeWeaponDriver(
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
            HostObject = new GameObject("PlayModeWeaponTestHost");
            Controller = HostObject.AddComponent<WeaponControllerBehaviour>();
            Controller.Initialize(
                Profile,
                Config,
                loadingProcedure,
                fireSignal,
                obstacleQuery,
                personalMaxDrawCm,
                leftMode,
                rightMode);
            Controller.OnArrowFired += shot => FiredShots.Add(shot);
        }

        public void Dispose()
        {
            if (HostObject != null)
            {
                Object.Destroy(HostObject);
            }

            if (Profile != null)
            {
                Object.Destroy(Profile);
            }

            if (Config != null)
            {
                Object.Destroy(Config);
            }
        }

        public WeaponFrameOutput Step(
            HandFrameInput left,
            HandFrameInput right,
            float dt = FixedDeltaTime,
            Vector3 headPos = default,
            Quaternion? headRot = null,
            bool isMenuOpen = false,
            bool isHeadsetWorn = true,
            bool isHeadsetTrackingValid = true,
            bool isSystemOverlay = false,
            bool externalFireSignal = false,
            bool externalLoadRequested = false)
        {
            _simTime += dt;
            WeaponFrameInput frame = new WeaponFrameInput
            {
                DeltaTime = dt,
                CurrentTime = _simTime,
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
            return Controller.StepFrame(in frame);
        }

        public WeaponFrameOutput StepByRole(
            HandSide bowHand,
            HandFrameInput bowIn,
            HandFrameInput strIn,
            float dt = FixedDeltaTime,
            Vector3 headPos = default,
            bool isMenuOpen = false,
            bool isSystemOverlay = false,
            bool externalFireSignal = false,
            bool externalLoadRequested = false)
        {
            HandFrameInput left = bowHand == HandSide.Left ? bowIn : strIn;
            HandFrameInput right = bowHand == HandSide.Left ? strIn : bowIn;
            return Step(
                left,
                right,
                dt,
                headPos,
                Quaternion.identity,
                isMenuOpen,
                true,
                true,
                isSystemOverlay,
                externalFireSignal,
                externalLoadRequested);
        }

        public WeaponFrameOutput GrabBowAndNockArrow(
            HandSide bowHand,
            NockSide side,
            Vector3 bowPos,
            Quaternion bowRot,
            out HandFrameInput bowIn,
            out HandFrameInput strIn)
        {
            HandSide strHand = bowHand == HandSide.Left ? HandSide.Right : HandSide.Left;
            Vector3 restingNock = bowPos + bowRot * Profile.GetLocalRestingNockPosition();
            float sideSign = side == NockSide.Left ? -1f : 1f;
            Vector3 arrowForward = (bowRot * (Vector3.forward + Vector3.right * (sideSign * 0.06f))).normalized;
            Vector3 arrowStartPos = restingNock + bowRot * (Vector3.right * (sideSign * 0.20f));

            bowIn = HandFrameInput.CreateConnected(bowPos, bowRot, 0f);
            strIn = HandFrameInput.CreateConnected(arrowStartPos, bowRot, 0f);
            StepByRole(bowHand, bowIn, strIn);

            List<GrabCandidate> bowCands = bowHand == HandSide.Left ? _leftCands : _rightCands;
            List<GrabCandidate> strCands = strHand == HandSide.Left ? _leftCands : _rightCands;
            bowCands.Clear();
            strCands.Clear();
            bowCands.Add(new GrabCandidate(GrabCandidateKind.GroundBow, 10, bowPos, true));
            strCands.Add(new GrabCandidate(GrabCandidateKind.WornQuiverArrow, 20, arrowStartPos, true));

            bowIn.GripValue = 0.85f;
            bowIn.GrabCandidates = bowCands;
            strIn.GripValue = 0.85f;
            strIn.GrabCandidates = strCands;
            StepByRole(bowHand, bowIn, strIn);

            bowCands.Clear();
            strCands.Clear();

            if (Controller.Session.GetConfiguredGripMode(bowHand) == GripMode.Toggle)
            {
                bowIn.GripValue = 0f;
            }

            if (Controller.Session.GetConfiguredGripMode(strHand) == GripMode.Toggle)
            {
                strIn.GripValue = 0f;
            }

            strIn.Position = restingNock;
            strIn.HasExplicitArrowPose = true;
            strIn.ArrowNockPosition = restingNock;
            strIn.ArrowForward = arrowForward;
            return StepByRole(bowHand, bowIn, strIn);
        }
    }
}

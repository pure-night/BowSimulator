using BowSimulator.Weapons;
using UnityEngine;

namespace BowSimulator.Tests.PlayMode.D5
{
    public sealed class D5ShotRecord
    {
        // 식별
        public D5RunGroup Group;
        public int TargetHz;
        public D5PoolState PoolState;
        public D5MotionState MotionState;
        public int ShotIndex;

        // 풀 이력
        public string ArrowObjectName;
        public int ArrowInstanceId;
        public int LaunchedArrowId;
        public int PoolCapacityBefore;
        public int PoolCapacityAfter;
        public int PoolAvailableBefore;
        public int RentCountForInstance;
        public bool IsForcedExpansion;

        // 프레임 F 무결성 및 실측 간격
        public int ReleaseFrameF;
        public int LeftSampleSeqId;
        public int RightSampleSeqId;
        public bool IsSampleSeqMatched;
        public int GameManagerUpdateCountOnF;
        public int WeaponStepCountOnF;
        public float ActualDeltaTimeOnF;
        public float ActualUnscaledDeltaTimeOnF;
        public float ActualDeltaTimeOnFPlus1;
        public float ActualUnscaledDeltaTimeOnFPlus1;
        public float MeasuredRigSpeedBeforeReleaseMps;

        // P1-1: F 직전(F-1) 및 F 실제 리그 변위·dt·속도·방향 검증 원자료
        public int RigFrameBeforeRelease = -1;
        public float RigDeltaTimeBeforeReleaseSeconds;
        public Vector3 RigDisplacementBeforeRelease;
        public float RigDisplacementBeforeReleaseMeters;
        public float RigSpeedBeforeReleaseMps;
        public Vector3 RigDirectionBeforeRelease;
        public float RigDirectionAngleErrorBeforeReleaseDeg;
        public bool IsRigMotionValidBeforeRelease;

        public int RigFrameOnF = -1;
        public float RigDeltaTimeOnFSeconds;
        public Vector3 RigDisplacementOnF;
        public float RigDisplacementOnFMeters;
        public float RigSpeedOnFMps;
        public Vector3 RigDirectionOnF;
        public float RigDirectionAngleErrorOnFDeg;
        public bool IsRigMotionValidOnF;

        // 04 §9.1·§9.2 장궁 독립 기준 및 F 자세 갱신/잔존
        public bool HasValidLongbowAnchors;
        public bool HasValidArrowAnchors;
        public NockSide SelectedNockSide;
        public bool HasLongbowSetDrawCalledOnF;
        public int LongbowLastSetDrawFrame;
        public float LongbowDrawMetersAtPlayRelease;
        public float WeaponShotDrawDistanceMeters;
        public float DrawResidualDeltaMeters;
        public Vector3 NockWorldN;
        public Vector3 RestWorldR;
        public Vector3 GripWorld;
        public Vector3 BowRootPosition;
        public Vector3 BowRootForward;
        public Vector3 NockToRestDirection;
        public float ArrowLengthL;
        public float ArrowScaledAxisLengthL;
        public float ArrowAxisAngleDeg;
        public float BowForwardToNockRestAngleDeg;
        public Vector3 IndependentReferenceTip;
        public bool IsNockedArrowUpdatedOnF;
        public int NockedArrowLastUpdateFrame = -1;
        public Vector3 NockedArrowFMinus1ResidualTip;
        public float NockedArrowTipVsRefMeters = float.NaN;
        public string NockedArrowObservationStatus;

        // P1-2: F-1 장전 실물 표본·프레임·대상 일치 원자료
        public bool HasValidNockedFMinus1Sample;
        public int NockedFMinus1ArrowInstanceId;
        public string NockedFMinus1ArrowObjectName;
        public int NockedFMinus1SampleCountBeforeLaunch;
        public Vector3 NockedFMinus1RootPosition;
        public Vector3 NockedFMinus1NockPosition;

        // 발사 원점 대조
        public Vector3 ShotTipPosition;
        public Vector3 ShotDirection;
        public float ShotSpeedMps;
        public Vector3 LaunchTipPosition;
        public Vector3 PostLaunchActualTipPosition;
        public float ShotTipVsIndependentRefMeters;
        public float PostLaunchTipVsIndependentRefMeters;
        public float ShotTipVsPostLaunchMeters;

        // 04 §9.3·§9.4 실행 순서 및 적분
        public bool HasAutoUpdateBeforeLaunchOnF;
        public bool HasAutoUpdateAfterLaunchOnF;
        public string OrderSummaryOnF;
        public int PhysicsStepsOnF;
        public int PhysicsStepsOnFPlus1;
        public string Step5msSeqOnF;
        public string Step5msSeqOnFPlus1;
        public float SimulatedTimeEndOfF;
        public float SimulatedTimeEndOfFPlus1;
        public int ImpactCountDuringCapture;
        public bool HasEndedBeforeInterpolation;
        public string InterpolationStatus;

        // 최초 이동 분리 판정 (1mm로 감추지 않음)
        public float StationaryNoiseFloorMeters;
        public float MovementDetectionThresholdMeters;
        public int FirstPhysicsMoveFrameOffset = -1;
        public float FirstPhysicsMoveMeters;
        public Vector3 FirstPhysicsMoveTip;
        public int FirstInterpolatedMoveFrameOffset = -1;
        public float FirstInterpolatedMoveMeters;
        public Vector3 FirstInterpolatedMoveTip;
        public int FirstRenderSubmissionMoveFrameOffset = -1;
        public float FirstRenderSubmissionMoveMeters;
        public Vector3 FirstRenderSubmissionMoveTip;
        public int RenderSubmissionCountOnF;
        public int GameCameraSubmissionsOnF;
        public int DuplicateGameSubmissionsOnF;
        public bool IsStereoEnabled;
        public string DisplayStatus;

        // 정지 대비 속도·방향 비교 (동일 Group/Hz/PoolState)
        public float SpeedDiffVsStationaryMps;
        public float DirectionAngleDiffVsStationaryDeg;

        // 수동 대조군 비교 (Auto 기준)
        public float DeltaTimeMismatchVsFixedMs;
        public int FirstPhysicsFrameDiffVsManualFixed;
        public int FirstPhysicsFrameDiffVsManualRepaired;
        public int FirstDisplayFrameDiffVsManualFixed;
        public int FirstDisplayFrameDiffVsManualRepaired;
        public float SpeedDiffVsManualFixedMps;
        public float SpeedDiffVsManualRepairedMps;
        public float DirectionDiffVsManualFixedDeg;
        public float DirectionDiffVsManualRepairedDeg;
        public float TipDiffVsManualFixedMeters;
        public float TipDiffVsManualRepairedMeters;

        // 기준선 별도 판정 (원값 은폐 금지)
        public bool HasExceeded1mmVsIndependentRef;
        public bool HasUnverifiedItem;
        public string BaselineJudgment;
        public string ViolationNotes;
    }
}

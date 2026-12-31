using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace BowSimulator.Tests.PlayMode.D5
{
    public static class D5MeasurementReportWriter
    {
        public const string DefaultOutputDirectory = @"D:\Bow\NEW\_work\QA\gate01-revision\d5";
        public const string OutputDirectoryEnvVar = "BOW_D5_OUTPUT_DIR";
        public const string MeasuredCommitShaEnvVar = "BOW_D5_MEASURED_SHA";
        public const string ParentCommitShaEnvVar = "BOW_D5_PARENT_SHA";
        public const string UnspecifiedShaValue = "UNSPECIFIED";

        public static string ResolveOutputDirectory()
        {
            string env = Environment.GetEnvironmentVariable(OutputDirectoryEnvVar);
            string dir = string.IsNullOrWhiteSpace(env) ? DefaultOutputDirectory : env.Trim();
            Directory.CreateDirectory(dir);
            return dir;
        }

        public static string ResolveMeasuredCommitSha()
        {
            return ResolveShaFromEnvironment(MeasuredCommitShaEnvVar);
        }

        public static string ResolveParentCommitSha()
        {
            return ResolveShaFromEnvironment(ParentCommitShaEnvVar);
        }

        private static string ResolveShaFromEnvironment(string envVarName)
        {
            string value = Environment.GetEnvironmentVariable(envVarName);
            return string.IsNullOrWhiteSpace(value) ? UnspecifiedShaValue : value.Trim();
        }

        public static void WriteAll(
            IReadOnlyList<D5ShotRecord> shots,
            IReadOnlyList<D5TimelineEvent> timelines,
            string renderProofSummary,
            float stationaryNoiseFloorMeters,
            int noiseSampleCount,
            int totalRenderContexts,
            int totalMainCameraSubmissions,
            string outputDirectory)
        {
            Directory.CreateDirectory(outputDirectory);
            string measuredSha = ResolveMeasuredCommitSha();
            string parentSha = ResolveParentCommitSha();

            WriteShotsCsv(shots, Path.Combine(outputDirectory, "d5-shots.csv"));
            WriteTimelinesCsv(timelines, Path.Combine(outputDirectory, "d5-timelines.csv"));
            WriteRenderEnvironmentJson(
                measuredSha,
                parentSha,
                renderProofSummary,
                stationaryNoiseFloorMeters,
                noiseSampleCount,
                totalRenderContexts,
                totalMainCameraSubmissions,
                Path.Combine(outputDirectory, "d5-render-noise.json"));
            WriteMarkdownReport(
                shots,
                measuredSha,
                parentSha,
                renderProofSummary,
                stationaryNoiseFloorMeters,
                noiseSampleCount,
                totalRenderContexts,
                totalMainCameraSubmissions,
                Path.Combine(outputDirectory, "d5-baseline-report.md"));
        }

        private static void WriteShotsCsv(IReadOnlyList<D5ShotRecord> shots, string path)
        {
            var sb = new StringBuilder(655360);
            sb.AppendLine(
                "Group,TargetHz,PoolState,MotionState,ShotIndex," +
                "ArrowObjectName,ArrowInstanceId,LaunchedArrowId,PoolCapacityBefore,PoolCapacityAfter,PoolAvailableBefore,RentCountForInstance,WasForcedExpansion," +
                "ReleaseFrameF,LeftSampleSeqId,RightSampleSeqId,SampleSeqMatched,GameManagerUpdateCountOnF,WeaponStepCountOnF," +
                "ActualDeltaTimeOnF_ms,ActualUnscaledDeltaTimeOnF_ms,ActualDeltaTimeOnFPlus1_ms,ActualUnscaledDeltaTimeOnFPlus1_ms,MeasuredRigSpeedBeforeReleaseMps," +
                "HasValidLongbowAnchors,HasValidArrowAnchors,SelectedNockSide,LongbowSetDrawCalledOnF,LongbowLastSetDrawFrame," +
                "LongbowDrawMetersAtPlayRelease,WeaponShotDrawDistanceMeters,DrawResidualDeltaMeters," +
                "NockN_x,NockN_y,NockN_z,RestR_x,RestR_y,RestR_z,Grip_x,Grip_y,Grip_z," +
                "BowRootPos_x,BowRootPos_y,BowRootPos_z,BowForward_x,BowForward_y,BowForward_z," +
                "NockToRestDir_x,NockToRestDir_y,NockToRestDir_z," +
                "ArrowLengthL_m,ArrowScaledAxisLengthL_m,ArrowAxisAngleDeg,BowForwardToNockRestAngleDeg," +
                "IndependentRefTip_x,IndependentRefTip_y,IndependentRefTip_z," +
                "NockedArrowUpdatedOnF,NockedArrowLastUpdateFrame,NockedArrowTipVsRef_mm,NockedArrowObservationStatus," +
                "NockedFMinus1ResidualTip_x,NockedFMinus1ResidualTip_y,NockedFMinus1ResidualTip_z," +
                "ShotTip_x,ShotTip_y,ShotTip_z,ShotDir_x,ShotDir_y,ShotDir_z,ShotSpeedMps," +
                "LaunchTip_x,LaunchTip_y,LaunchTip_z,PostLaunchTip_x,PostLaunchTip_y,PostLaunchTip_z," +
                "ShotTipVsIndependentRef_mm,PostLaunchTipVsIndependentRef_mm,ShotTipVsPostLaunch_mm," +
                "AutoUpdateRanOnFBeforeLaunch,AutoUpdateRanOnFAfterLaunch,PhysicsStepsOnF,PhysicsStepsOnFPlus1," +
                "Step5msSeqOnF,Step5msSeqOnFPlus1,SimulatedTimeEndOfF_ms,SimulatedTimeEndOfFPlus1_ms," +
                "ImpactCountDuringCapture,EndedBeforeInterpolation,InterpolationStatus," +
                "StationaryNoiseFloor_mm,MovementDetectionThreshold_mm," +
                "FirstPhysicsMoveOffset,FirstPhysicsMove_mm,FirstPhysicsMoveTip_x,FirstPhysicsMoveTip_y,FirstPhysicsMoveTip_z," +
                "FirstInterpolatedMoveOffset,FirstInterpolatedMove_mm,FirstInterpolatedMoveTip_x,FirstInterpolatedMoveTip_y,FirstInterpolatedMoveTip_z," +
                "FirstRenderSubmissionMoveOffset,FirstRenderSubmissionMove_mm,FirstRenderSubmissionMoveTip_x,FirstRenderSubmissionMoveTip_y,FirstRenderSubmissionMoveTip_z," +
                "RenderSubmissionCountOnF,GameCameraSubmissionsOnF,DuplicateGameSubmissionsOnF,StereoEnabled,DisplayStatus," +
                "SpeedDiffVsStationaryMps,DirectionAngleDiffVsStationaryDeg," +
                "DeltaTimeMismatchVsFixed_ms,FirstPhysicsFrameDiffVsManualFixed,FirstPhysicsFrameDiffVsManualRepaired," +
                "FirstDisplayFrameDiffVsManualFixed,FirstDisplayFrameDiffVsManualRepaired," +
                "SpeedDiffVsManualFixedMps,SpeedDiffVsManualRepairedMps,DirectionDiffVsManualFixedDeg,DirectionDiffVsManualRepairedDeg," +
                "TipDiffVsManualFixed_mm,TipDiffVsManualRepaired_mm," +
                "Exceeds1mmVsIndependentRef,HasUnverifiedItem,BaselineJudgment,ViolationNotes,OrderSummaryOnF," +
                "RigFrameBeforeRelease,RigDeltaTimeBeforeRelease_ms,RigDispBeforeRelease_x,RigDispBeforeRelease_y,RigDispBeforeRelease_z,RigDispBeforeRelease_m," +
                "RigSpeedBeforeReleaseMps,RigDirBeforeRelease_x,RigDirBeforeRelease_y,RigDirBeforeRelease_z,RigDirAngleErrBeforeReleaseDeg,IsRigMotionValidBeforeRelease," +
                "RigFrameOnF,RigDeltaTimeOnF_ms,RigDispOnF_x,RigDispOnF_y,RigDispOnF_z,RigDispOnF_m," +
                "RigSpeedOnFMps,RigDirOnF_x,RigDirOnF_y,RigDirOnF_z,RigDirAngleErrOnFDeg,IsRigMotionValidOnF," +
                "HasValidNockedFMinus1Sample,NockedFMinus1ArrowInstanceId,NockedFMinus1ArrowObjectName,NockedFMinus1SampleCountBeforeLaunch," +
                "NockedFMinus1RootPos_x,NockedFMinus1RootPos_y,NockedFMinus1RootPos_z,NockedFMinus1NockPos_x,NockedFMinus1NockPos_y,NockedFMinus1NockPos_z");

            CultureInfo inv = CultureInfo.InvariantCulture;
            for (int i = 0; i < shots.Count; i++)
            {
                D5ShotRecord s = shots[i];
                sb.Append(s.Group).Append(',')
                    .Append(s.TargetHz).Append(',')
                    .Append(s.PoolState).Append(',')
                    .Append(s.MotionState).Append(',')
                    .Append(s.ShotIndex).Append(',')
                    .Append(Csv(s.ArrowObjectName)).Append(',')
                    .Append(s.ArrowInstanceId).Append(',')
                    .Append(s.LaunchedArrowId).Append(',')
                    .Append(s.PoolCapacityBefore).Append(',')
                    .Append(s.PoolCapacityAfter).Append(',')
                    .Append(s.PoolAvailableBefore).Append(',')
                    .Append(s.RentCountForInstance).Append(',')
                    .Append(s.IsForcedExpansion).Append(',')
                    .Append(s.ReleaseFrameF).Append(',')
                    .Append(s.LeftSampleSeqId).Append(',')
                    .Append(s.RightSampleSeqId).Append(',')
                    .Append(s.IsSampleSeqMatched).Append(',')
                    .Append(s.GameManagerUpdateCountOnF).Append(',')
                    .Append(s.WeaponStepCountOnF).Append(',')
                    .Append((s.ActualDeltaTimeOnF * 1000f).ToString("F4", inv)).Append(',')
                    .Append((s.ActualUnscaledDeltaTimeOnF * 1000f).ToString("F4", inv)).Append(',')
                    .Append((s.ActualDeltaTimeOnFPlus1 * 1000f).ToString("F4", inv)).Append(',')
                    .Append((s.ActualUnscaledDeltaTimeOnFPlus1 * 1000f).ToString("F4", inv)).Append(',')
                    .Append(s.MeasuredRigSpeedBeforeReleaseMps.ToString("F4", inv)).Append(',')
                    .Append(s.HasValidLongbowAnchors).Append(',')
                    .Append(s.HasValidArrowAnchors).Append(',')
                    .Append(s.SelectedNockSide).Append(',')
                    .Append(s.HasLongbowSetDrawCalledOnF).Append(',')
                    .Append(s.LongbowLastSetDrawFrame).Append(',')
                    .Append(s.LongbowDrawMetersAtPlayRelease.ToString("F6", inv)).Append(',')
                    .Append(s.WeaponShotDrawDistanceMeters.ToString("F6", inv)).Append(',')
                    .Append(s.DrawResidualDeltaMeters.ToString("F6", inv)).Append(',')
                    .Append(Vec3Csv(s.NockWorldN, inv)).Append(',')
                    .Append(Vec3Csv(s.RestWorldR, inv)).Append(',')
                    .Append(Vec3Csv(s.GripWorld, inv)).Append(',')
                    .Append(Vec3Csv(s.BowRootPosition, inv)).Append(',')
                    .Append(Vec3Csv(s.BowRootForward, inv)).Append(',')
                    .Append(Vec3Csv(s.NockToRestDirection, inv)).Append(',')
                    .Append(s.ArrowLengthL.ToString("F7", inv)).Append(',')
                    .Append(s.ArrowScaledAxisLengthL.ToString("F7", inv)).Append(',')
                    .Append(s.ArrowAxisAngleDeg.ToString("F6", inv)).Append(',')
                    .Append(s.BowForwardToNockRestAngleDeg.ToString("F6", inv)).Append(',')
                    .Append(Vec3Csv(s.IndependentReferenceTip, inv)).Append(',')
                    .Append(s.IsNockedArrowUpdatedOnF).Append(',')
                    .Append(s.NockedArrowLastUpdateFrame).Append(',')
                    .Append(FmtMm(s.NockedArrowTipVsRefMeters, inv)).Append(',')
                    .Append(Csv(s.NockedArrowObservationStatus)).Append(',')
                    .Append(Vec3Csv(s.NockedArrowFMinus1ResidualTip, inv)).Append(',')
                    .Append(Vec3Csv(s.ShotTipPosition, inv)).Append(',')
                    .Append(Vec3Csv(s.ShotDirection, inv)).Append(',')
                    .Append(s.ShotSpeedMps.ToString("F6", inv)).Append(',')
                    .Append(Vec3Csv(s.LaunchTipPosition, inv)).Append(',')
                    .Append(Vec3Csv(s.PostLaunchActualTipPosition, inv)).Append(',')
                    .Append(FmtMm(s.ShotTipVsIndependentRefMeters, inv)).Append(',')
                    .Append(FmtMm(s.PostLaunchTipVsIndependentRefMeters, inv)).Append(',')
                    .Append(FmtMm(s.ShotTipVsPostLaunchMeters, inv)).Append(',')
                    .Append(s.HasAutoUpdateBeforeLaunchOnF).Append(',')
                    .Append(s.HasAutoUpdateAfterLaunchOnF).Append(',')
                    .Append(s.PhysicsStepsOnF).Append(',')
                    .Append(s.PhysicsStepsOnFPlus1).Append(',')
                    .Append(Csv(s.Step5msSeqOnF)).Append(',')
                    .Append(Csv(s.Step5msSeqOnFPlus1)).Append(',')
                    .Append((s.SimulatedTimeEndOfF * 1000f).ToString("F4", inv)).Append(',')
                    .Append((s.SimulatedTimeEndOfFPlus1 * 1000f).ToString("F4", inv)).Append(',')
                    .Append(s.ImpactCountDuringCapture).Append(',')
                    .Append(s.HasEndedBeforeInterpolation).Append(',')
                    .Append(Csv(s.InterpolationStatus)).Append(',')
                    .Append(FmtMm(s.StationaryNoiseFloorMeters, inv)).Append(',')
                    .Append(FmtMm(s.MovementDetectionThresholdMeters, inv)).Append(',')
                    .Append(s.FirstPhysicsMoveFrameOffset).Append(',')
                    .Append(FmtMm(s.FirstPhysicsMoveMeters, inv)).Append(',')
                    .Append(Vec3Csv(s.FirstPhysicsMoveTip, inv)).Append(',')
                    .Append(s.FirstInterpolatedMoveFrameOffset).Append(',')
                    .Append(FmtMm(s.FirstInterpolatedMoveMeters, inv)).Append(',')
                    .Append(Vec3Csv(s.FirstInterpolatedMoveTip, inv)).Append(',')
                    .Append(s.FirstRenderSubmissionMoveFrameOffset).Append(',')
                    .Append(FmtMm(s.FirstRenderSubmissionMoveMeters, inv)).Append(',')
                    .Append(Vec3Csv(s.FirstRenderSubmissionMoveTip, inv)).Append(',')
                    .Append(s.RenderSubmissionCountOnF).Append(',')
                    .Append(s.GameCameraSubmissionsOnF).Append(',')
                    .Append(s.DuplicateGameSubmissionsOnF).Append(',')
                    .Append(s.IsStereoEnabled).Append(',')
                    .Append(Csv(s.DisplayStatus)).Append(',')
                    .Append(s.SpeedDiffVsStationaryMps.ToString("F6", inv)).Append(',')
                    .Append(s.DirectionAngleDiffVsStationaryDeg.ToString("F6", inv)).Append(',')
                    .Append(s.DeltaTimeMismatchVsFixedMs.ToString("F4", inv)).Append(',')
                    .Append(s.FirstPhysicsFrameDiffVsManualFixed).Append(',')
                    .Append(s.FirstPhysicsFrameDiffVsManualRepaired).Append(',')
                    .Append(s.FirstDisplayFrameDiffVsManualFixed).Append(',')
                    .Append(s.FirstDisplayFrameDiffVsManualRepaired).Append(',')
                    .Append(s.SpeedDiffVsManualFixedMps.ToString("F6", inv)).Append(',')
                    .Append(s.SpeedDiffVsManualRepairedMps.ToString("F6", inv)).Append(',')
                    .Append(s.DirectionDiffVsManualFixedDeg.ToString("F6", inv)).Append(',')
                    .Append(s.DirectionDiffVsManualRepairedDeg.ToString("F6", inv)).Append(',')
                    .Append(FmtMm(s.TipDiffVsManualFixedMeters, inv)).Append(',')
                    .Append(FmtMm(s.TipDiffVsManualRepairedMeters, inv)).Append(',')
                    .Append(s.HasExceeded1mmVsIndependentRef).Append(',')
                    .Append(s.HasUnverifiedItem).Append(',')
                    .Append(Csv(s.BaselineJudgment)).Append(',')
                    .Append(Csv(s.ViolationNotes)).Append(',')
                    .Append(Csv(s.OrderSummaryOnF)).Append(',')
                    .Append(s.RigFrameBeforeRelease).Append(',')
                    .Append((s.RigDeltaTimeBeforeReleaseSeconds * 1000f).ToString("F4", inv)).Append(',')
                    .Append(Vec3Csv(s.RigDisplacementBeforeRelease, inv)).Append(',')
                    .Append(s.RigDisplacementBeforeReleaseMeters.ToString("F7", inv)).Append(',')
                    .Append(s.RigSpeedBeforeReleaseMps.ToString("F6", inv)).Append(',')
                    .Append(Vec3Csv(s.RigDirectionBeforeRelease, inv)).Append(',')
                    .Append(s.RigDirectionAngleErrorBeforeReleaseDeg.ToString("F6", inv)).Append(',')
                    .Append(s.IsRigMotionValidBeforeRelease).Append(',')
                    .Append(s.RigFrameOnF).Append(',')
                    .Append((s.RigDeltaTimeOnFSeconds * 1000f).ToString("F4", inv)).Append(',')
                    .Append(Vec3Csv(s.RigDisplacementOnF, inv)).Append(',')
                    .Append(s.RigDisplacementOnFMeters.ToString("F7", inv)).Append(',')
                    .Append(s.RigSpeedOnFMps.ToString("F6", inv)).Append(',')
                    .Append(Vec3Csv(s.RigDirectionOnF, inv)).Append(',')
                    .Append(s.RigDirectionAngleErrorOnFDeg.ToString("F6", inv)).Append(',')
                    .Append(s.IsRigMotionValidOnF).Append(',')
                    .Append(s.HasValidNockedFMinus1Sample).Append(',')
                    .Append(s.NockedFMinus1ArrowInstanceId).Append(',')
                    .Append(Csv(s.NockedFMinus1ArrowObjectName)).Append(',')
                    .Append(s.NockedFMinus1SampleCountBeforeLaunch).Append(',')
                    .Append(Vec3Csv(s.NockedFMinus1RootPosition, inv)).Append(',')
                    .Append(Vec3Csv(s.NockedFMinus1NockPosition, inv))
                    .AppendLine();
            }

            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        }

        private static void WriteTimelinesCsv(IReadOnlyList<D5TimelineEvent> timelines, string path)
        {
            var sb = new StringBuilder(131072);
            sb.AppendLine(
                "Seq,TimestampMs,FrameCount,DeltaTime_ms,UnscaledDeltaTime_ms,Kind,ArrowInstanceId,SimulatedFlightTime_ms," +
                "TipX,TipY,TipZ,RenderTipX,RenderTipY,RenderTipZ,Displacement_mm,StepIndex,Alpha," +
                "CameraName,CameraType,StereoEnabled,StereoTargetEye,SubmissionIndexInFrame,Note");

            CultureInfo inv = CultureInfo.InvariantCulture;
            for (int i = 0; i < timelines.Count; i++)
            {
                D5TimelineEvent e = timelines[i];
                sb.Append(e.Seq).Append(',')
                    .Append(e.TimestampMs.ToString("F4", inv)).Append(',')
                    .Append(e.FrameCount).Append(',')
                    .Append((e.DeltaTime * 1000f).ToString("F4", inv)).Append(',')
                    .Append((e.UnscaledDeltaTime * 1000f).ToString("F4", inv)).Append(',')
                    .Append(e.Kind).Append(',')
                    .Append(e.ArrowInstanceId).Append(',')
                    .Append((e.SimulatedFlightTime * 1000f).ToString("F4", inv)).Append(',')
                    .Append(e.TipWorldPosition.x.ToString("F6", inv)).Append(',')
                    .Append(e.TipWorldPosition.y.ToString("F6", inv)).Append(',')
                    .Append(e.TipWorldPosition.z.ToString("F6", inv)).Append(',')
                    .Append(e.RenderMatrixTipPosition.x.ToString("F6", inv)).Append(',')
                    .Append(e.RenderMatrixTipPosition.y.ToString("F6", inv)).Append(',')
                    .Append(e.RenderMatrixTipPosition.z.ToString("F6", inv)).Append(',')
                    .Append((e.DisplacementMeters * 1000f).ToString("F6", inv)).Append(',')
                    .Append(e.StepIndex).Append(',')
                    .Append(e.Alpha.ToString("F6", inv)).Append(',')
                    .Append(Csv(e.CameraName)).Append(',')
                    .Append(e.CameraType).Append(',')
                    .Append(e.IsStereoEnabled).Append(',')
                    .Append(e.StereoTargetEye).Append(',')
                    .Append(e.SubmissionIndexInFrame).Append(',')
                    .Append(Csv(e.Note))
                    .AppendLine();
            }

            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        }

        private static void WriteRenderEnvironmentJson(
            string measuredCommitSha,
            string parentCommitSha,
            string renderProofSummary,
            float stationaryNoiseFloorMeters,
            int noiseSampleCount,
            int totalRenderContexts,
            int totalMainCameraSubmissions,
            string path)
        {
            CultureInfo inv = CultureInfo.InvariantCulture;
            string json = "{\n" +
                $"  \"measuredCommitSha\": \"{JsonEscape(measuredCommitSha)}\",\n" +
                $"  \"measuredCommitShaEnvVar\": \"{MeasuredCommitShaEnvVar}\",\n" +
                $"  \"parentCommitSha\": \"{JsonEscape(parentCommitSha)}\",\n" +
                $"  \"parentCommitShaEnvVar\": \"{ParentCommitShaEnvVar}\",\n" +
                $"  \"unityVersion\": \"{JsonEscape(Application.unityVersion)}\",\n" +
                $"  \"graphicsDeviceType\": \"{JsonEscape(SystemInfo.graphicsDeviceType.ToString())}\",\n" +
                $"  \"graphicsDeviceName\": \"{JsonEscape(SystemInfo.graphicsDeviceName)}\",\n" +
                $"  \"renderPipeline\": \"{JsonEscape(GraphicsSettings.currentRenderPipeline != null ? GraphicsSettings.currentRenderPipeline.name : "BuiltIn")}\",\n" +
                $"  \"stationaryNoiseFloorMeters\": {stationaryNoiseFloorMeters.ToString("E6", inv)},\n" +
                $"  \"stationaryNoiseFloorMm\": {(stationaryNoiseFloorMeters * 1000f).ToString("F6", inv)},\n" +
                $"  \"noiseSampleCount\": {noiseSampleCount},\n" +
                $"  \"totalRenderContextSubmissions\": {totalRenderContexts},\n" +
                $"  \"totalMainCameraSubmissions\": {totalMainCameraSubmissions},\n" +
                $"  \"renderProofSummary\": \"{JsonEscape(renderProofSummary)}\"\n" +
                "}\n";
            File.WriteAllText(path, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }

        private static void WriteMarkdownReport(
            IReadOnlyList<D5ShotRecord> shots,
            string measuredCommitSha,
            string parentCommitSha,
            string renderProofSummary,
            float stationaryNoiseFloorMeters,
            int noiseSampleCount,
            int totalRenderContexts,
            int totalMainCameraSubmissions,
            string path)
        {
            CultureInfo inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder(32768);
            sb.AppendLine("# Gate 01 D5 기준선 측정 보고서");
            sb.AppendLine();
            sb.AppendLine("## 0. 측정 대상 및 비교 기준 커밋");
            sb.AppendLine($"- 실제 측정 대상 커밋 SHA (`{MeasuredCommitShaEnvVar}`): `{measuredCommitSha}`{(measuredCommitSha == UnspecifiedShaValue ? " (환경변수 미지정 — 임의 SHA 대체 금지)" : string.Empty)}");
            sb.AppendLine($"- 비교 기준 부모 커밋 SHA (`{ParentCommitShaEnvVar}`): `{parentCommitSha}`{(parentCommitSha == UnspecifiedShaValue ? " (환경변수 미지정 — 임의 SHA 대체 금지)" : string.Empty)}");
            sb.AppendLine($"- 출력 경로 환경변수: `{OutputDirectoryEnvVar}`");
            sb.AppendLine();
            sb.AppendLine("## 1. 그래픽 렌더 및 정지 노이즈 바닥 확인");
            sb.AppendLine($"- GraphicsDeviceType: `{SystemInfo.graphicsDeviceType}` (`{SystemInfo.graphicsDeviceName}`)");
            sb.AppendLine($"- RenderPipeline: `{(GraphicsSettings.currentRenderPipeline != null ? GraphicsSettings.currentRenderPipeline.name : "BuiltIn")}`");
            sb.AppendLine($"- 총 RenderContext 제출: `{totalRenderContexts}`, MainCamera 제출: `{totalMainCameraSubmissions}`");
            sb.AppendLine($"- 정지 노이즈 바닥 (`StationaryNoiseFloor`): `{(stationaryNoiseFloorMeters * 1000f).ToString("F6", inv)} mm` (표본 `{noiseSampleCount}` 프레임)");
            sb.AppendLine($"- 렌더 픽셀 검증: {renderProofSummary}");
            sb.AppendLine();

            int autoCount = 0;
            int manualFixedCount = 0;
            int manualRepairedCount = 0;
            int exceed1mmAuto = 0;
            int exceed1mmAll = 0;
            int unverifiedCount = 0;
            int setDrawCalledOnF = 0;
            int nockedUpdatedOnF = 0;
            int validNockedFMinus1All = 0;
            int validRigBeforeAll = 0;
            int validRigOnFAll = 0;
            int autoUpdateBeforeLaunchOnF = 0;
            int autoUpdateAfterLaunchOnF = 0;
            int firstPhysOnFAuto = 0;
            int firstPhysOnFPlus1Auto = 0;
            int firstInterpMissingAll = 0;
            int earlyImpactAll = 0;
            int firstRenderOnFAuto = 0;
            int firstRenderOnFPlus1Auto = 0;
            float maxShotRefDiffMmAuto = 0f;
            float maxPostLaunchRefDiffMmAuto = 0f;
            float maxSpeedDiffVsStationaryAuto = 0f;
            float maxDirDiffVsStationaryAuto = 0f;
            float maxDrawResidualMmAuto = 0f;
            float minMovingSpeedBefore = float.PositiveInfinity;
            float maxMovingSpeedBefore = 0f;
            float minMovingSpeedOnF = float.PositiveInfinity;
            float maxMovingSpeedOnF = 0f;
            float maxMovingAngleErrBefore = 0f;
            float maxMovingAngleErrOnF = 0f;
            float maxStationarySpeedBefore = 0f;
            float maxStationarySpeedOnF = 0f;

            for (int i = 0; i < shots.Count; i++)
            {
                D5ShotRecord s = shots[i];
                if (s.HasExceeded1mmVsIndependentRef) exceed1mmAll++;
                if (s.HasUnverifiedItem) unverifiedCount++;
                if (s.FirstInterpolatedMoveFrameOffset < 0) firstInterpMissingAll++;
                if (s.ImpactCountDuringCapture > 0 || s.HasEndedBeforeInterpolation) earlyImpactAll++;
                if (s.HasLongbowSetDrawCalledOnF) setDrawCalledOnF++;
                if (s.IsNockedArrowUpdatedOnF) nockedUpdatedOnF++;
                if (s.HasValidNockedFMinus1Sample) validNockedFMinus1All++;
                if (s.IsRigMotionValidBeforeRelease) validRigBeforeAll++;
                if (s.IsRigMotionValidOnF) validRigOnFAll++;

                if (s.MotionState == D5MotionState.Stationary)
                {
                    maxStationarySpeedBefore = Mathf.Max(maxStationarySpeedBefore, s.RigSpeedBeforeReleaseMps);
                    maxStationarySpeedOnF = Mathf.Max(maxStationarySpeedOnF, s.RigSpeedOnFMps);
                }
                else
                {
                    minMovingSpeedBefore = Mathf.Min(minMovingSpeedBefore, s.RigSpeedBeforeReleaseMps);
                    maxMovingSpeedBefore = Mathf.Max(maxMovingSpeedBefore, s.RigSpeedBeforeReleaseMps);
                    minMovingSpeedOnF = Mathf.Min(minMovingSpeedOnF, s.RigSpeedOnFMps);
                    maxMovingSpeedOnF = Mathf.Max(maxMovingSpeedOnF, s.RigSpeedOnFMps);
                    maxMovingAngleErrBefore = Mathf.Max(maxMovingAngleErrBefore, s.RigDirectionAngleErrorBeforeReleaseDeg);
                    maxMovingAngleErrOnF = Mathf.Max(maxMovingAngleErrOnF, s.RigDirectionAngleErrorOnFDeg);
                }

                if (s.Group == D5RunGroup.Auto)
                {
                    autoCount++;
                    if (s.HasExceeded1mmVsIndependentRef) exceed1mmAuto++;
                    if (s.HasAutoUpdateBeforeLaunchOnF) autoUpdateBeforeLaunchOnF++;
                    if (s.HasAutoUpdateAfterLaunchOnF) autoUpdateAfterLaunchOnF++;
                    if (s.FirstPhysicsMoveFrameOffset == 0) firstPhysOnFAuto++;
                    else if (s.FirstPhysicsMoveFrameOffset == 1) firstPhysOnFPlus1Auto++;
                    if (s.FirstRenderSubmissionMoveFrameOffset == 0) firstRenderOnFAuto++;
                    else if (s.FirstRenderSubmissionMoveFrameOffset == 1) firstRenderOnFPlus1Auto++;

                    if (!float.IsNaN(s.ShotTipVsIndependentRefMeters))
                        maxShotRefDiffMmAuto = Mathf.Max(maxShotRefDiffMmAuto, s.ShotTipVsIndependentRefMeters * 1000f);
                    if (!float.IsNaN(s.PostLaunchTipVsIndependentRefMeters))
                        maxPostLaunchRefDiffMmAuto = Mathf.Max(maxPostLaunchRefDiffMmAuto, s.PostLaunchTipVsIndependentRefMeters * 1000f);
                    maxSpeedDiffVsStationaryAuto = Mathf.Max(maxSpeedDiffVsStationaryAuto, Mathf.Abs(s.SpeedDiffVsStationaryMps));
                    maxDirDiffVsStationaryAuto = Mathf.Max(maxDirDiffVsStationaryAuto, s.DirectionAngleDiffVsStationaryDeg);
                    maxDrawResidualMmAuto = Mathf.Max(maxDrawResidualMmAuto, s.DrawResidualDeltaMeters * 1000f);
                }
                else if (s.Group == D5RunGroup.ManualFixed)
                {
                    manualFixedCount++;
                }
                else
                {
                    manualRepairedCount++;
                }
            }

            sb.AppendLine("## 2. 전체 요약 (원값과 별도 판정)");
            sb.AppendLine($"- 총 측정 발수: `{shots.Count}` (Auto `{autoCount}` / ManualFixed `{manualFixedCount}` / ManualRepaired `{manualRepairedCount}`)");
            sb.AppendLine($"- P1-1 이동 조건 검증 (F-1 / F): 유효 `{validRigBeforeAll}/{shots.Count}` (F-1), `{validRigOnFAll}/{shots.Count}` (F) — 정지 최대속도 F-1=`{maxStationarySpeedBefore.ToString("F6", inv)}` / F=`{maxStationarySpeedOnF.ToString("F6", inv)}` m/s, 이동 속도범위 F-1=`[{(float.IsInfinity(minMovingSpeedBefore) ? 0f : minMovingSpeedBefore).ToString("F4", inv)}..{maxMovingSpeedBefore.ToString("F4", inv)}]` / F=`[{(float.IsInfinity(minMovingSpeedOnF) ? 0f : minMovingSpeedOnF).ToString("F4", inv)}..{maxMovingSpeedOnF.ToString("F4", inv)}]` m/s, 최대 방향각오차 F-1=`{maxMovingAngleErrBefore.ToString("F5", inv)}` / F=`{maxMovingAngleErrOnF.ToString("F5", inv)}` deg");
            sb.AppendLine($"- P1-2 장전 실물 기록: F 갱신 `{nockedUpdatedOnF}/{shots.Count}` (미갱신 건 `NaN` 원값 보존, F-1 대체 금지), 직전 F-1 실제 표본·프레임·대상 일치 `{validNockedFMinus1All}/{shots.Count}`");
            sb.AppendLine($"- 독립 기준 촉(`N + normalize(R-N)*L`) 1mm 초과: Auto `{exceed1mmAuto}/{autoCount}`, 전체 `{exceed1mmAll}/{shots.Count}` (Auto 최대 Shot차 `{maxShotRefDiffMmAuto.ToString("F4", inv)} mm`, PostLaunch차 `{maxPostLaunchRefDiffMmAuto.ToString("F4", inv)} mm`)");
            sb.AppendLine($"- F 프레임 `LongbowVisual.SetDraw` 호출 건수: `{setDrawCalledOnF}/{shots.Count}` (Auto 최대 당김 잔존차 `{maxDrawResidualMmAuto.ToString("F4", inv)} mm`)");
            sb.AppendLine($"- Auto `ArrowFlightController.Update` F 실행 순서: Launch 전 `{autoUpdateBeforeLaunchOnF}/{autoCount}`, Launch 후 `{autoUpdateAfterLaunchOnF}/{autoCount}`");
            sb.AppendLine($"- Auto 최초 물리 이동 F차: `F+0`=`{firstPhysOnFAuto}`, `F+1`=`{firstPhysOnFPlus1Auto}` / 최초 렌더 제출 이동 F차: `F+0`=`{firstRenderOnFAuto}`, `F+1`=`{firstRenderOnFPlus1Auto}`");
            sb.AppendLine($"- Auto 이동(2m/s 4방향) vs 정지 최대 차이: 초속 `{maxSpeedDiffVsStationaryAuto.ToString("F5", inv)} m/s`, 방향 `{maxDirDiffVsStationaryAuto.ToString("F5", inv)} deg`");
            sb.AppendLine($"- 관측 중 조기 충돌/보간 미관측(`FirstInterpolatedMoveOffset < 0`): 조기충돌 `{earlyImpactAll}/{shots.Count}`, 보간미관측 `{firstInterpMissingAll}/{shots.Count}`");
            sb.AppendLine($"- 미확인(`HasUnverifiedItem`) 건수: `{unverifiedCount}/{shots.Count}`");
            sb.AppendLine($"- 재검산 원자료: `d5-shots.csv`에 전 `{shots.Count}`발의 원벡터(`N/R/L`, `Grip`, `BowRootPos/Forward`, `N->R`, `IndependentRefTip`, `ShotTip/Dir`, `LaunchTip`, `PostLaunchTip`, `ResidualTip`, F-1/F 실제 리그 변위·dt·속도·방향, F-1 장전 실물 식별자·루트·오늬 좌표, 최초 물리/보간/렌더 촉 좌표, `Step5msSeqOnF/F+1`)를 기록했으며, `d5-timelines.csv`에 전 `{shots.Count}`발의 이벤트·5ms 순번 타임라인을 보존함.");
            sb.AppendLine();

            sb.AppendLine("## 3. 조건별 결과표 (Auto vs ManualFixed vs ManualRepaired)");
            sb.AppendLine("| Group | Hz | Pool | Motion | N | 실측 dt(F) ms | 실측 unscaledDt(F) ms | 최대 촉차(mm) | >1mm | SetDraw(F) | 최초물리 F차 | 최초보간 F차 | 최초렌더 F차 | Update순서(F전/후) | 정지대비 Δv(m/s) | 정지대비 Δ각(deg) | 미확인 | 별도판정 |");
            sb.AppendLine("| --- | ---: | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- | --- | --- | ---: | ---: | ---: | --- |");

            var groups = new Dictionary<string, List<D5ShotRecord>>();
            var keys = new List<string>();
            for (int i = 0; i < shots.Count; i++)
            {
                D5ShotRecord s = shots[i];
                string key = $"{s.Group}|{s.TargetHz}|{s.PoolState}|{s.MotionState}";
                if (!groups.TryGetValue(key, out List<D5ShotRecord> list))
                {
                    list = new List<D5ShotRecord>(5);
                    groups[key] = list;
                    keys.Add(key);
                }
                list.Add(s);
            }

            for (int k = 0; k < keys.Count; k++)
            {
                List<D5ShotRecord> list = groups[keys[k]];
                D5ShotRecord first = list[0];
                float avgDt = 0f;
                float avgUnscaled = 0f;
                float maxTipMm = 0f;
                int gt1mm = 0;
                int setDrawCnt = 0;
                int beforeCnt = 0;
                int afterCnt = 0;
                float maxDv = 0f;
                float maxDang = 0f;
                int unvCnt = 0;
                var physOffsets = new HashSet<int>();
                var interpOffsets = new HashSet<int>();
                var renderOffsets = new HashSet<int>();
                bool hasAnyViolation = false;

                for (int i = 0; i < list.Count; i++)
                {
                    D5ShotRecord s = list[i];
                    avgDt += s.ActualDeltaTimeOnF * 1000f;
                    avgUnscaled += s.ActualUnscaledDeltaTimeOnF * 1000f;
                    if (!float.IsNaN(s.ShotTipVsIndependentRefMeters))
                        maxTipMm = Mathf.Max(maxTipMm, s.ShotTipVsIndependentRefMeters * 1000f);
                    if (s.HasExceeded1mmVsIndependentRef) gt1mm++;
                    if (s.HasLongbowSetDrawCalledOnF) setDrawCnt++;
                    if (s.HasAutoUpdateBeforeLaunchOnF) beforeCnt++;
                    if (s.HasAutoUpdateAfterLaunchOnF) afterCnt++;
                    maxDv = Mathf.Max(maxDv, Mathf.Abs(s.SpeedDiffVsStationaryMps));
                    maxDang = Mathf.Max(maxDang, s.DirectionAngleDiffVsStationaryDeg);
                    if (s.HasUnverifiedItem) unvCnt++;
                    physOffsets.Add(s.FirstPhysicsMoveFrameOffset);
                    interpOffsets.Add(s.FirstInterpolatedMoveFrameOffset);
                    renderOffsets.Add(s.FirstRenderSubmissionMoveFrameOffset);
                    if (s.BaselineJudgment != "PASS") hasAnyViolation = true;
                }

                avgDt /= list.Count;
                avgUnscaled /= list.Count;

                sb.Append("| ").Append(first.Group)
                    .Append(" | ").Append(first.TargetHz)
                    .Append(" | ").Append(first.PoolState)
                    .Append(" | ").Append(first.MotionState)
                    .Append(" | ").Append(list.Count)
                    .Append(" | ").Append(avgDt.ToString("F3", inv))
                    .Append(" | ").Append(avgUnscaled.ToString("F3", inv))
                    .Append(" | ").Append(maxTipMm.ToString("F4", inv))
                    .Append(" | ").Append(gt1mm)
                    .Append(" | ").Append(setDrawCnt)
                    .Append(" | ").Append(JoinOffsets(physOffsets))
                    .Append(" | ").Append(JoinOffsets(interpOffsets))
                    .Append(" | ").Append(JoinOffsets(renderOffsets))
                    .Append(" | ").Append(beforeCnt).Append('/').Append(afterCnt)
                    .Append(" | ").Append(maxDv.ToString("F5", inv))
                    .Append(" | ").Append(maxDang.ToString("F5", inv))
                    .Append(" | ").Append(unvCnt)
                    .Append(" | ").Append(hasAnyViolation ? "BASELINE_NOTE_OR_VIOLATION" : "PASS")
                    .AppendLine(" |");
            }

            sb.AppendLine();
            sb.AppendLine("## 3.5 Auto vs ManualFixed vs ManualRepaired 비교 (간격 재짝짓기 및 불일치 보존)");
            sb.AppendLine("| Hz | Pool | Auto N | 실측 dt(F) 평균(ms) | 고정대비 Δdt 평균/최대절대(ms) | 물리F차(vsFixed/vsRepaired) | 렌더F차(vsFixed/vsRepaired) | 최대 촉차(vsFixed/vsRepaired, mm) | 최대 속도차(vsFixed/vsRepaired, m/s) | 최대 방향차(vsFixed/vsRepaired, deg) |");
            sb.AppendLine("| ---: | --- | ---: | ---: | --- | --- | --- | --- | --- | --- |");

            var autoByHzPool = new Dictionary<string, List<D5ShotRecord>>();
            var autoKeys = new List<string>();
            for (int i = 0; i < shots.Count; i++)
            {
                D5ShotRecord s = shots[i];
                if (s.Group != D5RunGroup.Auto) continue;
                string key = $"{s.TargetHz}|{s.PoolState}";
                if (!autoByHzPool.TryGetValue(key, out List<D5ShotRecord> bucket))
                {
                    bucket = new List<D5ShotRecord>(25);
                    autoByHzPool[key] = bucket;
                    autoKeys.Add(key);
                }
                bucket.Add(s);
            }

            for (int k = 0; k < autoKeys.Count; k++)
            {
                List<D5ShotRecord> bucket = autoByHzPool[autoKeys[k]];
                D5ShotRecord first = bucket[0];
                float avgDtMs = 0f;
                float avgMismatchMs = 0f;
                float maxAbsMismatchMs = 0f;
                float maxTipFixedMm = 0f;
                float maxTipRepMm = 0f;
                float maxSpdFixed = 0f;
                float maxSpdRep = 0f;
                float maxDirFixed = 0f;
                float maxDirRep = 0f;
                var physFixedSet = new HashSet<int>();
                var physRepSet = new HashSet<int>();
                var dispFixedSet = new HashSet<int>();
                var dispRepSet = new HashSet<int>();

                for (int i = 0; i < bucket.Count; i++)
                {
                    D5ShotRecord s = bucket[i];
                    avgDtMs += s.ActualUnscaledDeltaTimeOnF * 1000f;
                    avgMismatchMs += s.DeltaTimeMismatchVsFixedMs;
                    maxAbsMismatchMs = Mathf.Max(maxAbsMismatchMs, Mathf.Abs(s.DeltaTimeMismatchVsFixedMs));
                    maxTipFixedMm = Mathf.Max(maxTipFixedMm, s.TipDiffVsManualFixedMeters * 1000f);
                    maxTipRepMm = Mathf.Max(maxTipRepMm, s.TipDiffVsManualRepairedMeters * 1000f);
                    maxSpdFixed = Mathf.Max(maxSpdFixed, Mathf.Abs(s.SpeedDiffVsManualFixedMps));
                    maxSpdRep = Mathf.Max(maxSpdRep, Mathf.Abs(s.SpeedDiffVsManualRepairedMps));
                    maxDirFixed = Mathf.Max(maxDirFixed, s.DirectionDiffVsManualFixedDeg);
                    maxDirRep = Mathf.Max(maxDirRep, s.DirectionDiffVsManualRepairedDeg);
                    physFixedSet.Add(s.FirstPhysicsFrameDiffVsManualFixed);
                    physRepSet.Add(s.FirstPhysicsFrameDiffVsManualRepaired);
                    dispFixedSet.Add(s.FirstDisplayFrameDiffVsManualFixed);
                    dispRepSet.Add(s.FirstDisplayFrameDiffVsManualRepaired);
                }

                avgDtMs /= bucket.Count;
                avgMismatchMs /= bucket.Count;

                sb.Append("| ").Append(first.TargetHz)
                    .Append(" | ").Append(first.PoolState)
                    .Append(" | ").Append(bucket.Count)
                    .Append(" | ").Append(avgDtMs.ToString("F3", inv))
                    .Append(" | ").Append(avgMismatchMs.ToString("+0.000;-0.000;0.000", inv)).Append(" / ").Append(maxAbsMismatchMs.ToString("F3", inv))
                    .Append(" | ").Append(JoinSigned(physFixedSet)).Append(" / ").Append(JoinSigned(physRepSet))
                    .Append(" | ").Append(JoinSigned(dispFixedSet)).Append(" / ").Append(JoinSigned(dispRepSet))
                    .Append(" | ").Append(maxTipFixedMm.ToString("F4", inv)).Append(" / ").Append(maxTipRepMm.ToString("F4", inv))
                    .Append(" | ").Append(maxSpdFixed.ToString("F5", inv)).Append(" / ").Append(maxSpdRep.ToString("F5", inv))
                    .Append(" | ").Append(maxDirFixed.ToString("F5", inv)).Append(" / ").Append(maxDirRep.ToString("F5", inv))
                    .AppendLine(" |");
            }

            sb.AppendLine();
            sb.AppendLine("## 4. 1mm 초과 / 기준선 위반 / 미확인 상세 목록");
            int detailCount = 0;
            for (int i = 0; i < shots.Count; i++)
            {
                D5ShotRecord s = shots[i];
                if (!s.HasExceeded1mmVsIndependentRef && !s.HasUnverifiedItem && s.BaselineJudgment == "PASS")
                {
                    continue;
                }

                detailCount++;
                if (detailCount <= 80)
                {
                    sb.AppendLine($"- `{s.Group}/{s.TargetHz}Hz/{s.PoolState}/{s.MotionState}/#{s.ShotIndex}`: judgment=`{s.BaselineJudgment}`, shotRefDiff=`{FmtMm(s.ShotTipVsIndependentRefMeters, inv)}mm`, physF=`+{s.FirstPhysicsMoveFrameOffset}`, renderF=`+{s.FirstRenderSubmissionMoveFrameOffset}`, rigSpd(F-1/F)=`{s.RigSpeedBeforeReleaseMps.ToString("F3", inv)}/{s.RigSpeedOnFMps.ToString("F3", inv)}`, nockedF-1=`{s.NockedArrowLastUpdateFrame}`(`{s.HasValidNockedFMinus1Sample}`), dv=`{s.SpeedDiffVsStationaryMps.ToString("F5", inv)}`, dang=`{s.DirectionAngleDiffVsStationaryDeg.ToString("F5", inv)}`, display=`{s.DisplayStatus}`, notes=`{s.ViolationNotes}`");
                }
            }

            if (detailCount == 0)
            {
                sb.AppendLine("- 해당 항목 없음 (0건)");
            }
            else if (detailCount > 80)
            {
                sb.AppendLine($"- (총 {detailCount}건 중 80건 표시. 전체 원자료는 `d5-shots.csv` 참조)");
            }

            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        }

        private static string JoinOffsets(HashSet<int> offsets)
        {
            var sorted = new List<int>(offsets);
            sorted.Sort();
            var parts = new string[sorted.Count];
            for (int i = 0; i < sorted.Count; i++)
            {
                parts[i] = sorted[i] >= 0 ? "F+" + sorted[i] : "None";
            }
            return string.Join("/", parts);
        }

        private static string JoinSigned(HashSet<int> values)
        {
            var sorted = new List<int>(values);
            sorted.Sort();
            var parts = new string[sorted.Count];
            for (int i = 0; i < sorted.Count; i++)
            {
                parts[i] = sorted[i] > 0 ? "+" + sorted[i] : sorted[i].ToString(CultureInfo.InvariantCulture);
            }
            return string.Join("/", parts);
        }

        private static string FmtMm(float meters, CultureInfo inv)
        {
            return float.IsNaN(meters) ? "NaN" : (meters * 1000f).ToString("F6", inv);
        }

        private static string Vec3Csv(Vector3 v, CultureInfo inv)
        {
            return v.x.ToString("F7", inv) + "," + v.y.ToString("F7", inv) + "," + v.z.ToString("F7", inv);
        }

        private static string Csv(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            if (value.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0)
            {
                return value;
            }

            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        private static string JsonEscape(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            return value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "\\r");
        }
    }
}

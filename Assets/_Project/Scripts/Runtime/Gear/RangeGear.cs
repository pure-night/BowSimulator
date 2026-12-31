using System;
using System.Collections.Generic;
using BowSimulator.Equipment;
using BowSimulator.Flight;
using BowSimulator.RangeArt;
using BowSimulator.Weapons;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BowSimulator.Gear
{
    /// <summary>
    /// 사격장의 거치대, 장궁·화살통 실물 집기·장착·낙하 물리·구역 밖 자동 복귀·직접 부르기 버튼,
    /// 탈착 고리/버클 및 장궁 시각 자세·당김·취소·발사 효과를 공통 WeaponExecutionSession과 연동합니다 (§2~3, §6.4, A1~A8, S10).
    /// </summary>
    public sealed class RangeGear : IDisposable
    {
        public const int BowTargetId = 1001;
        public const int BowStringTargetId = 1002;
        public const int QuiverArrowTargetId = 2001;
        public const int QuiverBuckleTargetId = 2002;
        public const int QuiverHandleTargetId = 2003;
        public const int QuiverGroundTargetId = 2004;

        public const string AlreadyHaveNotice = "이미 가지고 있음";
        public const string AlreadyOnRackNotice = "거치대에 있음";

        private const int SlotCount = 3;
        private const float HipBowBackwardTiltDegrees = -45f;
        private const float ReleaseReturnTotalSeconds = 0.28f;
        private const float LetDownReturnTotalSeconds = 0.40f;

        private readonly RangeVisual _range;
        private readonly RackVisual _rack;
        private readonly LongbowVisual _bow;
        private readonly QuiverVisual _quiver;
        private readonly BodySlots _slots;
        private readonly EquipmentProfile _profile;
        private readonly WeaponExecutionSession _session;

        private readonly Rigidbody _bowBody;
        private readonly Rigidbody _quiverBody;
        private readonly bool _addedBowBody;
        private readonly bool _addedQuiverBody;
        private readonly ArrowSurfaceRegistry _registry;
        private readonly Collider[] _bowColliders;
        private readonly Collider[] _quiverFallbackColliders;
        private readonly BoxCollider _addedBowCollider;
        private readonly BoxCollider _addedQuiverCollider;
        private readonly Vector3 _bowBaseScale;
        private readonly Vector3 _quiverBaseScale;
        private readonly Vector3 _bowGripLocalOffset;
        private readonly Vector3 _quiverMouthLocalOffset;

        private readonly GearSlotRingVisual[] _slotRings = new GearSlotRingVisual[SlotCount];
        private readonly GearRecallButtonTracker _buttonTracker;

        // 프레임 내 Prepare -> Apply 전달 버퍼 (GC 할당 없음)
        private readonly Vector3?[] _lastSeenTorsoLocal = new Vector3?[2];
        private readonly Vector3[] _preparedPalms = new Vector3[2];
        private readonly bool[] _preparedHasValidPos = new bool[2];
        private readonly bool[] _preparedHasHand = new bool[2];
        private readonly bool[] _pendingSlotHighlight = new bool[SlotCount];
        private readonly bool[] _pendingSlotOccupied = new bool[SlotCount];
        private bool _pendingBuckleHint;
        private bool _pendingBodyHint;
        private int _pendingPrimaryHighlightSlot = -1;
        private bool _pendingPrimaryHighlightOccupied;

        // 장비 상태
        private GearLocation _bowLocation = GearLocation.OnRack;
        private GearLocation _quiverLocation = GearLocation.OnRack;
        private int _bowSlot = -1;
        private int _quiverSlot = -1;
        private HandSide? _bowHeldHand;
        private HandSide? _quiverHeldHand;

        // 보간 상태 (0.1초 장착/손맞춤)
        private float _bowBlendElapsed;
        private float _bowBlendDuration;
        private Vector3 _bowBlendStartPos;
        private Quaternion _bowBlendStartRot = Quaternion.identity;

        private float _quiverBlendElapsed;
        private float _quiverBlendDuration;
        private Vector3 _quiverBlendStartPos;
        private Quaternion _quiverBlendStartRot = Quaternion.identity;

        // 구역 밖 자동 복귀 및 0.3초 복귀 애니메이션
        private float _bowOutOfBoundsSeconds;
        private float _quiverOutOfBoundsSeconds;
        private float _bowRecallElapsed;
        private float _quiverRecallElapsed;
        private bool _bowRecallMovedToRack;
        private bool _quiverRecallMovedToRack;

        // 장궁 시위 복귀/떨림 애니메이션 보호 타이머
        private float _bowReturnAnimRemaining;

        private bool _isDisposed;

        public event Action<RecallButton, string> OnRackRecallTriggered;

        public GearLocation BowLocation => _bowLocation;
        public GearLocation QuiverLocation => _quiverLocation;
        public int BowSlot => _bowSlot;
        public int QuiverSlot => _quiverSlot;
        public HandSide? BowHeldHand => _bowHeldHand;
        public HandSide? QuiverHeldHand => _quiverHeldHand;
        public bool IsBowRecallInProgress => _bowLocation == GearLocation.Recalling;
        public bool IsQuiverRecallInProgress => _quiverLocation == GearLocation.Recalling;
        public float BowOutOfBoundsSeconds => _bowOutOfBoundsSeconds;
        public float QuiverOutOfBoundsSeconds => _quiverOutOfBoundsSeconds;

        public int HighlightedSlot { get; private set; } = -1;
        public bool IsHighlightedSlotOccupied { get; private set; }
        public Vector3 HighlightedSlotPosition => HighlightedSlot >= 0 ? _slots.Center(HighlightedSlot) : Vector3.zero;
        public HandSide? BackMountFeedback { get; private set; }
        public bool IsBuckleDetachHintVisible { get; private set; }
        public bool IsBodyDetachHintVisible { get; private set; }

        public string RackNoticeText => _buttonTracker.NoticeText;
        public Vector3 RackNoticeAnchorPosition => _buttonTracker.NoticeAnchorPosition;
        public float RackNoticeRemainingSeconds => _buttonTracker.NoticeRemainingSeconds;

        public RangeGear(
            RangeVisual range,
            LongbowVisual bow,
            QuiverVisual quiver,
            BodySlots slots,
            EquipmentProfile profile,
            WeaponExecutionSession session,
            Material lineMaterial,
            ArrowSurfaceRegistry registry)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _range = range ?? throw new ArgumentNullException(nameof(range));
            _bow = bow ?? throw new ArgumentNullException(nameof(bow));
            _quiver = quiver ?? throw new ArgumentNullException(nameof(quiver));
            _slots = slots ?? throw new ArgumentNullException(nameof(slots));
            _profile = profile ?? throw new ArgumentNullException(nameof(profile));
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _rack = _range.Rack;

            _bowBaseScale = _bow.transform.localScale;
            _quiverBaseScale = _quiver.transform.localScale;
            _bowGripLocalOffset = _bow.Grip != null
                ? _bow.transform.InverseTransformPoint(_bow.Grip.position)
                : Vector3.zero;
            _quiverMouthLocalOffset = _quiver.Mouth != null
                ? _quiver.transform.InverseTransformPoint(_quiver.Mouth.position)
                : new Vector3(0f, QuiverVisual.LengthMeters * 0.5f, 0f);

            _bowBody = EnsureRigidbody(_bow.gameObject, out _addedBowBody);
            _quiverBody = EnsureRigidbody(_quiver.gameObject, out _addedQuiverBody);

            _bowColliders = _bow.GetComponentsInChildren<Collider>(true);
            if (_bowColliders.Length == 0)
            {
                _addedBowCollider = _bow.gameObject.AddComponent<BoxCollider>();
                _addedBowCollider.size = new Vector3(0.06f, LongbowShape.OverallLength, 0.20f);
                _addedBowCollider.center = new Vector3(0f, 0f, -0.06f);
                _bowColliders = new Collider[] { _addedBowCollider };
            }

            if (_quiver.CollisionRoot != null)
            {
                _quiverFallbackColliders = _quiver.CollisionRoot.GetComponentsInChildren<Collider>(true);
            }
            else
            {
                _quiverFallbackColliders = _quiver.GetComponentsInChildren<Collider>(true);
                if (_quiverFallbackColliders.Length == 0)
                {
                    _addedQuiverCollider = _quiver.gameObject.AddComponent<BoxCollider>();
                    _addedQuiverCollider.size = new Vector3(
                        QuiverVisual.DiameterMeters,
                        QuiverVisual.LengthMeters,
                        QuiverVisual.DiameterMeters);
                    _quiverFallbackColliders = new Collider[] { _addedQuiverCollider };
                }
            }

            RegisterFlightIgnoredColliders(_bowColliders);
            RegisterFlightIgnoredColliders(_quiverFallbackColliders);

            for (int slot = 0; slot < SlotCount; slot++)
            {
                _slotRings[slot] = new GearSlotRingVisual($"GearSlotRing_{slot}", lineMaterial, bow.transform.parent);
            }

            _buttonTracker = new GearRecallButtonTracker(_rack);

            PlaceBowOnRackImmediate();
            PlaceQuiverOnRackImmediate();
        }

        public bool IsSlotHighlighted(int slot, out bool isOccupied)
        {
            if (slot < 0 || slot >= SlotCount || _slotRings[slot] == null || !_slotRings[slot].IsVisible)
            {
                isOccupied = false;
                return false;
            }

            isOccupied = _slotRings[slot].IsOccupied;
            return true;
        }

        /// <summary>
        /// 프레임당 양손별로 세션 Step 전에 호출합니다.
        /// candidates 목록을 지우지 않고 장비 후보를 추가하며, 슬롯/화살통 입구 플래그를 갱신합니다.
        /// </summary>
        public void Prepare(HandSide side, ref HandFrameInput input, List<GrabCandidate> candidates)
        {
            if (_isDisposed)
            {
                return;
            }

            int handIndex = (int)side;
            Vector3 palm = ResolveHandPalmAndRememberLastSeen(handIndex, in input);
            _preparedPalms[handIndex] = palm;
            _preparedHasValidPos[handIndex] = input.HasValidPosition && input.IsConnected && input.HasValidRotation && input.HasValidButtons;
            _preparedHasHand[handIndex] = true;

            input.IsInEmptyMountSlot = false;
            input.IsInOccupiedMountSlot = false;
            input.MountSlotId = -1;
            input.IsInWornQuiverEntrance = false;

            HandState handState = _session.GetHandState(side);

            if (handState == HandState.HoldingBow)
            {
                // §2.6 #4: 화살이 걸렸거나 시위를 쥔 활에는 거는 규칙과 빛남을 적용하지 않는다.
                if (_session.CanMountHeldBow)
                {
                    EvaluateMountSlotForHand(_slots.Nearest(palm), ref input);
                }

                return;
            }

            if (handState == HandState.HoldingQuiver)
            {
                Vector3? hiddenReach = !input.HasValidPosition && input.IsConnected &&
                    input.HasValidRotation && input.HasValidButtons ? _lastSeenTorsoLocal[handIndex] : null;
                if (input.IsConnected && input.HasValidButtons && input.HasValidRotation &&
                    (input.HasValidPosition || input.HasEstimatedPosition || hiddenReach.HasValue))
                    EvaluateMountSlotForHand(_slots.NearestQuiverMount(palm, hiddenReach), ref input);
                return;
            }

            if (handState == HandState.HoldingArrow)
            {
                // H9, §6.4: 화살을 몸에 건 화살통 입구에 되돌려 넣기 (가려진 손은 1번·3번 규칙 적용).
                if (_quiverLocation == GearLocation.Mounted && _quiverSlot >= 0)
                {
                    QuiverAction action = _slots.Resolve(
                        _quiverSlot,
                        palm,
                        input.HasValidPosition,
                        _lastSeenTorsoLocal[handIndex],
                        canRemove: false,
                        nearString: false);
                    if (action == QuiverAction.Arrow)
                    {
                        input.IsInWornQuiverEntrance = true;
                    }
                }

                return;
            }

            if (handState != HandState.Empty || candidates == null)
            {
                return;
            }

            if (input.GrabCandidates == null)
            {
                input.GrabCandidates = candidates;
            }

            AppendEmptyHandCandidates(side, handIndex, palm, input.HasValidPosition, candidates);
        }

        /// <summary>
        /// 공통 WeaponExecutionSession.Step 직후 호출해 장비 상태 전이, 낙하 물리, 자동 복귀,
        /// 거치대 물리 버튼, 장착·탈착 표시 및 장궁 시각 효과를 반영합니다.
        /// </summary>
        public void Apply(in WeaponFrameOutput frame, float dt)
        {
            if (_isDisposed)
            {
                return;
            }

            float safeDt = Mathf.Max(0f, dt);

            ProcessOwnershipTransitions(in frame);
            UpdateBowVisualAndPhysics(in frame, safeDt);
            UpdateQuiverVisualAndPhysics(in frame, safeDt);
            UpdateMountSlotRings(in frame);
            UpdateDetachHints(in frame);
            UpdateRackPhysicalButtons(in frame, safeDt);
            ClearPendingFrameBuffers();
        }

        /// <summary>
        /// 메뉴 또는 거치대 직접 부르기 버튼 처리 (§2.7, A8).
        /// 바닥/낙하 중인 장비만 0.3초 만에 거치대로 복귀시키며, 안내가 없으면 빈 문자열을 반환합니다.
        /// </summary>
        public string Recall(bool isBow)
        {
            if (_isDisposed)
            {
                return string.Empty;
            }

            GearLocation location = isBow ? _bowLocation : _quiverLocation;
            switch (location)
            {
                case GearLocation.Held:
                case GearLocation.Mounted:
                    return AlreadyHaveNotice;
                case GearLocation.OnRack:
                    return AlreadyOnRackNotice;
                case GearLocation.Recalling:
                    return string.Empty;
                case GearLocation.Ground:
                    StartRecall(isBow);
                    return string.Empty;
                default:
                    return string.Empty;
            }
        }

        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            OnRackRecallTriggered = null;

            for (int i = 0; i < SlotCount; i++)
            {
                _slotRings[i]?.Dispose();
                _slotRings[i] = null;
            }

            UnregisterFlightIgnoredColliders(_bowColliders);
            UnregisterFlightIgnoredColliders(_quiverFallbackColliders);

            if (_bow != null)
            {
                _bow.transform.localScale = _bowBaseScale;
            }

            if (_quiver != null)
            {
                _quiver.transform.localScale = _quiverBaseScale;
                _quiver.SetDetachHint(false, false);
            }

            _buttonTracker.ResetButtonVisuals();

            if (_addedBowCollider != null)
            {
                Object.Destroy(_addedBowCollider);
            }

            if (_addedQuiverCollider != null)
            {
                Object.Destroy(_addedQuiverCollider);
            }

            if (_addedBowBody && _bowBody != null)
            {
                Object.Destroy(_bowBody);
            }

            if (_addedQuiverBody && _quiverBody != null)
            {
                Object.Destroy(_quiverBody);
            }
        }

        private Vector3 ResolveHandPalmAndRememberLastSeen(int handIndex, in HandFrameInput input)
        {
            if (!input.IsConnected)
            {
                _lastSeenTorsoLocal[handIndex] = null;
                return input.Position;
            }
            if (input.HasValidPosition)
            {
                _lastSeenTorsoLocal[handIndex] = _slots.Local(input.Position);
                return input.Position;
            }

            if (input.HasEstimatedPosition)
            {
                return input.Position;
            }

            if (_lastSeenTorsoLocal[handIndex].HasValue)
            {
                return _slots.World(_lastSeenTorsoLocal[handIndex].Value);
            }

            return input.Position;
        }

        private void EvaluateMountSlotForHand(int nearestSlot, ref HandFrameInput input)
        {
            if (nearestSlot < 0 || nearestSlot >= SlotCount)
            {
                return;
            }

            bool isOccupied = IsSlotOccupied(nearestSlot);
            input.MountSlotId = nearestSlot;
            input.IsInEmptyMountSlot = !isOccupied;
            input.IsInOccupiedMountSlot = isOccupied;

            _pendingSlotHighlight[nearestSlot] = true;
            _pendingSlotOccupied[nearestSlot] = isOccupied;
            _pendingPrimaryHighlightSlot = nearestSlot;
            _pendingPrimaryHighlightOccupied = isOccupied;
        }

        private void AppendEmptyHandCandidates(
            HandSide side,
            int handIndex,
            Vector3 palm,
            bool hasValidPosition,
            List<GrabCandidate> candidates)
        {
            // 1순위: 반대 손이 쥔 활 그립(넘겨받기) 및 시위 (§2.4)
            bool hasOppositeBow = _bowLocation == GearLocation.Held
                && _bowHeldHand.HasValue
                && _bowHeldHand.Value != side;
            Vector3 oppositeRestingNock = Vector3.zero;

            if (hasOppositeBow)
            {
                Vector3 gripCenter = GetBowGripWorldPosition();
                float gripDist = Vector3.Distance(palm, gripCenter);
                if (gripDist <= _session.Config.BowHandoffRangeMeters)
                {
                    candidates.Add(new GrabCandidate(
                        GrabCandidateKind.OppositeBowGrip,
                        BowTargetId,
                        gripCenter,
                        isWithinRange: true));
                }

                oppositeRestingNock = GetBowRestingNockWorldPosition();
                float stringDist = Vector3.Distance(palm, oppositeRestingNock);
                if (stringDist <= _session.Config.StringGrabRangeMeters)
                {
                    candidates.Add(new GrabCandidate(
                        GrabCandidateKind.OppositeBowString,
                        BowStringTargetId,
                        oppositeRestingNock,
                        isWithinRange: true));
                }
            }

            // 2순위(화살 꺼내기) & 3순위(화살통 벗기): 몸에 건 화살통 (§2.4, §2.6, §6.4)
            if (_quiverLocation == GearLocation.Mounted && _quiverSlot >= 0)
            {
                bool canRemove = _session.CanRemoveWornQuiver;
                bool nearString = hasOppositeBow
                    && Vector3.Distance(palm, oppositeRestingNock) <= _profile.StringExclusion;

                QuiverAction action = _slots.Resolve(
                    _quiverSlot,
                    palm,
                    hasValidPosition,
                    _lastSeenTorsoLocal[handIndex],
                    canRemove,
                    nearString);

                switch (action)
                {
                    case QuiverAction.Arrow:
                    {
                        Vector3 mouthCenter = _quiverSlot == BodySlots.Back
                            ? _slots.World(_profile.Entrance)
                            : _slots.Center(_quiverSlot);
                        candidates.Add(new GrabCandidate(
                            GrabCandidateKind.WornQuiverArrow,
                            QuiverArrowTargetId,
                            mouthCenter,
                            isWithinRange: true));
                        break;
                    }
                    case QuiverAction.Buckle:
                    {
                        candidates.Add(new GrabCandidate(
                            GrabCandidateKind.WornQuiver,
                            QuiverBuckleTargetId,
                            _slots.World(_profile.Buckle),
                            isWithinRange: true));
                        if (_quiverSlot == BodySlots.Back)
                        {
                            _pendingBuckleHint = true;
                        }

                        break;
                    }
                    case QuiverAction.Handle:
                    {
                        Vector3 handleCenter = _quiverSlot == BodySlots.Back
                            ? _slots.World(_profile.Handle)
                            : _slots.Center(_quiverSlot) - Vector3.up * _profile.HipGripDrop;
                        candidates.Add(new GrabCandidate(
                            GrabCandidateKind.WornQuiver,
                            QuiverHandleTargetId,
                            handleCenter,
                            isWithinRange: true));
                        if (_quiverSlot == BodySlots.Back)
                        {
                            _pendingBodyHint = true;
                        }

                        break;
                    }
                }
            }

            // 3순위: 몸에 건 활 (§2.4, §2.6)
            if (_bowLocation == GearLocation.Mounted && _bowSlot >= 0 && _slots.CanTakeBow(_bowSlot, palm))
            {
                Vector3 bowSlotCenter = _bowSlot == BodySlots.Back
                    ? _slots.World(_profile.Entrance)
                    : _slots.Center(_bowSlot);
                candidates.Add(new GrabCandidate(
                    GrabCandidateKind.WornBow,
                    BowTargetId,
                    bowSlotCenter,
                    isWithinRange: true));
            }

            // 5순위: 바닥이나 거치대의 활 (그립에서 12cm)
            if (_bowLocation == GearLocation.OnRack || _bowLocation == GearLocation.Ground)
            {
                Vector3 gripCenter = GetBowGripWorldPosition();
                if (Vector3.Distance(palm, gripCenter) <= _session.Config.GroundBowGrabRangeMeters)
                {
                    candidates.Add(new GrabCandidate(
                        GrabCandidateKind.GroundBow,
                        BowTargetId,
                        gripCenter,
                        isWithinRange: true));
                }
            }

            // 5순위: 바닥이나 거치대의 화살통 (몸체 표면에서 8cm)
            if (_quiverLocation == GearLocation.OnRack || _quiverLocation == GearLocation.Ground)
            {
                Vector3 surfacePoint = ComputeClosestPointOnQuiverBody(palm);
                if (Vector3.Distance(palm, surfacePoint) <= _session.Config.GroundQuiverGrabRangeMeters)
                {
                    candidates.Add(new GrabCandidate(
                        GrabCandidateKind.GroundQuiver,
                        QuiverGroundTargetId,
                        surfacePoint,
                        isWithinRange: true));
                }
            }
        }

        private void ProcessOwnershipTransitions(in WeaponFrameOutput frame)
        {
            WeaponActionEvent ev = frame.Events;

            // 1. 활 집기/넘기기
            if (IsBowGrabKind(ev.LeftGrabbedKind))
            {
                TransitionBowToHeld(HandSide.Left, ev.IsLeftRemoteGrab);
            }
            else if (IsBowGrabKind(ev.RightGrabbedKind))
            {
                TransitionBowToHeld(HandSide.Right, ev.IsRightRemoteGrab);
            }

            // 2. 활 장착 또는 낙하
            if (ev.MountedBowSlotId >= 0)
            {
                TransitionBowToMounted(ev.MountedBowSlotId);
            }
            else if (ev.HasDroppedBow)
            {
                TransitionBowToGround(ev.BowDropVelocity);
            }

            // 3. 화살통 집기
            if (IsQuiverGrabKind(ev.LeftGrabbedKind))
            {
                TransitionQuiverToHeld(HandSide.Left, ev.IsLeftRemoteGrab);
            }
            else if (IsQuiverGrabKind(ev.RightGrabbedKind))
            {
                TransitionQuiverToHeld(HandSide.Right, ev.IsRightRemoteGrab);
            }

            // 4. 화살통 장착 또는 낙하
            if (ev.MountedQuiverSlotId >= 0)
            {
                TransitionQuiverToMounted(ev.MountedQuiverSlotId);
            }
            else if (ev.HasDroppedQuiver)
            {
                TransitionQuiverToGround(ev.QuiverDropVelocity);
            }

            // 5. 세션 손 상태와 불일치 방지 (외부 리셋·넘김 등 안전 동기화)
            if (frame.LeftHand.State == HandState.HoldingBow)
            {
                if (_bowLocation != GearLocation.Held || _bowHeldHand != HandSide.Left)
                {
                    TransitionBowToHeld(HandSide.Left);
                }
            }
            else if (frame.RightHand.State == HandState.HoldingBow)
            {
                if (_bowLocation != GearLocation.Held || _bowHeldHand != HandSide.Right)
                {
                    TransitionBowToHeld(HandSide.Right);
                }
            }

            if (frame.LeftHand.State == HandState.HoldingQuiver)
            {
                if (_quiverLocation != GearLocation.Held || _quiverHeldHand != HandSide.Left)
                {
                    TransitionQuiverToHeld(HandSide.Left);
                }
            }
            else if (frame.RightHand.State == HandState.HoldingQuiver)
            {
                if (_quiverLocation != GearLocation.Held || _quiverHeldHand != HandSide.Right)
                {
                    TransitionQuiverToHeld(HandSide.Right);
                }
            }
        }

        private void TransitionBowToHeld(HandSide hand, bool isRemote = false)
        {
            _bowLocation = GearLocation.Held;
            _bowHeldHand = hand;
            _bowSlot = -1;
            _bowOutOfBoundsSeconds = 0f;
            _bow.transform.localScale = _bowBaseScale;
            SetBowPhysics(isDynamic: false, Vector3.zero);
            SetBowCollidersEnabled(false);
            BeginBowBlend(isRemote ? WeaponExecutionSession.RemoteGrabSeconds : _profile.MountDuration);
        }

        private void TransitionBowToMounted(int slot)
        {
            _bowLocation = GearLocation.Mounted;
            _bowHeldHand = null;
            _bowSlot = slot;
            _bowOutOfBoundsSeconds = 0f;
            _bowReturnAnimRemaining = 0f;
            _bow.transform.localScale = _bowBaseScale;
            _bow.SetDraw(0f);
            SetBowPhysics(isDynamic: false, Vector3.zero);
            SetBowCollidersEnabled(false);
            BeginBowBlend(_profile.MountDuration);
        }

        private void TransitionBowToGround(Vector3 velocity)
        {
            _bowLocation = GearLocation.Ground;
            _bowHeldHand = null;
            _bowSlot = -1;
            _bowOutOfBoundsSeconds = 0f;
            _bowBlendDuration = 0f;
            _bow.transform.localScale = _bowBaseScale;
            SetBowCollidersEnabled(true);
            SetBowPhysics(isDynamic: true, velocity);
        }

        private void TransitionQuiverToHeld(HandSide hand, bool isRemote = false)
        {
            _quiverLocation = GearLocation.Held;
            _quiverHeldHand = hand;
            _quiverSlot = -1;
            _quiverOutOfBoundsSeconds = 0f;
            _quiver.transform.localScale = _quiverBaseScale;
            _quiver.SetMount(QuiverMount.Free);
            SetQuiverPhysics(isDynamic: false, Vector3.zero);
            SetQuiverCollisionEnabled(false);
            BeginQuiverBlend(isRemote ? WeaponExecutionSession.RemoteGrabSeconds : _profile.MountDuration);
        }

        private void TransitionQuiverToMounted(int slot)
        {
            _quiverLocation = GearLocation.Mounted;
            _quiverHeldHand = null;
            _quiverSlot = slot;
            _quiverOutOfBoundsSeconds = 0f;
            _quiver.transform.localScale = _quiverBaseScale;
            _quiver.SetMount(SlotToQuiverMount(slot));
            SetQuiverPhysics(isDynamic: false, Vector3.zero);
            SetQuiverCollisionEnabled(false);
            BeginQuiverBlend(_profile.MountDuration);
        }

        private void TransitionQuiverToGround(Vector3 velocity)
        {
            _quiverLocation = GearLocation.Ground;
            _quiverHeldHand = null;
            _quiverSlot = -1;
            _quiverOutOfBoundsSeconds = 0f;
            _quiverBlendDuration = 0f;
            _quiver.transform.localScale = _quiverBaseScale;
            _quiver.SetMount(QuiverMount.Free);
            SetQuiverCollisionEnabled(true);
            SetQuiverPhysics(isDynamic: true, velocity);
        }

        private void UpdateBowVisualAndPhysics(in WeaponFrameOutput frame, float dt)
        {
            if (_bowReturnAnimRemaining > 0f)
            {
                _bowReturnAnimRemaining = Mathf.Max(0f, _bowReturnAnimRemaining - dt);
            }

            switch (_bowLocation)
            {
                case GearLocation.OnRack:
                    PlaceBowOnRackImmediate();
                    break;

                case GearLocation.Held:
                {
                    HandSide heldHand = _bowHeldHand ?? frame.Weapon.BowHand;
                    HandVisualState handVisual = heldHand == HandSide.Left ? frame.LeftHand : frame.RightHand;
                    if (handVisual.TrackingState == TrackingState.FullLoss && !frame.Weapon.IsSafetyLocked)
                    {
                        UpdateLongbowDrawAndEffects(in frame);
                        break;
                    }

                    Vector3 targetGripPos = frame.Weapon.HasBowInHand ? frame.Weapon.GripPosition : handVisual.VirtualPosition;
                    Quaternion targetRot = frame.Weapon.HasBowInHand ? frame.Weapon.BowRotation : handVisual.VirtualRotation;
                    Vector3 targetRootPos = targetGripPos - (targetRot * _bowGripLocalOffset);

                    bool isActivelyAimingOrLocked = frame.Weapon.HasArrowNocked
                        || frame.Weapon.IsAligning
                        || frame.Weapon.IsSafetyLocked
                        || IsAnyHandHoldingString(in frame);

                    if (isActivelyAimingOrLocked)
                    {
                        _bowBlendDuration = 0f;
                        _bow.transform.SetPositionAndRotation(targetRootPos, targetRot);
                    }
                    else
                    {
                        ApplyBowPoseWithBlend(targetRootPos, targetRot, dt);
                    }

                    UpdateLongbowDrawAndEffects(in frame);
                    break;
                }

                case GearLocation.Mounted:
                {
                    ComputeMountedBowTargetPose(_bowSlot, out Vector3 targetPos, out Quaternion targetRot);
                    ApplyBowPoseWithBlend(targetPos, targetRot, dt);
                    break;
                }

                case GearLocation.Ground:
                {
                    if (frame.Events.HasAimCancelled || frame.Events.HasStringReleasedEmpty)
                    {
                        _bow.PlayLetDown();
                        _bowReturnAnimRemaining = LetDownReturnTotalSeconds;
                    }

                    if (IsInsideRange(_bow.transform.position))
                    {
                        _bowOutOfBoundsSeconds = 0f;
                    }
                    else
                    {
                        _bowOutOfBoundsSeconds += dt;
                        if (_bowOutOfBoundsSeconds >= _profile.RecallWait - 1e-6f)
                        {
                            StartRecall(isBow: true);
                        }
                    }

                    break;
                }

                case GearLocation.Recalling:
                    AdvanceBowRecall(dt);
                    break;
            }
        }

        private void UpdateLongbowDrawAndEffects(in WeaponFrameOutput frame)
        {
            if (frame.Events.HasReachedMaxDraw)
            {
                _bow.PlayFullDrawFlash();
            }

            if (frame.Shot.HasShot)
            {
                _bow.PlayRelease();
                _bowReturnAnimRemaining = ReleaseReturnTotalSeconds;
                return;
            }

            if (frame.Events.HasAimCancelled || frame.Events.HasStringReleasedEmpty)
            {
                _bow.PlayLetDown();
                _bowReturnAnimRemaining = LetDownReturnTotalSeconds;
                return;
            }

            bool hasActiveStringInteraction = frame.Weapon.HasArrowNocked
                || frame.Weapon.IsSafetyLocked
                || IsAnyHandHoldingString(in frame);

            if (hasActiveStringInteraction)
            {
                _bowReturnAnimRemaining = 0f;
                _bow.SetDraw(frame.Weapon.DrawDistanceMeters);
            }
            else if (_bowReturnAnimRemaining <= 0f && _bow.DrawMeters > 0.0001f)
            {
                _bow.SetDraw(0f);
            }
        }

        private void UpdateQuiverVisualAndPhysics(in WeaponFrameOutput frame, float dt)
        {
            switch (_quiverLocation)
            {
                case GearLocation.OnRack:
                    PlaceQuiverOnRackImmediate();
                    break;

                case GearLocation.Held:
                {
                    HandSide heldHand = _quiverHeldHand ?? HandSide.Left;
                    HandVisualState handVisual = heldHand == HandSide.Left ? frame.LeftHand : frame.RightHand;
                    if (handVisual.TrackingState == TrackingState.FullLoss)
                    {
                        break;
                    }

                    ApplyQuiverPoseWithBlend(handVisual.VirtualPosition, handVisual.VirtualRotation, dt);
                    break;
                }

                case GearLocation.Mounted:
                {
                    ComputeMountedQuiverTargetPose(_quiverSlot, out Vector3 targetPos, out Quaternion targetRot);
                    ApplyQuiverPoseWithBlend(targetPos, targetRot, dt);
                    break;
                }

                case GearLocation.Ground:
                {
                    if (IsInsideRange(_quiver.transform.position))
                    {
                        _quiverOutOfBoundsSeconds = 0f;
                    }
                    else
                    {
                        _quiverOutOfBoundsSeconds += dt;
                        if (_quiverOutOfBoundsSeconds >= _profile.RecallWait - 1e-6f)
                        {
                            StartRecall(isBow: false);
                        }
                    }

                    break;
                }

                case GearLocation.Recalling:
                    AdvanceQuiverRecall(dt);
                    break;
            }
        }

        private void UpdateMountSlotRings(in WeaponFrameOutput frame)
        {
            bool isBlockedByLock = frame.Weapon.IsSafetyLocked
                || (frame.LeftHand.IsLocked && frame.RightHand.IsLocked);

            // The back ring can be out of view. Signal entry once to the holding hand.
            BackMountFeedback = !isBlockedByLock && _pendingSlotHighlight[BodySlots.Back] &&
                !_pendingSlotOccupied[BodySlots.Back] && !_slotRings[BodySlots.Back].IsVisible
                ? _quiverHeldHand : null;
            HighlightedSlot = -1;
            IsHighlightedSlotOccupied = false;

            for (int slot = 0; slot < SlotCount; slot++)
            {
                if (!isBlockedByLock && _pendingSlotHighlight[slot])
                {
                    bool occupied = _pendingSlotOccupied[slot];
                    _slotRings[slot].Show(_slots.Center(slot), _slots.Rotation, occupied);
                }
                else
                {
                    _slotRings[slot].Hide();
                }
            }

            if (!isBlockedByLock && _pendingPrimaryHighlightSlot >= 0)
            {
                HighlightedSlot = _pendingPrimaryHighlightSlot;
                IsHighlightedSlotOccupied = _pendingPrimaryHighlightOccupied;
            }
        }

        private void UpdateDetachHints(in WeaponFrameOutput frame)
        {
            bool canShow = _quiverLocation == GearLocation.Mounted
                && _quiverSlot == BodySlots.Back
                && !frame.Weapon.IsSafetyLocked
                && _session.CanRemoveWornQuiver;

            bool buckle = canShow && _pendingBuckleHint;
            bool body = canShow && _pendingBodyHint;
            IsBuckleDetachHintVisible = buckle;
            IsBodyDetachHintVisible = body;
            _quiver.SetDetachHint(buckle, body);
        }

        private void UpdateRackPhysicalButtons(in WeaponFrameOutput frame, float dt)
        {
            bool leftEligible = _preparedHasHand[0]
                && _preparedHasValidPos[0]
                && !frame.LeftHand.IsLocked
                && !frame.Weapon.IsSafetyLocked;
            bool rightEligible = _preparedHasHand[1]
                && _preparedHasValidPos[1]
                && !frame.RightHand.IsLocked
                && !frame.Weapon.IsSafetyLocked;

            _buttonTracker.Update(
                _preparedPalms[0],
                leftEligible,
                _preparedPalms[1],
                rightEligible,
                dt,
                Recall,
                OnRackRecallTriggered);
        }

        private void ClearPendingFrameBuffers()
        {
            for (int slot = 0; slot < SlotCount; slot++)
            {
                _pendingSlotHighlight[slot] = false;
                _pendingSlotOccupied[slot] = false;
            }

            _pendingBuckleHint = false;
            _pendingBodyHint = false;
            _pendingPrimaryHighlightSlot = -1;
            _pendingPrimaryHighlightOccupied = false;
            _preparedHasHand[0] = false;
            _preparedHasHand[1] = false;
        }

        private void StartRecall(bool isBow)
        {
            if (isBow)
            {
                _bowLocation = GearLocation.Recalling;
                _bowHeldHand = null;
                _bowSlot = -1;
                _bowOutOfBoundsSeconds = 0f;
                _bowRecallElapsed = 0f;
                _bowRecallMovedToRack = false;
                _bowBlendDuration = 0f;
                SetBowPhysics(isDynamic: false, Vector3.zero);
                SetBowCollidersEnabled(false);
            }
            else
            {
                _quiverLocation = GearLocation.Recalling;
                _quiverHeldHand = null;
                _quiverSlot = -1;
                _quiverOutOfBoundsSeconds = 0f;
                _quiverRecallElapsed = 0f;
                _quiverRecallMovedToRack = false;
                _quiverBlendDuration = 0f;
                _quiver.SetMount(QuiverMount.Free);
                SetQuiverPhysics(isDynamic: false, Vector3.zero);
                SetQuiverCollisionEnabled(false);
            }
        }

        private void AdvanceBowRecall(float dt)
        {
            float duration = Mathf.Max(0.01f, _profile.RecallDuration);
            float half = duration * 0.5f;
            _bowRecallElapsed += dt;

            if (_bowRecallElapsed < half)
            {
                float t = 1f - Mathf.Clamp01(_bowRecallElapsed / half);
                _bow.transform.localScale = _bowBaseScale * Mathf.Max(0.001f, t);
                return;
            }

            if (!_bowRecallMovedToRack)
            {
                _bowRecallMovedToRack = true;
                _bow.SetDraw(0f);
                if (_rack != null && _rack.BowSocket != null)
                {
                    _bow.transform.SetPositionAndRotation(_rack.BowSocket.position, _rack.BowSocket.rotation);
                }
            }

            if (_bowRecallElapsed >= duration - 1e-6f)
            {
                PlaceBowOnRackImmediate();
                return;
            }

            float appearT = Mathf.Clamp01((_bowRecallElapsed - half) / half);
            _bow.transform.localScale = _bowBaseScale * Mathf.Max(0.001f, appearT);
        }

        private void AdvanceQuiverRecall(float dt)
        {
            float duration = Mathf.Max(0.01f, _profile.RecallDuration);
            float half = duration * 0.5f;
            _quiverRecallElapsed += dt;

            if (_quiverRecallElapsed < half)
            {
                float t = 1f - Mathf.Clamp01(_quiverRecallElapsed / half);
                _quiver.transform.localScale = _quiverBaseScale * Mathf.Max(0.001f, t);
                return;
            }

            if (!_quiverRecallMovedToRack)
            {
                _quiverRecallMovedToRack = true;
                if (_rack != null && _rack.QuiverSocket != null)
                {
                    _quiver.transform.SetPositionAndRotation(_rack.QuiverSocket.position, _rack.QuiverSocket.rotation);
                }
            }

            if (_quiverRecallElapsed >= duration - 1e-6f)
            {
                PlaceQuiverOnRackImmediate();
                return;
            }

            float appearT = Mathf.Clamp01((_quiverRecallElapsed - half) / half);
            _quiver.transform.localScale = _quiverBaseScale * Mathf.Max(0.001f, appearT);
        }

        private void PlaceBowOnRackImmediate()
        {
            _bowLocation = GearLocation.OnRack;
            _bowHeldHand = null;
            _bowSlot = -1;
            _bowOutOfBoundsSeconds = 0f;
            _bowBlendDuration = 0f;
            _bowReturnAnimRemaining = 0f;
            _bow.transform.localScale = _bowBaseScale;
            SetBowPhysics(isDynamic: false, Vector3.zero);
            SetBowCollidersEnabled(false);

            if (_rack != null && _rack.BowSocket != null)
            {
                _bow.transform.SetPositionAndRotation(_rack.BowSocket.position, _rack.BowSocket.rotation);
            }
        }

        private void PlaceQuiverOnRackImmediate()
        {
            _quiverLocation = GearLocation.OnRack;
            _quiverHeldHand = null;
            _quiverSlot = -1;
            _quiverOutOfBoundsSeconds = 0f;
            _quiverBlendDuration = 0f;
            _quiver.transform.localScale = _quiverBaseScale;
            _quiver.SetMount(QuiverMount.Free);
            SetQuiverPhysics(isDynamic: false, Vector3.zero);
            SetQuiverCollisionEnabled(false);

            if (_rack != null && _rack.QuiverSocket != null)
            {
                _quiver.transform.SetPositionAndRotation(_rack.QuiverSocket.position, _rack.QuiverSocket.rotation);
            }
        }

        private void BeginBowBlend(float durationSeconds)
        {
            _bowBlendStartPos = _bow.transform.position;
            _bowBlendStartRot = _bow.transform.rotation;
            _bowBlendElapsed = 0f;
            _bowBlendDuration = Mathf.Max(0f, durationSeconds);
        }

        private void ApplyBowPoseWithBlend(Vector3 targetPos, Quaternion targetRot, float dt)
        {
            if (_bowBlendDuration <= 1e-6f)
            {
                _bow.transform.SetPositionAndRotation(targetPos, targetRot);
                return;
            }

            _bowBlendElapsed += dt;
            if (_bowBlendElapsed >= _bowBlendDuration - 1e-6f)
            {
                _bowBlendDuration = 0f;
                _bow.transform.SetPositionAndRotation(targetPos, targetRot);
                return;
            }

            float u = Mathf.Clamp01(_bowBlendElapsed / _bowBlendDuration);
            float t = u * u * (3f - 2f * u);
            _bow.transform.SetPositionAndRotation(
                Vector3.Lerp(_bowBlendStartPos, targetPos, t),
                Quaternion.Slerp(_bowBlendStartRot, targetRot, t));
        }

        private void BeginQuiverBlend(float durationSeconds)
        {
            _quiverBlendStartPos = _quiver.transform.position;
            _quiverBlendStartRot = _quiver.transform.rotation;
            _quiverBlendElapsed = 0f;
            _quiverBlendDuration = Mathf.Max(0f, durationSeconds);
        }

        private void ApplyQuiverPoseWithBlend(Vector3 targetPos, Quaternion targetRot, float dt)
        {
            if (_quiverBlendDuration <= 1e-6f)
            {
                _quiver.transform.SetPositionAndRotation(targetPos, targetRot);
                return;
            }

            _quiverBlendElapsed += dt;
            if (_quiverBlendElapsed >= _quiverBlendDuration - 1e-6f)
            {
                _quiverBlendDuration = 0f;
                _quiver.transform.SetPositionAndRotation(targetPos, targetRot);
                return;
            }

            float u = Mathf.Clamp01(_quiverBlendElapsed / _quiverBlendDuration);
            float t = u * u * (3f - 2f * u);
            _quiver.transform.SetPositionAndRotation(
                Vector3.Lerp(_quiverBlendStartPos, targetPos, t),
                Quaternion.Slerp(_quiverBlendStartRot, targetRot, t));
        }

        private void ComputeMountedBowTargetPose(int slot, out Vector3 position, out Quaternion rotation)
        {
            Vector3 slotCenter = _slots.Center(slot);
            if (slot == BodySlots.Back)
            {
                rotation = _slots.Rotation * Quaternion.Euler(0f, 90f, 25f);
            }
            else
            {
                // §2.6: 허리의 활은 바닥에 끌리지 않게 뒤로 45도 기울여 겁니다.
                rotation = _slots.Rotation * Quaternion.Euler(HipBowBackwardTiltDegrees, 0f, 0f);
            }

            position = slotCenter - (rotation * _bowGripLocalOffset);
        }

        private void ComputeMountedQuiverTargetPose(int slot, out Vector3 position, out Quaternion rotation)
        {
            rotation = _slots.Rotation;
            if (slot == BodySlots.Back)
            {
                position = _slots.World(QuiverVisual.BackOffsetFromHead);
                return;
            }

            // QuiverVisual.Mouth를 허리 자리 중심에 맞춥니다.
            position = _slots.Center(slot) - (rotation * _quiverMouthLocalOffset);
        }

        private Vector3 GetBowGripWorldPosition()
        {
            return _bow.Grip != null ? _bow.Grip.position : _bow.transform.position;
        }

        private Vector3 GetBowRestingNockWorldPosition()
        {
            return _bow.transform.TransformPoint(_session.Profile.GetLocalRestingNockPosition());
        }

        private Vector3 ComputeClosestPointOnQuiverBody(Vector3 palmWorld)
        {
            Transform quiverTransform = _quiver.transform;
            Vector3 local = quiverTransform.InverseTransformPoint(palmWorld);
            float halfLength = QuiverVisual.LengthMeters * 0.5f;
            float radius = QuiverVisual.DiameterMeters * 0.5f;

            float clampedY = Mathf.Clamp(local.y, -halfLength, halfLength);
            Vector2 radial = new Vector2(local.x, local.z);
            float radialMag = radial.magnitude;

            Vector3 closestLocal;
            if (radialMag > radius)
            {
                Vector2 edge = radial * (radius / radialMag);
                closestLocal = new Vector3(edge.x, clampedY, edge.y);
            }
            else if (Mathf.Abs(local.y) > halfLength)
            {
                closestLocal = new Vector3(local.x, clampedY, local.z);
            }
            else
            {
                closestLocal = local;
            }

            return quiverTransform.TransformPoint(closestLocal);
        }

        private bool IsSlotOccupied(int slot)
        {
            return (_bowLocation == GearLocation.Mounted && _bowSlot == slot)
                || (_quiverLocation == GearLocation.Mounted && _quiverSlot == slot);
        }

        private void SetBowPhysics(bool isDynamic, Vector3 velocity)
        {
            if (_bowBody == null)
            {
                return;
            }

            if (isDynamic)
            {
                _bowBody.isKinematic = false;
                _bowBody.useGravity = true;
                _bowBody.linearVelocity = velocity;
                _bowBody.angularVelocity = Vector3.zero;
            }
            else
            {
                if (!_bowBody.isKinematic)
                {
                    _bowBody.linearVelocity = Vector3.zero;
                    _bowBody.angularVelocity = Vector3.zero;
                }

                _bowBody.isKinematic = true;
                _bowBody.useGravity = false;
            }
        }

        private void SetQuiverPhysics(bool isDynamic, Vector3 velocity)
        {
            if (_quiverBody == null)
            {
                return;
            }

            if (isDynamic)
            {
                _quiverBody.isKinematic = false;
                _quiverBody.useGravity = true;
                _quiverBody.linearVelocity = velocity;
                _quiverBody.angularVelocity = Vector3.zero;
            }
            else
            {
                if (!_quiverBody.isKinematic)
                {
                    _quiverBody.linearVelocity = Vector3.zero;
                    _quiverBody.angularVelocity = Vector3.zero;
                }

                _quiverBody.isKinematic = true;
                _quiverBody.useGravity = false;
            }
        }

        private void SetBowCollidersEnabled(bool isEnabled)
        {
            for (int i = 0; i < _bowColliders.Length; i++)
            {
                if (_bowColliders[i] != null)
                {
                    _bowColliders[i].enabled = isEnabled;
                }
            }
        }

        private void SetQuiverCollisionEnabled(bool isEnabled)
        {
            if (_quiver.CollisionRoot != null)
            {
                _quiver.CollisionRoot.SetActive(isEnabled);
                return;
            }

            for (int i = 0; i < _quiverFallbackColliders.Length; i++)
            {
                if (_quiverFallbackColliders[i] != null)
                {
                    _quiverFallbackColliders[i].enabled = isEnabled;
                }
            }
        }

        private static bool IsInsideRange(Vector3 point)
        {
            Vector3 min = RangeLayout.RangeMin;
            Vector3 max = RangeLayout.RangeMax;
            return point.x >= min.x && point.x <= max.x
                && point.y >= min.y && point.y <= max.y
                && point.z >= min.z && point.z <= max.z;
        }

        private static bool IsAnyHandHoldingString(in WeaponFrameOutput frame)
        {
            return IsStringHandState(frame.LeftHand.State) || IsStringHandState(frame.RightHand.State);
        }

        private static bool IsStringHandState(HandState state)
        {
            return state == HandState.HoldingString
                || state == HandState.ArrowNocked
                || state == HandState.Drawing;
        }

        private static bool IsBowGrabKind(GrabCandidateKind kind)
        {
            return kind == GrabCandidateKind.GroundBow
                || kind == GrabCandidateKind.WornBow
                || kind == GrabCandidateKind.OppositeBowGrip;
        }

        private static bool IsQuiverGrabKind(GrabCandidateKind kind)
        {
            return kind == GrabCandidateKind.GroundQuiver
                || kind == GrabCandidateKind.WornQuiver;
        }

        private static QuiverMount SlotToQuiverMount(int slot)
        {
            switch (slot)
            {
                case BodySlots.Back:
                    return QuiverMount.Back;
                case BodySlots.Left:
                    return QuiverMount.LeftHip;
                case BodySlots.Right:
                    return QuiverMount.RightHip;
                default:
                    return QuiverMount.Free;
            }
        }

        private static Rigidbody EnsureRigidbody(GameObject host, out bool wasAdded)
        {
            Rigidbody body = host.GetComponent<Rigidbody>();
            if (body != null)
            {
                wasAdded = false;
                return body;
            }

            body = host.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            wasAdded = true;
            return body;
        }

        private void RegisterFlightIgnoredColliders(Collider[] colliders)
        {
            if (colliders == null)
            {
                return;
            }

            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] != null)
                {
                    _registry.RegisterIgnored(colliders[i]);
                }
            }
        }

        private void UnregisterFlightIgnoredColliders(Collider[] colliders)
        {
            if (colliders == null)
            {
                return;
            }

            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] != null)
                {
                    _registry.UnregisterIgnored(colliders[i]);
                }
            }
        }
    }
}

using UnityEngine;

namespace BowSimulator.Equipment
{
    public sealed class BodySlots
    {
        public const int Back = 0;
        public const int Left = 1;
        public const int Right = 2;
        private readonly EquipmentProfile _profile;
        private float _yaw;
        private bool _hasYaw;
        private Vector3 _head;
        private float _eyeHeight;
        public Quaternion Rotation { get; private set; } = Quaternion.identity;
        public Vector3 Body => _head - Rotation * Vector3.forward * _profile.BodyBack;

        public BodySlots(EquipmentProfile profile) => _profile = profile;

        public void Follow(Vector3 headCenter, float eyeHeight, Vector3 forward, float dt, float rigTurn)
        {
            _head = headCenter;
            _eyeHeight = eyeHeight;
            _yaw += rigTurn;
            if (forward.x * forward.x + forward.z * forward.z > 0.00001f)
            {
                float facing = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
                if (!_hasYaw) _yaw = facing;
                _hasYaw = true;
                float diff = Mathf.DeltaAngle(_yaw, facing);
                float correction = diff - Mathf.Clamp(diff, -_profile.YawMargin, _profile.YawMargin);
                float maxTurn = _profile.YawSpeed * dt;
                _yaw += Mathf.Clamp(correction, -maxTurn, maxTurn);
            }
            Rotation = Quaternion.Euler(0f, _yaw, 0f);
        }

        public Vector3 Center(int slot)
        {
            if (slot == Back) return _head + Rotation * _profile.BackSlot;
            var point = Body + Rotation * Vector3.right * (slot == Left ? -_profile.HipOffset : _profile.HipOffset);
            point.y = _eyeHeight * _profile.HipHeight;
            return point;
        }

        public int Nearest(Vector3 palm)
        {
            float best = float.PositiveInfinity;
            int result = -1;
            for (int slot = Back; slot <= Right; slot++)
            {
                float radius = slot == Back ? _profile.BackRadius : _profile.HipRadius;
                float sq = (Center(slot) - palm).sqrMagnitude;
                if (sq > radius * radius || sq >= best) continue;
                result = slot;
                best = sq;
            }
            return result;
        }

        // Only the held quiver uses these reach volumes. Retrieval keeps its own zones.
        public int NearestQuiverMount(Vector3 palm, Vector3? lastSeenWhenHidden)
        {
            Vector3 point = Local(palm);
            Vector3 back = point - _profile.QuiverBackSlot;
            int side = point.x < 0f ? Left : Right;
            Vector3 hip = palm - Center(side);
            bool canMountHip = point.z <= _profile.QuiverHipFront &&
                Mathf.Abs(point.x) >= _profile.QuiverHipMinSide &&
                InCapsule(hip, _profile.QuiverHipRadius, _profile.QuiverHipVerticalSlack);

            // Preserve high hip releases when leaning down, even near the back volume.
            if (canMountHip && (point.z >= -0.08f ||
                (point.y < -0.21f && Mathf.Abs(point.x) >= _profile.ShoulderMinSide) ||
                hip.sqrMagnitude < back.sqrMagnitude))
                return side;
            if (InShoulderReach(point, 0f) || (point.z <= 0f &&
                InCapsule(back, _profile.QuiverBackRadius, _profile.QuiverBackVerticalSlack)))
                return Back;
            if (canMountHip) return side;

            if (!lastSeenWhenHidden.HasValue || point.z > _profile.ShoulderFront ||
                point.y < -0.27f) return -1;
            float pad = _profile.ShoulderPadding;
            return InShoulderReach(point, pad) || InShoulderReach(lastSeenWhenHidden.Value, pad)
                ? Back : -1;
        }

        private bool InShoulderReach(Vector3 point, float padding)
        {
            float side = Mathf.Abs(point.x);
            if (side > 0.46f + padding || point.y < -0.21f - padding ||
                point.y > 0.30f + padding || point.z < -0.47f - padding) return false;
            if (point.z <= 0f) return true;
            // Leave the cheek and the chest clear. Allow a forward edge above
            // the ear or outside the shoulder, relaxed when tracking is obscured.
            return point.z <= _profile.ShoulderFront && side >= _profile.ShoulderMinSide &&
                (point.y >= -padding || side >= 0.28f - padding);
        }

        private static bool InCapsule(Vector3 delta, float radius, float verticalSlack)
        {
            delta.y = Mathf.Max(0f, Mathf.Abs(delta.y) - verticalSlack);
            return delta.sqrMagnitude <= radius * radius;
        }

        public Vector3 Local(Vector3 world) => Quaternion.Inverse(Rotation) * (world - _head);
        public Vector3 World(Vector3 local) => _head + Rotation * local;

        public bool CanTakeBow(int slot, Vector3 palm)
        {
            if (slot < 0) return false;
            return slot == Back ? InBox(Local(palm), _profile.Entrance, _profile.EntranceSize)
                : Vector3.Distance(palm, Center(slot)) <= _profile.HipGrab;
        }

        // Last seen position is saved in torso space so a later head turn cannot reclassify the reach.
        public QuiverAction Resolve(int slot, Vector3 palm, bool hasPosition, Vector3? lastSeen,
            bool canRemove, bool nearString)
        {
            if (slot < 0) return QuiverAction.None;
            if (slot != Back)
            {
                Vector3 hip = Center(slot);
                if (Vector3.Distance(palm, hip) <= _profile.HipGrab) return QuiverAction.Arrow;
                if (canRemove && Vector3.Distance(palm, hip - Vector3.up * _profile.HipGripDrop) <= _profile.HipGrab)
                    return QuiverAction.Handle;
                return QuiverAction.None;
            }
            Vector3 point = Local(palm);
            if (InBox(point, _profile.Entrance, _profile.EntranceSize)) return QuiverAction.Arrow;
            bool buckle = Vector3.Distance(point, _profile.Buckle) <= _profile.BuckleRadius;
            bool handle = InBox(point, _profile.Handle, _profile.HandleSize);
            if (hasPosition)
            {
                if (!canRemove) return QuiverAction.None;
                if (buckle && !nearString) return QuiverAction.Buckle;
                return handle ? QuiverAction.Handle : QuiverAction.None;
            }

            if (!lastSeen.HasValue) return QuiverAction.None;
            Vector3 last = lastSeen.Value;
            if (Vector3.Distance(last, _profile.Buckle) <= _profile.BuckleRadius)
                return canRemove && buckle && !nearString ? QuiverAction.Buckle : QuiverAction.None;
            var extra = _profile.HiddenPadding;
            var delta = last - _profile.Entrance;
            var half = 0.5f * _profile.EntranceSize;
            if (Mathf.Abs(delta.x) <= half.x + extra && Mathf.Abs(delta.y) <= half.y + extra &&
                delta.z >= -half.z - extra && delta.z <= half.z + _profile.HiddenFront)
                return QuiverAction.Arrow;
            return canRemove && last.y <= -_profile.LowerReach && handle ? QuiverAction.Handle : QuiverAction.None;
        }

        private static bool InBox(Vector3 point, Vector3 center, Vector3 size) =>
            new Bounds(center, size).Contains(point);
    }
}

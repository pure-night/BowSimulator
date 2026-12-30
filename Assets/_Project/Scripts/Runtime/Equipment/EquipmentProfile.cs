using UnityEngine;

namespace BowSimulator.Equipment
{
    [CreateAssetMenu(menuName = "BowSimulator/Equipment")]
    public sealed class EquipmentProfile : ScriptableObject
    {
        [Header("OpenXR grip")]
        [Tooltip("Local X pitch in degrees. Positive tilts the grip forward and down. Zero disables correction.")]
        [SerializeField, Range(-60f, 60f)] private float _gripPitchDegrees = 38f;
        [Tooltip("Local Z correction for the right hand. Left hand uses the opposite sign.")]
        [SerializeField, Range(-180f, 180f)] private float _gripRollDegrees = 90f;

        [Header("Held quiver only (metres in torso axes, relative to head)")]
        [SerializeField] private Vector3 _quiverBackSlot = new Vector3(0f, -0.16f, -0.20f);
        [SerializeField, Min(0f)] private float _quiverBackRadius = 0.31f;
        [SerializeField, Min(0f)] private float _quiverBackVerticalSlack = 0.05f;
        [SerializeField, Min(0f)] private float _quiverHipRadius = 0.22f;
        [SerializeField, Min(0f)] private float _quiverHipVerticalSlack = 0.09f;
        [SerializeField] private float _quiverHipFront = 0.11f;
        [SerializeField, Min(0f)] private float _quiverHipMinSide = 0.04f;
        [SerializeField, Min(0f)] private float _shoulderPadding = 0.06f;
        [SerializeField, Min(0f)] private float _shoulderFront = 0.10f;
        [SerializeField, Min(0f)] private float _shoulderMinSide = 0.14f;

        [Header("Body and equipment")]
        [SerializeField] private float _bodyBack = 0.05f;
        [SerializeField] private float _yawMargin = 30f;
        [SerializeField] private float _yawSpeed = 180f;
        [SerializeField] private Vector3 _backSlot = new Vector3(0f, -0.20f, -0.18f);
        [SerializeField] private float _backRadius = 0.22f;
        [SerializeField] private float _hipOffset = 0.20f;
        [SerializeField] private float _hipHeight = RangeArt.HologramBodyVisual.BeltHeightRatio;
        [SerializeField] private float _hipRadius = 0.16f;
        [SerializeField] private float _hipGrab = 0.12f;
        [SerializeField] private float _hipGripDrop = 0.25f;
        [SerializeField] private Vector3 _entrance = new Vector3(0f, -0.10f, -0.25f);
        [SerializeField] private Vector3 _entranceSize = new Vector3(0.50f, 0.35f, 0.35f);
        [SerializeField] private Vector3 _buckle = new Vector3(0f, -0.35f, 0.10f);
        [SerializeField] private float _buckleRadius = 0.08f;
        [SerializeField] private float _stringExclusion = 0.20f;
        [SerializeField] private Vector3 _handle = new Vector3(0f, -0.41f, -0.22f);
        [SerializeField] private Vector3 _handleSize = new Vector3(0.40f, 0.20f, 0.25f);
        [SerializeField, Range(0.10f, 0.20f)] private float _hiddenPadding = 0.15f;
        [SerializeField, Range(0f, 0.15f)] private float _hiddenFront = 0.15f;
        [SerializeField, Range(0.45f, 0.55f)] private float _lowerReach = 0.45f;
        [SerializeField, Range(0f, 2.7f)] private float _recallWait = 2.5f;
        [SerializeField, Range(0.01f, 0.3f)] private float _recallDuration = 0.3f;
        [SerializeField] private float _mountDuration = 0.1f;

        public float GripRollDegrees => _gripRollDegrees;
        public float GripPitchDegrees => _gripPitchDegrees;
        public Vector3 QuiverBackSlot => _quiverBackSlot;
        public float QuiverBackRadius => _quiverBackRadius;
        public float QuiverBackVerticalSlack => _quiverBackVerticalSlack;
        public float QuiverHipRadius => _quiverHipRadius;
        public float QuiverHipVerticalSlack => _quiverHipVerticalSlack;
        public float QuiverHipFront => _quiverHipFront;
        public float QuiverHipMinSide => _quiverHipMinSide;
        public float ShoulderPadding => _shoulderPadding;
        public float ShoulderFront => _shoulderFront;
        public float ShoulderMinSide => _shoulderMinSide;
        public float BodyBack => _bodyBack;
        public float YawMargin => _yawMargin;
        public float YawSpeed => _yawSpeed;
        public Vector3 BackSlot => _backSlot;
        public float BackRadius => _backRadius;
        public float HipOffset => _hipOffset;
        public float HipHeight => _hipHeight;
        public float HipRadius => _hipRadius;
        public float HipGrab => _hipGrab;
        public float HipGripDrop => _hipGripDrop;
        public Vector3 Entrance => _entrance;
        public Vector3 EntranceSize => _entranceSize;
        public Vector3 Buckle => _buckle;
        public float BuckleRadius => _buckleRadius;
        public float StringExclusion => _stringExclusion;
        public Vector3 Handle => _handle;
        public Vector3 HandleSize => _handleSize;
        public float HiddenPadding => _hiddenPadding;
        public float HiddenFront => _hiddenFront;
        public float LowerReach => _lowerReach;
        public float RecallWait => _recallWait;
        public float RecallDuration => _recallDuration;
        public float MountDuration => _mountDuration;
    }
}

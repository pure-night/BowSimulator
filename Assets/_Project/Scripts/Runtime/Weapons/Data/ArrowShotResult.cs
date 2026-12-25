using UnityEngine;

namespace BowSimulator.Weapons
{
    public struct ArrowShotResult
    {
        public bool HasShot;
        public Vector3 TipPosition;
        public Vector3 NockPosition;
        public Vector3 Direction;
        public float InitialSpeedMetersPerSecond;
        public float EnergyJoules;
        public float ArrowMassKg;
        public float DrawRatio;
        public float DrawDistanceMeters;
        public NockSide NockSide;
        public HandSide ShooterBowHand;
        public double ShotTime;
        public string WeaponId;
    }
}

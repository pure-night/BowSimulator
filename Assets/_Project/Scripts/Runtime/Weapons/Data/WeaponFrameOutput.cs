namespace BowSimulator.Weapons
{
    public struct WeaponFrameOutput
    {
        public HandVisualState LeftHand;
        public HandVisualState RightHand;
        public WeaponVisualPose Weapon;
        public ArrowShotResult Shot;
        public WeaponActionEvent Events;
    }
}

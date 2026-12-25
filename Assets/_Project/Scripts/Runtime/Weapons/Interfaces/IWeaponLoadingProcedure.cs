namespace BowSimulator.Weapons
{
    public interface IWeaponLoadingProcedure
    {
        bool HasLoadedProjectile { get; }
        bool IsTensionLatched { get; }
        bool UsesTwoHandAlignmentWhenLoaded { get; }
        bool CanRetrieveProjectile { get; }
        bool DoesStringHandReleaseCancelOnLock { get; }
        NockSide CurrentNockSide { get; }

        int GetActiveHands(
            bool hasBowInHand,
            HandSide bowHand,
            bool hasStringHand,
            HandSide stringHand,
            HandSide[] buffer);

        void UpdateTensionState(float drawRatio, bool hasStringHand);

        bool TryLoadProjectile(
            bool hasBowInHand,
            bool isStringHandHoldingArrow,
            bool canNockByGeometry,
            NockSide candidateNockSide,
            bool externalLoadRequested,
            out bool shouldReleaseArrowHandToEmpty);

        bool CanFireNow(float visibleDrawRatio, bool isWallBlocked);

        void OnRetrieved();
        void OnFired();
        void OnCancelled();
        void Reset();
    }
}

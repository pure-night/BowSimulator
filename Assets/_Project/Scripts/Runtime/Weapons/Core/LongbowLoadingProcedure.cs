namespace BowSimulator.Weapons
{
    public sealed class LongbowLoadingProcedure : IWeaponLoadingProcedure
    {
        private bool _hasLoadedProjectile;
        private NockSide _currentNockSide = NockSide.None;

        public bool HasLoadedProjectile => _hasLoadedProjectile;
        public bool IsTensionLatched => false;
        public bool UsesTwoHandAlignmentWhenLoaded => true;
        public bool CanRetrieveProjectile => _hasLoadedProjectile;
        public bool DoesStringHandReleaseCancelOnLock => true;
        public NockSide CurrentNockSide => _currentNockSide;

        public int GetActiveHands(
            bool hasBowInHand,
            HandSide bowHand,
            bool hasStringHand,
            HandSide stringHand,
            HandSide[] buffer)
        {
            if (!_hasLoadedProjectile || !hasBowInHand || !hasStringHand)
            {
                return 0;
            }

            buffer[0] = bowHand;
            buffer[1] = stringHand;
            return 2;
        }

        public void UpdateTensionState(float drawRatio, bool hasStringHand)
        {
            // Longbow does not latch; tension is held directly by the string hand.
        }

        public bool TryLoadProjectile(
            bool hasBowInHand,
            bool isStringHandHoldingArrow,
            bool canNockByGeometry,
            NockSide candidateNockSide,
            bool externalLoadRequested,
            out bool shouldReleaseArrowHandToEmpty)
        {
            shouldReleaseArrowHandToEmpty = false;
            if (_hasLoadedProjectile || !hasBowInHand || !isStringHandHoldingArrow || !canNockByGeometry)
            {
                return false;
            }

            _hasLoadedProjectile = true;
            _currentNockSide = candidateNockSide;
            return true;
        }

        public bool CanFireNow(float visibleDrawRatio, bool isWallBlocked)
        {
            return _hasLoadedProjectile
                && !isWallBlocked
                && visibleDrawRatio >= BowInteractionConfig.FixedMinDrawRatio;
        }

        public void OnRetrieved()
        {
            _hasLoadedProjectile = false;
            _currentNockSide = NockSide.None;
        }

        public void OnFired()
        {
            _hasLoadedProjectile = false;
            _currentNockSide = NockSide.None;
        }

        public void OnCancelled()
        {
            _hasLoadedProjectile = false;
            _currentNockSide = NockSide.None;
        }

        public void Reset()
        {
            _hasLoadedProjectile = false;
            _currentNockSide = NockSide.None;
        }
    }
}

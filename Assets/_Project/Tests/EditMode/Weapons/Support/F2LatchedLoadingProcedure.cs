using BowSimulator.Weapons;

namespace BowSimulator.Tests.EditMode.Weapons
{
    internal sealed class F2LatchedLoadingProcedure : IWeaponLoadingProcedure
    {
        private bool _isLatched;
        private bool _hasLoadedProjectile;

        public bool HasLoadedProjectile => _hasLoadedProjectile;
        public bool IsTensionLatched => _isLatched;
        public bool UsesTwoHandAlignmentWhenLoaded => false;
        public bool CanRetrieveProjectile => false;
        public bool DoesStringHandReleaseCancelOnLock => false;
        public NockSide CurrentNockSide => NockSide.None;

        public int GetActiveHands(
            bool hasBowInHand,
            HandSide bowHand,
            bool hasStringHand,
            HandSide stringHand,
            HandSide[] buffer)
        {
            if (!_hasLoadedProjectile || !hasBowInHand)
            {
                return 0;
            }

            // §7.2: After latching, ONLY the grip hand is an active hand.
            buffer[0] = bowHand;
            return 1;
        }

        public void UpdateTensionState(float drawRatio, bool hasStringHand)
        {
            if (hasStringHand && drawRatio >= 1.0f - 1e-4f)
            {
                _isLatched = true;
            }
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
            if (!hasBowInHand || !_isLatched || _hasLoadedProjectile)
            {
                return false;
            }

            if (!isStringHandHoldingArrow && !externalLoadRequested)
            {
                return false;
            }

            _hasLoadedProjectile = true;
            shouldReleaseArrowHandToEmpty = isStringHandHoldingArrow;
            return true;
        }

        public bool CanFireNow(float visibleDrawRatio, bool isWallBlocked)
        {
            return _isLatched && _hasLoadedProjectile && !isWallBlocked;
        }

        public void OnRetrieved()
        {
            // Latched weapon does not support bow-style retrieve.
        }

        public void OnFired()
        {
            _hasLoadedProjectile = false;
            _isLatched = false;
        }

        public void OnCancelled()
        {
            _hasLoadedProjectile = false;
            _isLatched = false;
        }

        public void Reset()
        {
            _hasLoadedProjectile = false;
            _isLatched = false;
        }
    }
}

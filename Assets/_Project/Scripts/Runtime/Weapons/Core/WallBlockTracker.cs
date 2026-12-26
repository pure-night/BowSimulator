using UnityEngine;

namespace BowSimulator.Weapons
{
    public sealed class WallBlockTracker
    {
        private NullWeaponObstacleQuery _fallback;
        private bool _isBlocked;
        private float _bowHandObstacleOffsetMeters;
        private float _stringHandObstacleOffsetMeters;
        private bool _isArrowTipBlocked;

        public bool IsBlocked => _isBlocked;
        public float BowHandObstacleOffsetMeters => _bowHandObstacleOffsetMeters;
        public float StringHandObstacleOffsetMeters => _stringHandObstacleOffsetMeters;
        public bool IsArrowTipBlocked => _isArrowTipBlocked;

        public void Reset()
        {
            _isBlocked = false;
            _bowHandObstacleOffsetMeters = 0f;
            _stringHandObstacleOffsetMeters = 0f;
            _isArrowTipBlocked = false;
        }

        public bool Update(
            bool hasLoadedProjectile,
            Vector3 unobstructedGripPos,
            Vector3 finalGripPos,
            Vector3 unobstructedNockPos,
            Vector3 finalNockPos,
            Vector3 finalRestPos,
            Vector3 finalTipPos,
            Vector3 finalArrowDir,
            IWeaponObstacleQuery obstacleQuery,
            BowInteractionConfig config)
        {
            if (!hasLoadedProjectile)
            {
                Reset();
                return false;
            }

            _bowHandObstacleOffsetMeters = Vector3.Distance(unobstructedGripPos, finalGripPos);
            _stringHandObstacleOffsetMeters = Vector3.Distance(unobstructedNockPos, finalNockPos);

            IWeaponObstacleQuery query = obstacleQuery ?? (_fallback ??= new NullWeaponObstacleQuery());

            if (!_isBlocked)
            {
                bool tipBlocked = query.IsArrowPathBlocked(
                    finalRestPos,
                    finalTipPos,
                    finalArrowDir,
                    config.ArrowTipBlockStartExtraMeters);
                _isArrowTipBlocked = tipBlocked;

                if (tipBlocked
                    || _bowHandObstacleOffsetMeters > config.ObstacleBlockStartOffsetMeters
                    || _stringHandObstacleOffsetMeters > config.ObstacleBlockStartOffsetMeters)
                {
                    _isBlocked = true;
                }
            }
            else
            {
                bool tipStillBlocked = query.IsArrowPathBlocked(
                    finalRestPos,
                    finalTipPos,
                    finalArrowDir,
                    config.ArrowTipBlockEndExtraMeters);
                _isArrowTipBlocked = tipStillBlocked;

                if (!tipStillBlocked
                    && _bowHandObstacleOffsetMeters < config.ObstacleBlockEndOffsetMeters
                    && _stringHandObstacleOffsetMeters < config.ObstacleBlockEndOffsetMeters)
                {
                    _isBlocked = false;
                }
            }

            return _isBlocked;
        }
    }
}

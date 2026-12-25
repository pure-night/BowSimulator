using UnityEngine;

namespace BowSimulator.RangeArt
{
    /// <summary>
    /// 재질별 착탄 파편입니다. 하나를 장면에 두고 계속 다시 씁니다.
    /// 박힘은 들어온 쪽, 튕김은 나가는 쪽, 관통은 양쪽으로 흩어집니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ImpactEffectVisual : MonoBehaviour
    {
        [SerializeField] private ParticleSystem _fiber;
        [SerializeField] private ParticleSystem _woodChip;
        [SerializeField] private ParticleSystem _soilClod;
        [SerializeField] private ParticleSystem _stoneGrit;
        [SerializeField] private ParticleSystem _spark;
        [SerializeField, Range(1, 32)] private int _debrisCount = 12;
        [SerializeField, Range(0, 16)] private int _sparkCount = 7;
        [SerializeField, Min(0.05f)] private float _debrisSeconds = 0.5f;
        [SerializeField, Min(0.05f)] private float _sparkSeconds = 0.15f;

        public void Configure(
            ParticleSystem fiber, ParticleSystem woodChip, ParticleSystem soilClod,
            ParticleSystem stoneGrit, ParticleSystem spark)
        {
            _fiber = fiber;
            _woodChip = woodChip;
            _soilClod = soilClod;
            _stoneGrit = stoneGrit;
            _spark = spark;
        }

        /// <summary>박힘, 튕김, 떨어짐에 씁니다. 방향은 모두 월드 기준입니다.</summary>
        /// <param name="kind">맞은 표면의 재질</param>
        /// <param name="result">충돌 결과</param>
        /// <param name="point">맞은 점</param>
        /// <param name="normal">표면의 바깥 방향</param>
        /// <param name="travelDirection">맞기 직전 화살이 가던 방향</param>
        public void Play(
            RangeSurfaceKind kind, ImpactResult result, Vector3 point, Vector3 normal, Vector3 travelDirection)
        {
            Vector3 travel = travelDirection.normalized;
            Vector3 direction = result == ImpactResult.Bounce
                ? Vector3.Reflect(travel, normal)
                : (normal - travel).normalized;
            float amount = result == ImpactResult.Drop ? 0.5f : 1f;
            Emit(kind, point, direction, amount);
        }

        /// <summary>얇은 판을 뚫었을 때 씁니다. 들어온 점과 나간 점 양쪽에 파편이 생깁니다.</summary>
        public void PlayPierce(
            RangeSurfaceKind kind, Vector3 entryPoint, Vector3 exitPoint, Vector3 travelDirection)
        {
            Vector3 travel = travelDirection.normalized;
            Emit(kind, entryPoint, -travel, 0.5f);
            Emit(kind, exitPoint, travel, 1f);
        }

        private void Emit(RangeSurfaceKind kind, Vector3 point, Vector3 direction, float amount)
        {
            EmitBurst(GetDebris(kind), point, direction, Mathf.CeilToInt(_debrisCount * amount), 2.2f, 0.75f, _debrisSeconds);
            if (kind == RangeSurfaceKind.StoneMetal)
            {
                EmitBurst(_spark, point, direction, Mathf.CeilToInt(_sparkCount * amount), 5f, 0.6f, _sparkSeconds);
            }
        }

        private ParticleSystem GetDebris(RangeSurfaceKind kind)
        {
            switch (kind)
            {
                case RangeSurfaceKind.Target:
                    return _fiber;
                case RangeSurfaceKind.ThickWood:
                case RangeSurfaceKind.ThinWood:
                    return _woodChip;
                case RangeSurfaceKind.Soil:
                    return _soilClod;
                default:
                    return _stoneGrit;
            }
        }

        private static void EmitBurst(
            ParticleSystem system, Vector3 point, Vector3 direction, int count, float speed, float spread, float seconds)
        {
            if (!system.isPlaying)
            {
                system.Play(false);
            }

            ParticleSystem.EmitParams emit = default;
            for (int i = 0; i < count; i++)
            {
                Vector3 heading = (direction + Random.insideUnitSphere * spread).normalized;
                emit.position = point + direction * 0.01f;
                emit.velocity = heading * (speed * Random.Range(0.35f, 1f));
                emit.startLifetime = seconds * Random.Range(0.7f, 1f);
                emit.startSize = Random.Range(0.6f, 1.4f);
                emit.rotation3D = new Vector3(
                    Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f));
                emit.angularVelocity3D = Random.insideUnitSphere * 720f;
                system.Emit(emit, 1);
            }
        }
    }
}

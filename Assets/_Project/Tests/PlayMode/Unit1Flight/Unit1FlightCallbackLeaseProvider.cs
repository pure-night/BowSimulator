using System;
using System.Threading;
using System.Threading.Tasks;
using BowSimulator.Core;

namespace BowSimulator.Tests.PlayMode.Unit1Flight
{
    /// <summary>
    /// 공개 BindProvider 경로에서 실제 취소 토큰에 동기 콜백을 직접 등록하는 단위 1 탄도 경계 시험 공급자.
    /// </summary>
    internal sealed class Unit1FlightCallbackLeaseProvider : IPrefabProvider
    {
        private readonly GameManager _entry;
        private CancellationTokenRegistration _registration;
        private bool _hasReceivedToken;
        private bool _hasRegistration;

        public event Action OnTokenCancelled;

        internal bool HasReceivedToken => _hasReceivedToken;
        internal int CancellationCallbackCount { get; private set; }
        internal int ReleaseAttempts { get; private set; }
        internal int SuccessfulReleases { get; private set; }

        internal Unit1FlightCallbackLeaseProvider(GameManager entry)
        {
            _entry = entry ?? throw new ArgumentNullException(nameof(entry));
        }

        public ValueTask<PrefabLease> PrepareAsync(CancellationToken cancellationToken)
        {
            _hasReceivedToken = true;
            _registration = cancellationToken.Register(HandleTokenCancelled);
            _hasRegistration = true;

            var lease = new PrefabLease(_entry.Catalog, _entry.Config, HandleLeaseReleased);
            return new ValueTask<PrefabLease>(lease);
        }

        internal void DisposeRegistration()
        {
            OnTokenCancelled = null;
            if (!_hasRegistration)
            {
                return;
            }

            _hasRegistration = false;
            _registration.Dispose();
        }

        private void HandleTokenCancelled()
        {
            CancellationCallbackCount++;
            OnTokenCancelled?.Invoke();
        }

        private void HandleLeaseReleased()
        {
            ReleaseAttempts++;
            SuccessfulReleases++;
        }
    }
}

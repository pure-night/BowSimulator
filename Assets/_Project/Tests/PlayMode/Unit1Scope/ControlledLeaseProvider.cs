using System;
using System.Threading;
using System.Threading.Tasks;
using BowSimulator.Core;

namespace BowSimulator.Tests.PlayMode.Unit1Scope
{
    /// <summary>지연 완료·늦은 반환·반환 실패를 제어하는 단위 1 PlayMode 시험 공급자.</summary>
    internal sealed class ControlledLeaseProvider : IPrefabProvider
    {
        private readonly TaskCompletionSource<PrefabLease> _source =
            new TaskCompletionSource<PrefabLease>(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly Action _onReleaseOverride;

        internal CancellationToken Token { get; private set; }
        internal int ReleaseAttempts { get; private set; }
        internal int SuccessfulReleases { get; private set; }

        internal ControlledLeaseProvider(Action onReleaseOverride = null)
        {
            _onReleaseOverride = onReleaseOverride;
        }

        public ValueTask<PrefabLease> PrepareAsync(CancellationToken cancellationToken)
        {
            Token = cancellationToken;
            return new ValueTask<PrefabLease>(_source.Task);
        }

        internal PrefabLease CreateLease(GameManager entry)
        {
            return new PrefabLease(entry.Catalog, entry.Config, () =>
            {
                ReleaseAttempts++;
                _onReleaseOverride?.Invoke();
                SuccessfulReleases++;
            });
        }

        internal void Complete(GameManager entry) => _source.TrySetResult(CreateLease(entry));
        internal void Complete(PrefabLease lease) => _source.TrySetResult(lease);
    }
}

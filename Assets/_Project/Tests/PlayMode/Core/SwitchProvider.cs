using System.Threading;
using System.Threading.Tasks;
using BowSimulator.Core;

namespace BowSimulator.Tests.PlayMode.Core
{
    internal sealed class SwitchProvider : IPrefabProvider
    {
        private readonly TaskCompletionSource<PrefabLease> _source = new TaskCompletionSource<PrefabLease>();
        internal CancellationToken Token { get; private set; }
        internal int Releases { get; private set; }

        public ValueTask<PrefabLease> PrepareAsync(CancellationToken cancellationToken)
        {
            Token = cancellationToken;
            return new ValueTask<PrefabLease>(_source.Task);
        }

        internal PrefabLease MakeLease(GameManager entry) =>
            new PrefabLease(entry.Catalog, entry.Config, () => Releases++);

        internal void Complete(GameManager entry) => Complete(MakeLease(entry));
        internal void Complete(PrefabLease lease) => _source.SetResult(lease);
    }
}

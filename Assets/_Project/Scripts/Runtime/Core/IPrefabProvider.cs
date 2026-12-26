using System.Threading;
using System.Threading.Tasks;

namespace BowSimulator.Core
{
    public interface IPrefabProvider
    {
        ValueTask<PrefabLease> PrepareAsync(CancellationToken cancellationToken);
    }
}

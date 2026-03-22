using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Client.Domain;

namespace Client.Application;

public interface IGetWagonsQuery
{
    Task<IReadOnlyList<Wagon>> ExecuteAsync(GetWagonsQueryRequest request, CancellationToken cancellationToken);
}

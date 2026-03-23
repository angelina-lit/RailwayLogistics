using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Api.Domain;

namespace Api.Application;

public interface IGetWagonsQuery
{
    Task<IReadOnlyList<Wagon>> ExecuteAsync(GetWagonsQueryRequest request, CancellationToken cancellationToken);
}

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Client.Domain;

namespace Client.Application;

public interface IWagonGateway
{
    Task<IReadOnlyList<Wagon>> GetWagonsAsync(
        DateTime startUtc,
        DateTime endUtc,
        string timeZoneId,
        CancellationToken cancellationToken);
}

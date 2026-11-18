using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;

namespace QTKD.Application.Features.Contracts;

public sealed class EffectiveContractService(IContractEffectiveRepository repository, TimeProvider clock)
{
    public Task<EffectiveContractRecord> Get(Actor actor, string code, CancellationToken ct, string? at = null)
    {
        var date = ContractCalendar.Today(clock);
        if (at is not null && !AppendixValidator.Date(at, out date))
            throw new BusinessException("VALIDATION", 422);
        return repository.GetAsync(actor, code, date, ct);
    }
}

using QTKD.Application.Features.Contracts;
using QTKD.Domain.Contracts;

namespace QTKD.Application.Common.Interfaces;

/// <summary>Assignment of areas to the services of contracts and appendices that are still being drafted.</summary>
public interface IContractAreaRepository
{
    Task<ContractAreaQueue> PendingAsync(CancellationToken ct);
    /// <summary>Assigns the areas in one transaction and notifies the owner of the document.</summary>
    Task AssignAsync(Actor actor, string code, AssignContractAreas request, CancellationToken ct);
}

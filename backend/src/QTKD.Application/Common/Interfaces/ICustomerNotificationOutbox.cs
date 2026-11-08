namespace QTKD.Application.Common.Interfaces;

/// <summary>Forwards committed customer decisions to the shared durable in-app queue.</summary>
public interface ICustomerNotificationOutbox
{
    Task<int> EnqueuePendingAsync(int batchSize, CancellationToken ct);
}

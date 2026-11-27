using QTKD.Domain.Enums;
namespace QTKD.Domain.Entities;

/// <summary>qtkd.idempotency_request</summary>
public sealed class IdempotencyRequest
{
    public Guid ActorId { get; set; }
    public string Operation { get; set; } = "";
    public string Key { get; set; } = "";
    public string Fingerprint { get; set; } = "";
    public string Response { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

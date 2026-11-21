namespace QTKD.Domain.Entities;

public sealed class CustomerContactPerson
{
    public Guid Id { get; set; }
    public Guid CustomerId { get; set; }
    public string Name { get; set; } = "";
    public string Title { get; set; } = "";
    public string Role { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public bool IsPrimary { get; set; }
    public DateTime? RemovedAt { get; set; }
}

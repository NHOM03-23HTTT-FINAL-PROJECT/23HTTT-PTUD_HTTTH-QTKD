namespace QTKD.Domain.Entities;

public sealed class OutputUnlock
{
    public string PublicCode { get; private set; } = null!;
    public Guid Id { get; set; }
    public Guid PeriodId { get; set; }
    public Guid BaseVersionId { get; set; }
    public Guid? ResultVersionId { get; set; }
    public string Status { get; set; } = "Pending";
    public string Discrepancy { get; set; } = "";
    public string Reason { get; set; } = "";
    public string Basis { get; set; } = "";
    public string Scope { get; set; } = "";
    public string Impact { get; set; } = "";
    public string PaymentReferences { get; set; } = "[]";
    public Guid SubmittedBy { get; set; }
    public DateTime SubmittedAt { get; set; }
    public Guid? DecidedBy { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string? DecisionNote { get; set; }
    public Guid? OpenedBy { get; set; }
    public DateTime? OpenedAt { get; set; }
    public List<OutputUnlockLine> Lines { get; set; } = [];
    public List<OutputUnlockEvidence> Evidence { get; set; } = [];
}

public sealed class OutputUnlockLine
{
    public Guid UnlockId { get; set; }
    public Guid LineId { get; set; }
}

public sealed class OutputUnlockEvidence
{
    public Guid Id { get; set; }
    public Guid UnlockId { get; set; }
    public string Name { get; set; } = "";
    public string StorageKey { get; set; } = "";
    public long Size { get; set; }
}

public sealed class OutputReconciliationHold
{
    public Guid Id { get; set; }
    public Guid LineId { get; set; }
    public int OpenedVersion { get; set; }
    public string Reason { get; set; } = "";
    public string ReportedBy { get; set; } = "";
    public Guid? EvidenceId { get; set; }
    public Guid OpenedBy { get; set; }
    public DateTime OpenedAt { get; set; }
    public Guid? ClosedBy { get; set; }
    public DateTime? ClosedAt { get; set; }
    public int? ClosedVersion { get; set; }
    public string? Conclusion { get; set; }
    public string? Basis { get; set; }
}

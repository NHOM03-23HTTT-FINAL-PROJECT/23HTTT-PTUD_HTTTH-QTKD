namespace QTKD.Application.Features.Pricing;

public sealed record PriceSubmitRequest(int BaseVersion);
public sealed record PriceReviewRequest(Guid RoundId, Guid StepId, int BaseVersion, string Action, string Comment);
public sealed record PriceWithdrawRequest(Guid RoundId, int BaseVersion, string Reason);
public sealed record PriceAssignRequest(Guid RoundId, Guid StepId, int BaseVersion, Guid AssigneeId);

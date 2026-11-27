using System.Text.Json.Serialization;
using QTKD.Application.Common.Interfaces;

namespace QTKD.Application.Features.Pricing;

public sealed record PriceSubmitExpectation(int RoundNo, Guid FirstApproverId, Guid ConfirmationId);
public sealed record PriceSubmitRequest(int BaseVersion,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PriceSubmitExpectation? Expected = null);
public sealed record PriceSubmitConfirmation(Guid Id, string DocumentName, DateTime RecordedAt);
public sealed record PriceSubmitPreview(int Version, int RoundNo, PriceApprover FirstApprover, PriceSubmitConfirmation Confirmation);
public sealed record PriceReviewRequest(Guid RoundId, Guid StepId, int BaseVersion, string Action, string Comment);
public sealed record PriceWithdrawRequest(Guid RoundId, int BaseVersion, string Reason);
public sealed record PriceAssignRequest(Guid RoundId, Guid StepId, int BaseVersion, Guid AssigneeId);

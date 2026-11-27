using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Identity;

namespace QTKD.Application.Features.ContractApprovals;

public sealed class ContractCoordinationService(
    IContractCoordinationRepository repository, IApprovalStore approvals, IIdentityService identity, TimeProvider clock)
{
    public async Task<IReadOnlyList<ReviewCoordination>> List(Guid actorId, Guid? id, CancellationToken ct)
    {
        var user = await identity.User(actorId, ct);
        if (user.Status != "Active" || user.MustChangePassword) throw new ReviewFailure(403, "FORBIDDEN");
        var legal = user.Roles.Any(ContractApprovalService.RoleCodes("legal").Contains)
            && await identity.HasPermission(actorId, "approvals.review-legal", ct);
        var values = await repository.ListAsync(id, ct);
        if (!legal) return values.Where(v => v.Department == user.Department).ToArray();

        var result = new List<ReviewCoordination>();
        foreach (var group in values.GroupBy(v => v.DocumentId))
        {
            var document = await approvals.Read(group.Key, ct);
            if (document?.Steps.Any(s => s.Key == "legal" && s.AssigneeId == actorId) == true)
                result.AddRange(group.Where(v => v.RoundId == document.RoundId));
        }
        return result;
    }

    public async Task<ReviewCoordination> Request(Guid actorId, Guid id, CoordinationRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Content) || request.Content.Length > 4000 || request.Expected.Step != "legal"
            || request.ResponseDueDate is null)
            throw new ReviewFailure(400, "VALIDATION");
        var user = await identity.User(actorId, ct);
        var actor = new ReviewActor(actorId, user.Roles.FirstOrDefault(ContractApprovalService.RoleCodes("legal").Contains) ?? "",
            user.Department, "approvals.review-legal");
        return await repository.InLockedContractAsync(id, async () =>
        {
            var document = await approvals.Read(id, ct) ?? throw new ReviewFailure(404, "NOT_FOUND");
            await repository.AssertReviewerAsync(actor, ct);
            ContractApprovalService.Validate(actor, document, request.Expected, false);
            if (!await repository.DepartmentExistsAsync(request.Department, ct)) throw new ReviewFailure(400, "VALIDATION");
            var attachmentIds = (request.AttachmentIds ?? []).ToHashSet();
            var relatedDocuments = document.Attachments.Where(a => a.Id is Guid attachmentId && attachmentIds.Contains(attachmentId))
                .Select(a => a.Name).ToList();
            if (relatedDocuments.Count != attachmentIds.Count) throw new ReviewFailure(400, "VALIDATION");
            if (request.IncludeDocumentSection)
                relatedDocuments.Add(document.DocumentType == "appendix"
                    ? "Mục 4 – Nội dung điều chỉnh"
                    : "Phạm vi dịch vụ & khu vực thực hiện");
            var value = new ReviewCoordination(Guid.NewGuid(), id, document.RoundId, request.Department,
                request.Content.Trim(), user.FullName, clock.GetUtcNow().UtcDateTime, DocumentCode: document.Code,
                ResponseDueDate: request.ResponseDueDate, RelatedDocuments: relatedDocuments);
            await repository.AppendAsync(actorId, value, null, ct);
            return value;
        }, ct);
    }

    public async Task<ReviewCoordination> Reply(Guid actorId, Guid id, Guid coordinationId, string reply, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(reply) || reply.Length > 4000) throw new ReviewFailure(400, "VALIDATION");
        var user = await identity.User(actorId, ct);
        if (user.Status != "Active" || user.MustChangePassword) throw new ReviewFailure(403, "FORBIDDEN");
        return await repository.InLockedContractAsync(id, async () =>
        {
            var document = await approvals.Read(id, ct) ?? throw new ReviewFailure(404, "NOT_FOUND");
            var value = (await repository.ListAsync(id, ct)).SingleOrDefault(v => v.Id == coordinationId)
                ?? throw new ReviewFailure(404, "NOT_FOUND");
            if (value.Department != user.Department) throw new ReviewFailure(403, "FORBIDDEN");
            var legalStep = document.Steps.SingleOrDefault(s => s.Key == "legal");
            if (value.RoundId != document.RoundId || document.RoundResult != "in-progress"
                || document.Version != document.SubmittedVersion || value.Reply is not null
                || legalStep is not { State: "reviewing", AssigneeId: Guid requester })
                throw new ReviewFailure(409, "STEP_DONE");
            await repository.AssertResponderAsync(actorId, value.Department, ct);
            var updated = value with { Reply = reply.Trim(), RepliedBy = user.FullName, RepliedAt = clock.GetUtcNow().UtcDateTime };
            await repository.AppendAsync(actorId, updated, requester, ct);
            return updated;
        }, ct);
    }
}

using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Notifications;

namespace QTKD.Application.Features.Contracts.Renewals;

public sealed class ContractRenewalService(IContractRenewalRepository repository, IContractFileStorage storage, TimeProvider clock)
{
    public const int MaxFiles = 10;
    public const long MaxFileSize = 20 * 1024 * 1024;
    private const int TextLimit = 4000;

    private DateOnly Today => ContractCalendar.Today(clock);
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<ContractRenewalView> ViewAsync(Actor actor, string contractCode, CancellationToken ct)
    {
        var contract = await repository.ContractAsync(contractCode, false, ct) ?? throw NotFound();
        if (!CanView(actor, contract)) throw NotFound();
        return await View(actor, contract, ct);
    }

    public async Task<RenewalProposalView> ProposalAsync(Actor actor, string code, CancellationToken ct)
    {
        var proposal = await repository.ProposalAsync(code, ct) ?? throw NotFound();
        var contract = await repository.ContractAsync(proposal.ContractId, false, ct) ?? throw NotFound();
        if (!IsOwner(actor, contract) && !IsManager(actor, contract)) throw NotFound();
        return await ProposalView(actor, contract, proposal, ct);
    }

    public async Task<IReadOnlyList<PendingRenewalItem>> PendingAsync(Actor actor, CancellationToken ct) =>
        actor.IsSalesManager && actor.ManagedDepartmentId is Guid department ? await repository.PendingAsync(department, ct) : [];

    public async Task<(string Name, Stream Content)> FileAsync(Actor actor, string code, Guid fileId, CancellationToken ct)
    {
        var proposal = await repository.ProposalAsync(code, ct) ?? throw NotFound();
        var contract = await repository.ContractAsync(proposal.ContractId, false, ct) ?? throw NotFound();
        if (!IsOwner(actor, contract) && !IsManager(actor, contract)) throw NotFound();
        var file = (await repository.FilesAsync(proposal.ProposalId, ct)).SingleOrDefault(f => f.AttachmentId == fileId) ?? throw NotFound();
        return (file.FileName, storage.Open(new FileMetadata(file.AttachmentId, file.FileName, file.FileSize, file.ContentType, file.FilePath)));
    }

    public Task<RenewalProposalView> CreateAsync(Actor actor, string contractCode, RenewalProposalInput input,
        IReadOnlyList<RenewalUpload> uploads, CancellationToken ct) =>
        WithFiles(uploads, staged => repository.InTransactionAsync(async () =>
        {
            var contract = await repository.ContractAsync(contractCode, true, ct) ?? throw NotFound();
            RequireOwner(actor, contract);
            RequireActive(contract);
            if (await repository.OpenProposalAsync(contract.Id, ct) is { } open)
                throw new BusinessException("RENEWAL_OPEN_EXISTS", 409, new { code = open.ProposalCode, status = open.Status });
            Validate(input, contract);
            var now = Now;
            var proposal = new RenewalProposal
            {
                ProposalId = Guid.NewGuid(), ProposalCode = await repository.NextCodeAsync(Today.Year, ct), ContractId = contract.Id,
                ProposedBy = actor.Id, CreatedAt = now, Version = 1,
            };
            Apply(proposal, input, now);
            repository.Add(proposal);
            AddFiles(proposal, staged, actor, now);
            repository.Audit(actor.Id, "RenewalProposal", proposal.ProposalId, "RENEWAL_DRAFTED", null, RenewalProposalStatus.Draft, null);
            if (input.Submit) await Submit(actor, contract, proposal, now, ct);
            await repository.SaveAsync(ct);
            return await ProposalView(actor, contract, proposal, ct);
        }, ct));

    public Task<RenewalProposalView> UpdateAsync(Actor actor, string code, RenewalProposalInput input,
        IReadOnlyList<RenewalUpload> uploads, CancellationToken ct) =>
        WithFiles(uploads, staged => repository.InTransactionAsync(async () =>
        {
            var (contract, proposal) = await Locked(code, ct);
            RequireOwner(actor, contract);
            RequireVersion(proposal, input.Version);
            if (proposal.Status is not (RenewalProposalStatus.Draft or RenewalProposalStatus.AwaitingPayment))
                throw Stale(proposal);
            RequireActive(contract);
            var files = await repository.FilesAsync(proposal.ProposalId, ct);
            var removed = files.Where(f => input.RemoveFiles?.Contains(f.AttachmentId) == true).ToList();
            if (files.Count - removed.Count + staged.Count > MaxFiles) throw TooManyFiles();
            Validate(input, contract);
            var now = Now;
            var before = proposal.Status;
            Apply(proposal, input, now);
            foreach (var file in removed) repository.Remove(file);
            AddFiles(proposal, staged, actor, now);
            repository.Audit(actor.Id, "RenewalProposal", proposal.ProposalId, "RENEWAL_UPDATED", before, proposal.Status, null);
            if (input.Submit) await Submit(actor, contract, proposal, now, ct);
            proposal.Version++;
            await repository.SaveAsync(ct);
            return await ProposalView(actor, contract, proposal, ct);
        }, ct));

    public Task<RenewalProposalView> CancelAsync(Actor actor, string code, RenewalVersionRequest request, CancellationToken ct) =>
        repository.InTransactionAsync(async () =>
        {
            var (contract, proposal) = await Locked(code, ct);
            RequireOwner(actor, contract);
            RequireVersion(proposal, request.Version);
            if (proposal.Status is not (RenewalProposalStatus.Draft or RenewalProposalStatus.PendingDecision or RenewalProposalStatus.AwaitingPayment))
                throw Stale(proposal);
            var reason = Required(request.Reason, "reason", "Nhập lý do hủy đề xuất.");
            var before = proposal.Status;
            Close(proposal, RenewalProposalStatus.Cancelled, reason);
            repository.Audit(actor.Id, "RenewalProposal", proposal.ProposalId, "RENEWAL_CANCELLED", before, proposal.Status, null, reason);
            if (before != RenewalProposalStatus.Draft && await repository.SalesManagerAsync(contract.DepartmentId, ct) is Guid manager)
                repository.Notify(manager, contract.Id, NotificationKinds.RenewalCancelled(proposal.ProposalCode, contract.Code, reason));
            await repository.SaveAsync(ct);
            return await ProposalView(actor, contract, proposal, ct);
        }, ct);

    public Task<RenewalProposalView> DecideAsync(Actor actor, string code, RenewalDecisionRequest request, CancellationToken ct) =>
        repository.InTransactionAsync(async () =>
        {
            var (contract, proposal) = await Locked(code, ct);
            if (!IsManager(actor, contract)) throw new BusinessException("FORBIDDEN", 403);
            RequireVersion(proposal, request.Version);
            if (proposal.Status != RenewalProposalStatus.PendingDecision) throw Stale(proposal);
            RequireActive(contract);
            var comment = request.Comment?.Trim() ?? "";
            var errors = new Dictionary<string, string>();
            if (comment.Length > TextLimit) errors["comment"] = $"Ý kiến tối đa {TextLimit} ký tự.";
            var decision = request.Decision;
            if (decision is not ("approve" or "require-payment" or "return" or "reject")) errors["decision"] = "Chọn quyết định.";
            if (decision == "require-payment" && !proposal.OverdueDebt) errors["decision"] = "Chỉ yêu cầu thanh toán trước khi khách hàng có công nợ quá hạn.";
            if (comment.Length == 0 && (decision != "approve" || proposal.OverdueDebt))
                errors["comment"] = decision == "reject" ? "Nhập lý do không chấp thuận." : "Nhập ý kiến.";
            if (decision == "require-payment" && (request.PaymentDueDate is not DateOnly due || due < Today))
                errors["paymentDueDate"] = "Chọn hạn thanh toán từ hôm nay trở đi.";
            if (errors.Count > 0) throw new BusinessException("VALIDATION", 422, new { fieldErrors = errors });

            var now = Now;
            var before = proposal.Status;
            proposal.DecidedBy = actor.Id;
            proposal.DecidedAt = now;
            proposal.DecisionComment = comment.Length == 0 ? null : comment;
            proposal.UpdatedAt = now;
            proposal.Version++;
            string action;
            switch (decision)
            {
                case "approve":
                    proposal.Status = RenewalProposalStatus.Approved;
                    action = "RENEWAL_APPROVED";
                    break;
                case "require-payment":
                    proposal.Status = RenewalProposalStatus.AwaitingPayment;
                    proposal.PaymentDueDate = request.PaymentDueDate;
                    action = "RENEWAL_PAYMENT_REQUIRED";
                    break;
                case "return":
                    proposal.Status = RenewalProposalStatus.Draft;
                    action = "RENEWAL_RETURNED";
                    break;
                default:
                    proposal.Status = RenewalProposalStatus.Rejected;
                    action = "RENEWAL_REJECTED";
                    break;
            }
            repository.Audit(actor.Id, "RenewalProposal", proposal.ProposalId, action, before, proposal.Status, null, proposal.DecisionComment);
            repository.Notify(contract.OwnerId, contract.Id, NotificationKinds.RenewalDecided(proposal.ProposalCode, contract.Code, decision!, proposal.DecisionComment));
            if (decision == "reject")
                await RecordNonRenewal(actor, contract, NonRenewalReason.ManagerRejected, null, comment, proposal.ProposalId, now, ct);
            await repository.SaveAsync(ct);
            return await ProposalView(actor, contract, proposal, ct);
        }, ct);

    public Task<RenewalProposalView> LinkAppendixAsync(Actor actor, string code, RenewalAppendixRequest request, CancellationToken ct) =>
        repository.InTransactionAsync(async () =>
        {
            var (contract, proposal) = await Locked(code, ct);
            RequireOwner(actor, contract);
            RequireVersion(proposal, request.Version);
            if (proposal.Status != RenewalProposalStatus.Approved || proposal.AppendixId is not null) throw Stale(proposal);
            var appendix = await repository.AppendixAsync(request.AppendixCode?.Trim() ?? "", ct);
            if (appendix is null || appendix.ParentId != contract.Id || !appendix.Extension)
                throw new BusinessException("VALIDATION", 422, new { fieldErrors = new Dictionary<string, string> { ["appendixCode"] = "Phụ lục không phải phụ lục gia hạn của hợp đồng này." } });
            proposal.AppendixId = appendix.Id;
            proposal.UpdatedAt = Now;
            proposal.Version++;
            repository.Audit(actor.Id, "RenewalProposal", proposal.ProposalId, "RENEWAL_APPENDIX_LINKED", proposal.Status, proposal.Status,
                new { appendixCode = appendix.Code });
            await repository.SaveAsync(ct);
            return await ProposalView(actor, contract, proposal, ct);
        }, ct);

    public Task<ContractRenewalView> RecordNonRenewalAsync(Actor actor, string contractCode, NonRenewalRequest request, CancellationToken ct) =>
        repository.InTransactionAsync(async () =>
        {
            var contract = await repository.ContractAsync(contractCode, true, ct) ?? throw NotFound();
            RequireOwner(actor, contract);
            RequireActive(contract);
            var facts = await repository.StatusAsync(contract, ct);
            if (facts.Extended)
                throw new BusinessException("RENEWAL_EXTENDED", 409, new { appendixCode = facts.Appendix?.Code, currentEnd = contract.CurrentEnd });
            if (await repository.CurrentNonRenewalAsync(contract.Id, ct) is not null)
                throw new BusinessException("NON_RENEWAL_EXISTS", 409);
            var errors = new Dictionary<string, string>();
            if (request.Reason is not (NonRenewalReason.CustomerDeclined or NonRenewalReason.Other)) errors["reason"] = "Chọn lý do.";
            if (request.NoticeDate is not DateOnly notice) errors["noticeDate"] = "Nhập ngày khách hàng thông báo.";
            else if (notice > Today) errors["noticeDate"] = "Ngày khách hàng thông báo không được sau hôm nay.";
            var note = request.Note?.Trim() ?? "";
            if (note.Length > TextLimit) errors["note"] = $"Ghi chú tối đa {TextLimit} ký tự.";
            else if (request.Reason == NonRenewalReason.Other && note.Length == 0) errors["note"] = "Nhập ghi chú khi chọn lý do Khác.";
            if (errors.Count > 0) throw new BusinessException("VALIDATION", 422, new { fieldErrors = errors });

            var now = Now;
            if (await repository.OpenProposalAsync(contract.Id, ct) is { } open)
            {
                var before = open.Status;
                Close(open, RenewalProposalStatus.Closed, "Đã ghi nhận không gia hạn hợp đồng.");
                repository.Audit(actor.Id, "RenewalProposal", open.ProposalId, "RENEWAL_CLOSED", before, open.Status, null, open.CloseReason);
            }
            await RecordNonRenewal(actor, contract, request.Reason!, request.NoticeDate, note.Length == 0 ? null : note, null, now, ct);
            await repository.SaveAsync(ct);
            return await View(actor, contract, ct);
        }, ct);

    public Task<ContractRenewalView> ResendNoticeAsync(Actor actor, string contractCode, CancellationToken ct) =>
        repository.InTransactionAsync(async () =>
        {
            var contract = await repository.ContractAsync(contractCode, true, ct) ?? throw NotFound();
            RequireOwner(actor, contract);
            if (!await CanResend(contract, ct)) throw new BusinessException("NOTICE_NOT_ALLOWED", 409, new { status = contract.Status });
            await repository.AddEndNoticeAsync(contract, actor.Id, ct);
            await repository.SaveAsync(ct);
            return await View(actor, contract, ct);
        }, ct);

    private async Task RecordNonRenewal(Actor actor, RenewalContract contract, string reason, DateOnly? noticeDate, string? note,
        Guid? proposalId, DateTime now, CancellationToken ct)
    {
        if (await repository.CurrentNonRenewalAsync(contract.Id, ct) is { } current) current.SupersededAt = now;
        repository.Add(new ContractNonRenewal
        {
            NonRenewalId = Guid.NewGuid(), ContractId = contract.Id, Reason = reason, NoticeDate = noticeDate, Note = note,
            ProposalId = proposalId, RecordedBy = actor.Id, RecordedAt = now,
        });
        repository.Audit(actor.Id, "Contract", contract.Id, "CONTRACT_NOT_RENEWED", null, null, new { reason, noticeDate, note });
        await repository.AddEndNoticeAsync(contract, actor.Id, ct);
    }

    private async Task Submit(Actor actor, RenewalContract contract, RenewalProposal proposal, DateTime now, CancellationToken ct)
    {
        var manager = await repository.SalesManagerAsync(contract.DepartmentId, ct) ?? throw new BusinessException("NO_APPROVER");
        var before = proposal.Status;
        proposal.Status = RenewalProposalStatus.PendingDecision;
        proposal.SubmittedAt = now;
        proposal.PaymentDueDate = null;
        if (await repository.CurrentNonRenewalAsync(contract.Id, ct) is { } current) current.SupersededAt = now;
        repository.Audit(actor.Id, "RenewalProposal", proposal.ProposalId, "RENEWAL_SUBMITTED", before, proposal.Status, null);
        repository.Notify(manager, contract.Id, NotificationKinds.RenewalSubmitted(proposal.ProposalCode, contract.Code, contract.CustomerName));
    }

    private async Task<ContractRenewalView> View(Actor actor, RenewalContract contract, CancellationToken ct)
    {
        var active = contract.Status == "Active";
        var facts = await repository.StatusAsync(contract, ct);
        var open = await repository.OpenProposalAsync(contract.Id, ct);
        var nonRenewal = await repository.CurrentNonRenewalAsync(contract.Id, ct);
        var notices = await repository.NoticesAsync(contract.Id, ct);
        var status = active || contract.Status == "Expired"
            ? RenewalState.Of(facts.PendingExtension, facts.Extended, nonRenewal is not null, open?.Status)
            : null;
        var owner = IsOwner(actor, contract);
        var groups = (await repository.EndNoticeRecipientsAsync(contract.Id, ct)).Select(r => r.Group).Distinct().ToList();
        return new ContractRenewalView(
            contract.Code, contract.Status, status, contract.CurrentEnd,
            active ? contract.CurrentEnd.DayNumber - Today.DayNumber : null,
            open is null ? null : new RenewalSummary(open.ProposalCode, open.Status),
            nonRenewal is null ? null : new NonRenewalItem(nonRenewal.Reason, nonRenewal.NoticeDate, nonRenewal.Note,
                await repository.UserNameAsync(nonRenewal.RecordedBy, ct), nonRenewal.RecordedAt),
            notices, groups, facts.Appendix,
            CanPropose: owner && active && open is null,
            CanRecordNonRenewal: owner && active && nonRenewal is null && !facts.Extended,
            CanResendNotice: owner && await CanResend(contract, ct));
    }

    private async Task<bool> CanResend(RenewalContract contract, CancellationToken ct) =>
        contract.Status == "Expired" || contract.Status == "Active" && await repository.CurrentNonRenewalAsync(contract.Id, ct) is not null;

    private async Task<RenewalProposalView> ProposalView(Actor actor, RenewalContract contract, RenewalProposal p, CancellationToken ct)
    {
        var owner = IsOwner(actor, contract);
        var active = contract.Status == "Active";
        var files = await repository.FilesAsync(p.ProposalId, ct);
        var appendix = p.AppendixId is null ? null : await repository.ContractAsync(p.AppendixId.Value, false, ct);
        return new RenewalProposalView(
            p.ProposalCode, p.Status, p.Version, contract.Code, contract.Title, contract.CustomerName, contract.OwnerName, contract.Status,
            contract.StartDate, contract.CurrentEnd, contract.CurrentEnd.DayNumber - Today.DayNumber,
            p.NewEndDate, p.AdjustPrice, p.AdjustTerms, p.AdjustmentNote, p.DiscussedOn, p.ContactName, p.DiscussionNote,
            p.OverdueDebt, p.DebtNote, p.PaymentDueDate, p.DecidedBy is Guid by ? await repository.UserNameAsync(by, ct) : null,
            p.DecidedAt, p.DecisionComment, p.CloseReason, appendix?.Code, p.SubmittedAt,
            files.Select(f => new RenewalFileItem(f.AttachmentId, f.FileName, f.FileSize)).ToList(),
            await repository.HistoryAsync(p.ProposalId, ct),
            new RenewalActions(
                Edit: owner && active && p.Status is RenewalProposalStatus.Draft or RenewalProposalStatus.AwaitingPayment,
                Submit: owner && active && p.Status is RenewalProposalStatus.Draft or RenewalProposalStatus.AwaitingPayment,
                Cancel: owner && p.Status is RenewalProposalStatus.Draft or RenewalProposalStatus.PendingDecision or RenewalProposalStatus.AwaitingPayment,
                Decide: IsManager(actor, contract) && active && p.Status == RenewalProposalStatus.PendingDecision,
                CreateAppendix: owner && active && p.Status == RenewalProposalStatus.Approved && p.AppendixId is null));
    }

    private void Validate(RenewalProposalInput input, RenewalContract contract)
    {
        var errors = new Dictionary<string, string>();
        if (input.NewEndDate is not DateOnly end) errors["newEndDate"] = "Nhập ngày kết thúc mới dự kiến.";
        else if (end <= contract.CurrentEnd) errors["newEndDate"] = $"Ngày kết thúc mới phải sau ngày kết thúc hiện hành {contract.CurrentEnd:dd/MM/yyyy}.";
        if (input.AdjustmentNote?.Trim().Length > TextLimit) errors["adjustmentNote"] = $"Mô tả điều chỉnh tối đa {TextLimit} ký tự.";
        else if ((input.AdjustPrice || input.AdjustTerms) && string.IsNullOrWhiteSpace(input.AdjustmentNote))
            errors["adjustmentNote"] = "Mô tả nội dung điều chỉnh.";
        if (input.DiscussedOn is not DateOnly discussed) errors["discussedOn"] = "Nhập ngày trao đổi.";
        else if (discussed > Today) errors["discussedOn"] = "Ngày trao đổi không được sau hôm nay.";
        if (string.IsNullOrWhiteSpace(input.ContactName)) errors["contactName"] = "Nhập người liên hệ.";
        else if (input.ContactName.Trim().Length > 200) errors["contactName"] = "Người liên hệ tối đa 200 ký tự.";
        if (string.IsNullOrWhiteSpace(input.DiscussionNote)) errors["discussionNote"] = "Nhập nội dung trao đổi.";
        else if (input.DiscussionNote.Trim().Length > TextLimit) errors["discussionNote"] = $"Nội dung tối đa {TextLimit} ký tự.";
        if (input.OverdueDebt is null) errors["overdueDebt"] = "Chọn tình hình công nợ.";
        if (input.DebtNote?.Trim().Length > TextLimit) errors["debtNote"] = $"Ghi chú tối đa {TextLimit} ký tự.";
        if (errors.Count > 0) throw new BusinessException("VALIDATION", 422, new { fieldErrors = errors });
    }

    private static void Apply(RenewalProposal p, RenewalProposalInput input, DateTime now)
    {
        p.NewEndDate = input.NewEndDate!.Value;
        p.AdjustPrice = input.AdjustPrice;
        p.AdjustTerms = input.AdjustTerms;
        p.AdjustmentNote = Blank(input.AdjustmentNote);
        p.DiscussedOn = input.DiscussedOn!.Value;
        p.ContactName = input.ContactName!.Trim();
        p.DiscussionNote = input.DiscussionNote!.Trim();
        p.OverdueDebt = input.OverdueDebt!.Value;
        p.DebtNote = Blank(input.DebtNote);
        p.UpdatedAt = now;
    }

    private void AddFiles(RenewalProposal proposal, IReadOnlyList<StagedContractFile> staged, Actor actor, DateTime now)
    {
        foreach (var file in staged)
            repository.Add(new Attachment
            {
                AttachmentId = Guid.NewGuid(), RecordType = DocumentRecordType.RenewalProposal, RenewalProposalId = proposal.ProposalId,
                FileName = file.Name, FilePath = file.StorageKey, FileSize = file.Size, ContentType = "application/octet-stream",
                UploadedBy = actor.Id, UploadedAt = now,
            });
    }

    private async Task<T> WithFiles<T>(IReadOnlyList<RenewalUpload> uploads, Func<IReadOnlyList<StagedContractFile>, Task<T>> work)
    {
        if (uploads.Count > MaxFiles || uploads.Any(u => u.Length is <= 0 or > MaxFileSize || string.IsNullOrWhiteSpace(Path.GetFileName(u.FileName))))
            throw TooManyFiles();
        var staged = new List<StagedContractFile>();
        try
        {
            foreach (var upload in uploads)
                staged.Add(await storage.StageAsync(upload.Content, Path.GetFileName(upload.FileName.Replace('\\', '/')), upload.Length, CancellationToken.None));
            return await work(staged);
        }
        catch
        {
            foreach (var file in staged) storage.Discard(file);
            throw;
        }
    }

    private async Task<(RenewalContract Contract, RenewalProposal Proposal)> Locked(string code, CancellationToken ct)
    {
        var locked = await repository.LockProposalAsync(code, ct) ?? throw NotFound();
        return (locked.Contract, locked.Proposal);
    }

    private void Close(RenewalProposal proposal, string status, string reason)
    {
        proposal.Status = status;
        proposal.CloseReason = reason;
        proposal.UpdatedAt = Now;
        proposal.Version++;
    }

    private static bool IsOwner(Actor actor, RenewalContract contract) => actor.IsSalesStaff && actor.Id == contract.OwnerId;
    private static bool IsManager(Actor actor, RenewalContract contract) =>
        actor.IsSalesManager && actor.ManagedDepartmentId is Guid managed && managed == contract.DepartmentId;
    private static bool CanView(Actor actor, RenewalContract contract) =>
        IsOwner(actor, contract) || IsManager(actor, contract) || actor.Role is "BoardMember" or "BoardChair" or "LegalManager";

    private static void RequireOwner(Actor actor, RenewalContract contract)
    {
        if (!IsOwner(actor, contract)) throw new BusinessException("NOT_OWNER", 403);
    }

    private static void RequireActive(RenewalContract contract)
    {
        if (contract.Status != "Active") throw new BusinessException("CONTRACT_NOT_ACTIVE", 409, new { status = contract.Status });
    }

    private static void RequireVersion(RenewalProposal proposal, int? version)
    {
        if (version != proposal.Version) throw Stale(proposal);
    }

    private static BusinessException Stale(RenewalProposal proposal) =>
        new("CONFLICT", 409, new { status = proposal.Status, version = proposal.Version });

    private static BusinessException NotFound() => new("NOT_FOUND", 404);

    private static BusinessException TooManyFiles() =>
        new("VALIDATION", 422, new { fieldErrors = new Dictionary<string, string> { ["files"] = $"Tối đa {MaxFiles} tệp, mỗi tệp không quá 20 MB." } });

    private static string Required(string? value, string field, string message)
    {
        var text = value?.Trim() ?? "";
        if (text.Length is 0 or > TextLimit)
            throw new BusinessException("VALIDATION", 422, new { fieldErrors = new Dictionary<string, string> { [field] = message } });
        return text;
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

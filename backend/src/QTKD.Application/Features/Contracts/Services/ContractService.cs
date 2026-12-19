using System.Globalization;
using System.Text.Json.Nodes;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;
using QTKD.Application.Features.ContractApprovals;

namespace QTKD.Application.Features.Contracts;

public partial class ContractService
{
    private readonly IContractManagementRepository _management;

    private readonly IContractRepository _contracts;

    private readonly IContractFileStorage? _files;

    private readonly IDocumentDraftRepository? _drafts;

    public ContractService(IContractManagementRepository management, IContractRepository contracts, IContractFileStorage? files = null,
        IDocumentDraftRepository? drafts = null)
    {
        _management = management;
        _contracts = contracts;
        _files = files;
        _drafts = drafts;
    }

    /// <summary>SYS-CTR-04 bước 3–5: kiểm tra hồ sơ trước khi hiển thị hộp thoại xác nhận.</summary>
    public async Task<JsonObject> SubmitCheck(Actor actor, string code, CancellationToken ct)
    {
        var current = await Find(actor, code, ct);
        var reviewer = await CheckSubmit(actor, current, false, ct);

        return new JsonObject
        {
            ["salesReviewer"] = reviewer.Name,
            ["resubmit"] = current.Status == "RevisionRequested"
        };
    }

    /// <summary>SYS-CTR-04 bước 6–9: tạo lượt duyệt và giao bước đầu cho Trưởng phòng KD.</summary>
    public async Task<JsonObject> Submit(Actor actor, string code, string key, CancellationToken ct)
    {
        var result = await _contracts.IdempotentAsync(actor, $"contracts:{code}:submit", Key(key), new { code }, () => SubmitIn(actor, code, ct), ct);

        // A replayed response is only returned while the contract is still in the actor's scope.
        if (result["replayed"]?.GetValue<bool>() == true && result["contract"]?["code"] is JsonValue replayed)
        {
            await Find(actor, replayed.GetValue<string>(), ct);
        }

        return result;
    }

    private async Task<JsonObject> SubmitIn(Actor actor, string code, CancellationToken ct)
    {
        ContractRecord current;
        SalesReviewer reviewer;
        // The status only changes if nobody changed the contract since it was read; otherwise read and check again.
        do
        {
            current = await Find(actor, code, ct);
            reviewer = await CheckSubmit(actor, current, true, ct);
        }
        while (!await _contracts.TryMarkSubmittedAsync(current.Id, current.Status, current.Version, ct));

        // This transaction now holds the contract row, so a cancellation request created meanwhile is visible.
        await NoPendingCancellation(current.Id, ct);

        var no = await _contracts.StartRoundAsync(current.Id, actor.Id, reviewer.Id, ct);
        await _contracts.NotifyAsync(reviewer.Id, current.Id, $"Hồ sơ {code} – {current.Title} cần Rà soát kinh doanh.", ct);

        var before = Detail(current, actor);
        var next = Detail(await Find(actor, code, ct), actor);
        var audited = next.DeepClone().AsObject();
        audited["auditActor"] = new JsonObject
        {
            ["id"] = actor.Id.ToString(),
            ["name"] = actor.Name,
            ["role"] = actor.Role,
            ["departmentId"] = actor.DepartmentId.ToString()
        };
        await _contracts.AuditAsync(current.Id, "CONTRACT_SUBMITTED", actor.Id, current.Status, "Submitted", before, audited,
            current.Status == "RevisionRequested" ? $"Trình lại, lượt {no}" : $"Lượt {no}", ct);

        return new JsonObject
        {
            ["contract"] = next,
            ["replayed"] = false
        };
    }

    /// <summary>Bước 3–4 và E1–E5; trả về Trưởng phòng KD quản lý phòng sở hữu hồ sơ.</summary>
    private async Task<SalesReviewer> CheckSubmit(Actor actor, ContractRecord current, bool submitting, CancellationToken ct)
    {
        ContractRules.RequireOwner(actor, current.OwnerId);
        ContractRules.RequireEditable(current.Status);
        if (submitting)
        {
            await NoPendingCancellation(current.Id, ct);
        }

        var missing = new List<string>();
        if (current.Items.Count == 0)
        {
            missing.Add("Ít nhất một hạng mục dịch vụ");
        }

        missing.AddRange(current.Items
            .Where(s => s.RequiresArea && string.IsNullOrEmpty(s.AreaCode))
            .Select(s => $"Khu vực thực hiện của \"{s.ServiceName}\" (chờ Trưởng phòng Khai thác gán)"));

        if (current.Attachments.Count == 0)
        {
            missing.Add("Tệp hợp đồng hoặc tài liệu đính kèm (ít nhất 1 tệp)");
        }

        if (!await _contracts.HasPriceListAsync(current.Id, ct))
            missing.Add("Ít nhất một bảng giá của hợp đồng");
        else
            missing.AddRange((await _contracts.UnconfirmedPriceListsAsync(current.Id, ct)).Select(c => $"Khách hàng đồng ý bảng giá {c}"));

        if (missing.Count > 0)
        {
            throw new BusinessException("MISSING", 409, new { items = missing });
        }

        var suspended = await _contracts.InactiveAreaItemsAsync(current.Id, ct);
        if (suspended.Count > 0)
        {
            throw new BusinessException("AREA_INACTIVE", 409, new { items = suspended });
        }

        return await _contracts.FindSalesReviewerAsync(current.Id, ct) ?? throw new BusinessException("NO_APPROVER", 409);
    }

    private async Task NoPendingCancellation(Guid id, CancellationToken ct)
    {
        if (await _contracts.HasPendingCancellationAsync(id, ct))
        {
            throw new BusinessException("CANCELLATION_PENDING");
        }
    }

    private async Task<ContractRecord> Find(Actor actor, string code, CancellationToken ct) =>
        await _contracts.FindAsync(actor, code, ct) ?? throw new BusinessException("NOT_FOUND", 404);

    public static string Key(string? key)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > 128)
        {
            throw new BusinessException("IDEMPOTENCY_KEY_REQUIRED", 400);
        }

        return key;
    }
}

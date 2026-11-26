using System.Net;
using System.Net.Mail;
using System.Text;
using System.Text.Json;
using QTKD.Application.Common.Interfaces;
using QTKD.Application.Features.Contracts;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;

namespace QTKD.Application.Features.Pricing;

/// <summary>SYS-PRC-02 – Gửi bảng giá dự thảo và ghi nhận xác nhận của khách hàng, plus the price list list/detail reads.</summary>
public sealed class PriceConfirmationService(IPriceListRepository repository, IContractFileStorage files, IPriceMailSender mail, TimeProvider time)
{
    public const string SendPurpose = "PriceListDraft";
    private static readonly PriceListStatus[] Open = [PriceListStatus.Draft, PriceListStatus.RevisionRequested, PriceListStatus.Rejected];
    private static readonly string[] DocumentTypes = [".pdf", ".doc", ".docx", ".xls", ".xlsx", ".jpg", ".jpeg", ".png", ".eml", ".msg"];
    private static readonly string[] ExportFormats = ["docx"];

    private static void Require(Actor actor) { if (!actor.IsSalesStaff) throw new BusinessException("FORBIDDEN", 403); }
    private static void View(Actor actor) { if (!actor.CanViewContracts) throw new BusinessException("FORBIDDEN", 403); }

    private async Task<PriceListView> Find(Actor actor, string code, CancellationToken ct) =>
        await repository.GetAsync(actor, code, ct) ?? throw new BusinessException("NOT_FOUND", 404);

    private static void RequireOpen(PriceListView p)
    {
        if (!Open.Contains(p.Status))
            throw new BusinessException("PRICE_LIST_STATUS", 409, new { status = p.Status.ToString() });
    }

    // ---- reads ------------------------------------------------------------------------------------------------------

    public async Task<object> List(Actor actor, CancellationToken ct)
    {
        View(actor);
        var lists = await repository.ListAsync(actor, ct);
        var activity = await repository.ActivityAsync(lists.Select(l => l.Id).ToList(), ct);
        return new
        {
            items = lists.OrderByDescending(l => l.CreatedAt).Select(l => new
            {
                l.Code, l.ContractCode, l.CustomerCode, l.CustomerName, l.VersionNo, status = l.Status.ToString(), l.EffectiveFrom, l.EffectiveTo,
                lineCount = l.Lines.Count, createdBy = l.CreatedByName, l.CreatedAt,
                confirmation = PriceConfirmation.Compute(l.Version,
                    activity.Sends.Where(s => s.PriceListId == l.Id), activity.Responses.Where(r => r.PriceListId == l.Id)).ToString()
            })
        };
    }

    public async Task<object> Get(Actor actor, string code, CancellationToken ct)
    {
        View(actor);
        return await Detail(actor, await Find(actor, code, ct), ct);
    }

    private async Task<object> Detail(Actor actor, PriceListView p, CancellationToken ct)
    {
        var contact = await repository.CustomerContactAsync(p.CustomerCode, ct);
        var activity = await repository.ActivityAsync([p.Id], ct);
        var state = PriceConfirmation.Compute(p.Version, activity.Sends, activity.Responses);
        var sends = activity.Sends.OrderBy(s => s.At).ToList();
        int Round(Guid? sendId) => sendId == null ? 0 : sends.FindIndex(s => s.Id == sendId) + 1;
        var latest = sends.LastOrDefault(s => s.Version == p.Version);
        var open = Open.Contains(p.Status);
        var history = sends.Select((s, i) => (At: s.At, Row: (object)new
            {
                id = s.Id, round = i + 1, kind = "Send", channel = s.Channel, s.Version, at = s.At, by = s.By, recipient = s.Recipient, subject = s.Subject,
                detail = SendDetail(s), outdated = s.Version != p.Version
            }))
            .Concat(activity.Responses.Select(r => (At: r.RecordedAt, Row: (object)new
            {
                id = r.Id, round = Round(r.SendId), kind = r.Result.ToString(), channel = (string?)null, r.Version, at = r.RecordedAt, by = r.By, recipient = (string?)null,
                subject = (string?)null, detail = ResponseDetail(r), outdated = r.Version != p.Version, documentName = r.DocumentName
            })))
            .OrderBy(x => x.At).Select(x => x.Row).ToList();
        return new
        {
            priceList = new
            {
                p.Id, p.Code, p.ContractCode, p.ContractTitle, p.ContractStart, p.ContractEnd, p.CustomerCode, p.CustomerName, p.VersionNo, p.Version, status = p.Status.ToString(),
                p.EffectiveFrom, p.EffectiveTo, createdBy = p.CreatedByName, p.CreatedAt, updatedAt = p.UpdatedAt ?? p.CreatedAt, p.Cancellation,
                lines = p.Lines.Select(l => new { l.ServiceId, l.ServiceName, l.AreaId, l.AreaName, l.Unit, l.UnitPrice, l.TaxRate })
            },
            customerContact = contact,
            confirmation = new
            {
                state = state.ToString(),
                latestSendAt = latest?.At, latestSendChannel = latest?.Channel,
                canSend = open && actor.IsSalesStaff,
                canRecord = open && actor.IsSalesStaff && latest != null,
                canSubmit = open && state == ConfirmationState.Agreed,
                canCancel = open && actor.IsSalesStaff && p.OwnerId == actor.Id,
                isOwner = p.OwnerId == actor.Id
            },
            history,
            versions = await Versions(actor, p, ct)
        };
    }

    /// <summary>Lists linked to this one by their source list, limited to what the actor may read.</summary>
    private async Task<object> Versions(Actor actor, PriceListView p, CancellationToken ct)
    {
        var lists = (await repository.ListAsync(actor, ct)).Where(l => l.ContractCode == p.ContractCode).ToDictionary(l => l.Id);
        lists[p.Id] = p;
        Guid Root(PriceListView l)
        {
            var seen = new HashSet<Guid>();
            while (seen.Add(l.Id) && l.ParentId is Guid parent && lists.TryGetValue(parent, out var next)) l = next;
            return l.Id;
        }
        var root = Root(p);
        return lists.Values.Where(l => Root(l) == root).OrderBy(l => l.VersionNo).ThenBy(l => l.CreatedAt).Select(l => new
        {
            l.Code, l.VersionNo, status = l.Status.ToString(), l.EffectiveFrom, l.EffectiveTo,
            sourceCode = l.ParentId is Guid parent && lists.TryGetValue(parent, out var source) ? source.Code : null,
            lines = l.Lines.Select(x => new { x.ServiceId, x.ServiceName, x.AreaId, x.AreaName, x.Unit, x.UnitPrice, x.TaxRate })
        }).ToList();
    }

    private static string? Read(string? json, string name)
    {
        if (string.IsNullOrEmpty(json)) return null;
        try { return JsonDocument.Parse(json).RootElement.TryGetProperty(name, out var v) ? v.ToString() : null; }
        catch (JsonException) { return null; }
    }

    private static string SendDetail(PriceListSend s) => s.Channel == "ExportFile"
        ? $"Trao trực tiếp cho {s.Recipient} · {Read(s.Payload, "fileName")}" : $"Đến {s.Recipient} · {Read(s.Payload, "fileName")}";

    private static string ResponseDetail(PriceListResponse r) => Read(r.Snapshot, "note") ?? "";

    // ---- send (steps 1–4, A5) -----------------------------------------------------------------------------------------

    public async Task<object> Send(Actor actor, string code, SendPriceList request, CancellationToken ct, Guid? handoverId = null)
    {
        Require(actor);
        var p = await Find(actor, code, ct);
        if (request.Channel == "Email")
        {
            RequireOpen(p);
            if (request.ContentVersion.HasValue && request.ContentVersion != p.Version) throw new BusinessException("PRICE_LIST_CHANGED", 409);
        }
        var errors = new Dictionary<string, string>();
        var email = request.Channel == "Email";
        var now = time.GetUtcNow().UtcDateTime;
        string recipient, body = (request.Body ?? "").Trim(), format = "";
        string? subject = null;
        DateOnly? handover = null;
        if (email)
        {
            recipient = (request.Recipient ?? "").Trim();
            if (recipient.Length == 0) errors["recipient"] = "Nhập người nhận.";
            else if (!IsEmail(recipient)) errors["recipient"] = "Địa chỉ email người nhận không hợp lệ.";
            subject = (request.Subject ?? "").Trim();
            if (subject.Length == 0) errors["subject"] = "Nhập tiêu đề email.";
            else if (subject.Length > 200) errors["subject"] = "Tiêu đề tối đa 200 ký tự.";
            if (body.Length > 5000) errors["body"] = "Nội dung tối đa 5000 ký tự.";
            format = "docx";
        }
        else if (request.Channel == "ExportFile")
        {
            recipient = (request.RecipientName ?? "").Trim();
            if (recipient.Length == 0) errors["recipientName"] = "Nhập người nhận trực tiếp.";
            else if (recipient.Length > 254) errors["recipientName"] = "Tối đa 254 ký tự.";
            format = (request.Format ?? "").Trim().ToLowerInvariant();
            if (!ExportFormats.Contains(format)) errors["format"] = "Chọn định dạng file.";
            if (!DateOnly.TryParseExact(request.HandoverDate, "yyyy-MM-dd", out var d)) errors["handoverDate"] = "Nhập ngày trao theo định dạng yyyy-MM-dd.";
            else if (d > ContractCalendar.Today(time)) errors["handoverDate"] = "Ngày trao không được sau hôm nay.";
            else handover = d;
            body = "";
        }
        else { recipient = ""; errors["channel"] = "Chọn hình thức gửi: Gửi qua email hoặc Export file."; }
        if (errors.Count > 0) throw new BusinessException("VALIDATION", 422, new { fieldErrors = errors });

        if (!email && (handoverId == null || request.ContentVersion == null)) throw new BusinessException("HANDOVER_DOWNLOAD_REQUIRED", 409);
        var version = request.ContentVersion ?? p.Version;
        // The sent content is the version being sent (version changes whenever the lines or dates are edited, US-PRC-04).
        var contentAt = p.UpdatedAt ?? p.CreatedAt;
        var fileName = FileName(p, format);
        var payload = JsonSerializer.Serialize(new
        {
            fileName, format, version = p.Version, contentAt, lineCount = p.Lines.Count,
            effectiveFrom = p.EffectiveFrom?.ToString("yyyy-MM-dd"), effectiveTo = p.EffectiveTo?.ToString("yyyy-MM-dd"),
            handoverDate = handover?.ToString("yyyy-MM-dd")
        });
        async Task Deliver()
        {
            var attachment = BuildExport(p, "docx");
            try { await mail.Send(recipient, subject!, body, EmailHtml(p, body), attachment.Name, attachment.Content, ct); }
            catch (BusinessException) { throw; }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch { throw new BusinessException("MAIL_FAILED", 502); }
        }
        await repository.RecordSendAsync(p.Id, version, new MailOutbox
        {
            Id = handoverId ?? Guid.NewGuid(), SourceId = email ? request.RecipientContactId : null, RecordType = DocumentRecordType.PriceList, PriceListId = p.Id, Purpose = SendPurpose,
            Channel = email ? "Email" : "ExportFile", Party = "customer", Recipient = recipient, Subject = subject, Body = body, Payload = payload,
            ContentVersion = version, State = "Sent", Attempts = email ? 1 : 0, NextAttemptAt = now, SentAt = now, CreatedBy = actor.Id, CreatedAt = now
        }, email ? Deliver : null, ct);
        return await Detail(actor, await Find(actor, code, ct), ct);
    }

    /// <summary>
    /// HTML body: the sender's message, a summary, and two reply links. A plain email cannot hold a live form, so the buttons open the
    /// customer's mail client with a prefilled answer (subject carries the code); staff then attach that reply as the confirmation document.
    /// </summary>
    private static string EmailHtml(PriceListView p, string message)
    {
        static string H(string? v) => WebUtility.HtmlEncode(v ?? "");
        string Link(string answer, string prompt) =>
            $"mailto:{{{{REPLY_TO}}}}?subject={Uri.EscapeDataString($"[{p.Code}] {answer} bảng giá")}&body={Uri.EscapeDataString($"Kính gửi ABC Logistics,\r\n\r\nChúng tôi {answer.ToLowerInvariant()} bảng giá {p.Code} (hiệu lực {p.EffectiveFrom:dd/MM/yyyy} – {p.EffectiveTo:dd/MM/yyyy}).\r\n\r\n{prompt}: ")}";
        return $$"""
            <div style="font-family:Segoe UI,Arial,sans-serif;font-size:14px;color:#0f172a;max-width:640px">
              <p style="white-space:pre-line">{{H(message)}}</p>
              <table style="border-collapse:collapse;margin:16px 0;font-size:13px">
                <tr><td style="padding:4px 16px 4px 0;color:#475569">Bảng giá</td><td><b>{{H(p.Code)}}</b> (phiên bản {{p.Version}})</td></tr>
                <tr><td style="padding:4px 16px 4px 0;color:#475569">Khách hàng</td><td>{{H(p.CustomerName)}}</td></tr>
                <tr><td style="padding:4px 16px 4px 0;color:#475569">Hợp đồng</td><td>{{H(p.ContractCode)}}</td></tr>
                <tr><td style="padding:4px 16px 4px 0;color:#475569">Hiệu lực</td><td>{{p.EffectiveFrom:dd/MM/yyyy}} – {{p.EffectiveTo:dd/MM/yyyy}}</td></tr>
              </table>
              <p>Chi tiết bảng giá nằm trong file đính kèm. Vui lòng phản hồi bằng một trong hai nút dưới đây (thư trả lời sẽ được lưu làm tài liệu xác nhận); nếu không đồng ý, xin ghi rõ lý do hoặc nội dung đề nghị điều chỉnh.</p>
              <p>
                <a href="{{H(Link("Đồng ý", "Ghi chú"))}}" style="background:#16a34a;color:#fff;padding:10px 20px;border-radius:6px;text-decoration:none;font-weight:600;margin-right:8px">✔ Đồng ý</a>
                <a href="{{H(Link("Không đồng ý", "Lý do / đề nghị điều chỉnh"))}}" style="background:#dc2626;color:#fff;padding:10px 20px;border-radius:6px;text-decoration:none;font-weight:600">✖ Không đồng ý</a>
              </p>
            </div>
            """;
    }

    private static bool IsEmail(string value) =>
        value.Length <= 254 && MailAddress.TryCreate(value, out var a) && a.Address == value && value.Contains('@') && value.Split('@')[1].Contains('.');

    private static string FileName(PriceListView p, string format) => $"{p.Code}_v{p.Version}.{(format.Length == 0 ? "pdf" : format)}";

    // ---- record the customer's response (steps 5–8, A2, A4, E1) ----------------------------------------------------------

    public async Task<object> Respond(Actor actor, string code, RecordPriceResponse request, Stream? content, string? filename, long length, CancellationToken ct)
    {
        Require(actor);
        var p = await Find(actor, code, ct);
        RequireOpen(p);
        var errors = new Dictionary<string, string>();
        if (!Enum.TryParse<CustomerResult>(request.Result, out var result) || !Enum.IsDefined(result)) errors["result"] = "Chọn Đồng ý hoặc Không đồng ý.";
        if (!DateOnly.TryParseExact(request.ResponseDate, "yyyy-MM-dd", out var date)) errors["responseDate"] = "Nhập ngày phản hồi theo định dạng yyyy-MM-dd.";
        else if (date > ContractCalendar.Today(time)) errors["responseDate"] = "Ngày phản hồi không được sau hôm nay.";
        var note = (request.Note ?? "").Trim();
        if (note.Length > 2000) errors["note"] = "Ghi chú tối đa 2000 ký tự.";
        // E1 applies to Agree and Disagree alike: no document, no saved response.
        string? documentError = null;
        if (content == null || string.IsNullOrWhiteSpace(filename) || length <= 0)
            documentError = "Vui lòng đính kèm tài liệu xác nhận (email hoặc văn bản có chữ ký).";
        else if (!DocumentTypes.Contains(Path.GetExtension(filename).ToLowerInvariant()))
            documentError = $"Chỉ nhận tệp {string.Join(", ", DocumentTypes)}.";
        else if (length > 20 * 1024 * 1024) documentError = "Tệp tối đa 20 MB.";
        if (documentError != null) errors["document"] = documentError;
        if (errors.Count > 0) throw new BusinessException(errors.ContainsKey("document") && errors.Count == 1 ? "DOCUMENT_REQUIRED" : "VALIDATION", 422, new { fieldErrors = errors });
        if ((await repository.ActivityAsync([p.Id], ct)).Sends.All(s => s.Version != p.Version))
            throw new BusinessException("NOT_SENT", 409, new { message = "Chưa gửi bảng giá này cho khách hàng." });

        var name = Path.GetFileName(filename!.Trim());
        var staged = await files.StageAsync(content!, name, length, ct);
        var keep = false;
        try
        {
            var snapshot = JsonSerializer.Serialize(new
            {
                responseDate = date.ToString("yyyy-MM-dd"), note = note.Length == 0 ? null : note,
                content = new
                {
                    p.Code, p.Version, effectiveFrom = p.EffectiveFrom?.ToString("yyyy-MM-dd"), effectiveTo = p.EffectiveTo?.ToString("yyyy-MM-dd"),
                    lines = p.Lines.Select(l => new { l.ServiceId, l.ServiceName, l.AreaId, l.AreaName, l.Unit, l.UnitPrice, l.TaxRate })
                }
            });
            await repository.RecordResponseAsync(p.Id, p.Version, new PriceListCustomerResponse
            {
                PriceListCustomerResponseId = Guid.NewGuid(), PriceListId = p.Id, Version = p.Version, Result = result, DocumentName = name,
                DocumentPath = staged.StorageKey, DocumentContentType = ContentType(name), DocumentSize = staged.Size, Snapshot = snapshot,
                RecordedBy = actor.Id, RecordedAt = time.GetUtcNow().UtcDateTime
            }, ct);
            keep = true;
        }
        finally { if (!keep) files.Discard(staged); }
        return await Detail(actor, await Find(actor, code, ct), ct);
    }

    private static string ContentType(string name) => Path.GetExtension(name).ToLowerInvariant() switch
    {
        ".pdf" => "application/pdf", ".jpg" or ".jpeg" => "image/jpeg", ".png" => "image/png", ".eml" => "message/rfc822",
        ".doc" => "application/msword", ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        ".xls" => "application/vnd.ms-excel", ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        _ => "application/octet-stream"
    };

    public async Task<(string Name, Stream Content)> Document(Actor actor, string code, Guid responseId, CancellationToken ct)
    {
        View(actor);
        var p = await Find(actor, code, ct);
        var r = await repository.ResponseAsync(p.Id, responseId, ct) ?? throw new BusinessException("NOT_FOUND", 404);
        return (r.DocumentName, files.Open(new FileMetadata(r.Id, r.DocumentName, r.DocumentSize, r.DocumentContentType, r.DocumentPath)));
    }

    // ---- export (A5): the file handed over carries the code and export time for cross-checking -----------------------------

    public async Task<ExportedFile> Export(Actor actor, string code, string format, CancellationToken ct, int? expectedVersion = null)
    {
        View(actor);
        var p = await Find(actor, code, ct);
        if (expectedVersion.HasValue && expectedVersion != p.Version) throw new BusinessException("PRICE_LIST_CHANGED", 409);
        format = format.ToLowerInvariant();
        if (!ExportFormats.Contains(format)) throw new BusinessException("VALIDATION", 422, new { fieldErrors = new { format = "Định dạng không hợp lệ." } });
        return BuildExport(p, format);
    }

    private ExportedFile BuildExport(PriceListView p, string format)
    {
        var exportedAt = TimeZoneInfo.ConvertTime(time.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh")).ToString("dd/MM/yyyy HH:mm");
        return new ExportedFile(PriceDocx.Build(p, exportedAt), "application/vnd.openxmlformats-officedocument.wordprocessingml.document", FileName(p, "docx"), p.Version);
    }
}

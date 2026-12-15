using System.Globalization;
using System.Text.Json.Nodes;
using QTKD.Application.Common.Interfaces;
using QTKD.Domain.Contracts;
using QTKD.Application.Features.ContractApprovals;

namespace QTKD.Application.Features.Contracts;

/// <summary>JSON view of a contract: detail, approval rounds and their log, as the review screens show them.</summary>
public partial class ContractService
{
    // ContractRecord → the contract detail response (same shape as GET /contracts/{code}).
    private static JsonObject Detail(ContractRecord c, Actor actor)
    {
        var data = new JsonObject
        {
            ["id"] = c.Id.ToString(),
            ["code"] = c.Code,
            ["title"] = c.Title,
            ["contractType"] = c.ContractType,
            ["customerCode"] = c.CustomerCode,
            ["customerName"] = c.CustomerName,
            ["sourceMode"] = c.SourceMode,
            ["templateCode"] = c.TemplateCode ?? "",
            ["effectiveFrom"] = c.StartDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["effectiveTo"] = c.EndDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["value"] = c.Value,
            ["paymentTerm"] = c.PaymentTerms,
            ["content"] = c.Content,
            ["status"] = ContractRules.ToClientStatus(c.Status),
            ["ownerId"] = c.OwnerId.ToString(),
            ["ownerName"] = c.OwnerName,
            ["departmentCode"] = c.OwningDepartmentId?.ToString() ?? "",
            ["createdAt"] = Time(c.CreatedAt),
            ["updatedAt"] = Time(c.UpdatedAt),
            ["version"] = c.Version,
            ["customerSnapshot"] = JsonNode.Parse(c.CustomerSnapshot),
            ["services"] = Array(c.Items.Select(i => new JsonObject
            {
                ["id"] = i.Id.ToString(),
                ["serviceCode"] = i.ServiceCode,
                ["serviceName"] = i.ServiceName,
                ["unit"] = i.Unit,
                ["estimatedQuantity"] = i.EstimatedQuantity,
                ["requiresArea"] = i.RequiresArea,
                ["areaCode"] = i.AreaCode ?? "",
                ["areaActive"] = i.AreaActive,
                ["areaName"] = i.AreaName,
                ["areaSuspendedAt"] = i.AreaSuspendedAt is { } suspendedAt ? Time(suspendedAt) : null
            })),
            ["attachments"] = Array(c.Attachments.Select(f => new JsonObject
            {
                ["id"] = f.Id.ToString(),
                ["name"] = f.Name,
                ["size"] = f.Size,
                ["downloadUrl"] = $"/api/v1/contracts/{c.Code}/attachments/{f.Id}"
            })),
            ["rounds"] = Array(c.Rounds.Select((r, i) => Round(r, i > 0 ? c.Rounds[i - 1].Result : null, actor))),
            ["cancellationRequests"] = Array(c.CancellationRequests.Select(r => new JsonObject
            {
                ["id"] = r.Id.ToString(),
                ["party"] = r.Party,
                ["reason"] = r.Reason,
                ["status"] = r.Status,
                ["requestedByName"] = r.RequestedByName,
                ["requestedAt"] = Time(r.RequestedAt),
                ["version"] = r.Version,
                ["salesAssigneeId"] = r.SalesAssigneeId.ToString(),
                ["salesAssigneeName"] = r.SalesAssigneeName,
                ["salesApproved"] = r.SalesApproved,
                ["salesReason"] = r.SalesReason,
                ["salesDecidedAt"] = Time(r.SalesDecidedAt),
                ["boardAssigneeId"] = r.BoardAssigneeId?.ToString(),
                ["boardAssigneeName"] = r.BoardAssigneeName,
                ["boardApproved"] = r.BoardApproved,
                ["boardReason"] = r.BoardReason,
                ["boardDecidedAt"] = Time(r.BoardDecidedAt),
                ["notificationStatus"] = r.NotificationStatus
            }))
        };

        if (c.Cancellation is { } cancellation)
        {
            data["cancellation"] = new JsonObject
            {
                ["byName"] = cancellation.ByName,
                ["at"] = Time(cancellation.At),
                ["reason"] = cancellation.Reason
            };
        }

        if (c.Status is "RevisionRequested" or "Rejected")
        {
            data[c.Status == "Rejected" ? "rejection" : "revisionRequest"] = c.LastDecision is { } d
                ? new JsonObject
                {
                    ["stepLabel"] = d.StepLabel,
                    ["byName"] = d.ByName,
                    ["at"] = Time(d.At),
                    ["content"] = d.Comment,
                    ["reason"] = d.Comment
                }
                : null;
        }

        data["history"] = Array(c.History.Select(h => new JsonObject
        {
            ["at"] = Time(h.At),
            ["action"] = h.Action,
            // The audit row keeps the actor's name at the time; the live account name is only a fallback.
            ["byName"] = AuditActorName(h.ValueAfter) ?? h.ActorName,
            ["note"] = h.Note,
            ["from"] = h.From,
            ["to"] = h.To
        }));

        return data;
    }

    internal static JsonObject Round(ApprovalRoundRecord r, string? previousResult, Actor actor)
    {
        var snapshot = JsonNode.Parse(r.Snapshot);
        var stages = snapshot?["workflow"]?["stages"] as JsonArray;
        var seesLegal = actor.Role is "LegalStaff" or "LegalManager";

        // Stage of the step in the submitted workflow; rounds without one fall back to the assignee's role.
        string StepKey(ApprovalStepRecord s)
        {
            var stage = s.Order >= 1 && stages is not null && s.Order <= stages.Count ? stages[s.Order - 1] : null;
            var stageKey = (stage is JsonObject o ? Text(o["key"]) : null) ?? Text(stage) ?? s.AssigneeRole;
            return stageKey switch
            {
                "SalesManager" or "sales" => "sales",
                "LegalStaff" or "legal" => "legal",
                _ => "board"
            };
        }

        return new JsonObject
        {
            ["id"] = r.Id.ToString(),
            ["no"] = r.No,
            ["submittedById"] = r.SubmittedById.ToString(),
            ["submittedByName"] = r.SubmittedByName,
            ["submittedAt"] = Time(r.SubmittedAt),
            ["contractVersion"] = r.RecordVersion,
            ["submittedContent"] = snapshot is JsonObject ? new JsonObject
            {
                ["code"] = snapshot["code"]?.DeepClone(),
                ["title"] = snapshot["title"]?.DeepClone(),
                ["startDate"] = snapshot["startDate"]?.DeepClone(),
                ["endDate"] = snapshot["endDate"]?.DeepClone(),
                ["content"] = snapshot["content"]?.DeepClone(),
                ["paymentTerms"] = snapshot["paymentTerms"]?.DeepClone()
            } : null,
            ["configCode"] = Text(snapshot?["configCode"]) ?? "",
            ["configVersion"] = 1,
            ["endedAt"] = Time(r.EndedAt),
            ["endReason"] = r.EndReason,
            ["result"] = r.Result switch
            {
                "Running" => "in-progress",
                "RevisionRequested" => "revision",
                _ => r.Result.ToLowerInvariant()
            },
            ["log"] = Log(r, previousResult, s => StepKey(s), seesLegal),
            ["coordinations"] = new JsonArray(),
            ["steps"] = Array(r.Steps.Select(s =>
            {
                var key = StepKey(s);
                var legal = key == "legal";
                // Client view: the step that ended the round is "stopped", steps never reached are "skipped".
                var state = s.Status == "Completed" && s.Decision is "Reject" or "RequestRevision"
                    ? "stopped"
                    : ApprovalStageState.Project(s.Status, s.AssigneeId is not null,
                        r.Steps.Where(previous => previous.Order < s.Order).All(previous => previous.Status == "Completed" && previous.Decision == "Approve"),
                        r.Result == "Running");
                if (state == "stopped" && s.Decision is null) state = "skipped";
                return new JsonObject
                {
                    ["id"] = s.Id.ToString(),
                    ["key"] = key,
                    ["label"] = s.Label,
                    ["assigneeId"] = s.AssigneeId?.ToString(),
                    ["assigneeName"] = s.AssigneeName,
                    ["assigneeRole"] = Enum.TryParse<QTKD.Domain.Identity.UserRole>(s.AssigneeRole, out var role)
                        && QTKD.Application.Features.Identity.IdentityCodes.RoleCodes.TryGetValue(role, out var roleCode) ? roleCode : null,
                    ["assignedAt"] = Time(s.AssignedAt),
                    ["acceptedAt"] = Time(s.AcceptedAt),
                    ["state"] = state,
                    ["decision"] = s.Decision switch
                    {
                        "Approve" => "approve",
                        "RequestRevision" => "revision",
                        "Reject" => "reject",
                        _ => null
                    },
                    ["decidedByName"] = s.DecidedByName,
                    ["decidedAt"] = Time(s.DecidedAt),
                    ["reviewedVersion"] = s.Decision is null ? null : r.RecordVersion,
                    // Legal comments are only shown to the legal department.
                    ["comment"] = legal && !seesLegal ? null : s.Comment
                };
            }))
        };
    }

    /// <summary>
    /// SYS-CTR-11 bước 9: the round's submission followed by its audited approval and assignment actions, oldest first.
    /// A step accepted or decided without an audit row (e.g. demo seed data) is logged from the step itself.
    /// Rows without statuses carry the status the contract had at that point.
    /// </summary>
    private static JsonArray Log(ApprovalRoundRecord r, string? previousResult, Func<ApprovalStepRecord, string> stepKey, bool seesLegal)
    {
        var keys = r.Steps.ToDictionary(s => s.Id, stepKey);
        var rows = new List<(DateTime At, string Key, string? Actor, string Action, string? From, string? To, string? Note)>();

        foreach (var e in r.Log)
        {
            if (e.StepId is not Guid id || !keys.TryGetValue(id, out var key))
            {
                continue;
            }

            var action = e.Action switch
            {
                "REVIEW_ACCEPTED" => "accept",
                "REVIEW_APPROVED" => "approve",
                "REVIEW_APPROVED_AND_FORWARDED" => "approve",
                "REVIEW_HANDED_OFF" => key == "sales" ? "handoff-legal" : "handoff-board",
                "REVIEW_REVISION_REQUESTED" => "request-revision",
                "REVIEW_REJECTED" => "reject",
                "APPROVER_ASSIGNED" or "APPROVER_REASSIGNED" => "assign",
                _ => null
            };
            if (action is not null)
            {
                rows.Add((e.At, key, e.ActorName, action, e.From, e.To, e.Note));
                if (e.Action == "REVIEW_APPROVED_AND_FORWARDED")
                    rows.Add((e.At, key, e.ActorName, "handoff-board", e.From, e.To, null));
            }
        }

        foreach (var s in r.Steps)
        {
            var key = keys[s.Id];
            bool Audited(params string[] actions) => rows.Any(x => x.Key == key && actions.Contains(x.Action));
            if (s.AcceptedAt is DateTime accepted && !Audited("accept"))
            {
                rows.Add((accepted, key, s.AssigneeName, "accept", null, "under-review", null));
            }

            if (s.DecidedAt is DateTime decided && s.Decision is { } decision && !Audited("approve", "request-revision", "reject"))
            {
                var (action, to) = decision switch
                {
                    "RequestRevision" => ("request-revision", "revision-requested"),
                    "Reject" => ("reject", "rejected"),
                    _ => ("approve", key == "board" ? "approved" : "under-review")
                };
                rows.Add((decided, key, s.DecidedByName ?? s.AssigneeName, action, null, to, s.Comment));
            }
        }

        var status = "submitted";
        var log = new List<JsonNode>
        {
            Entry(r.SubmittedAt, "sales", r.SubmittedByName, "submit",
                previousResult == "RevisionRequested" ? "revision-requested" : "draft", status, null, false)
        };
        string[] order = ["assign", "accept", "approve", "request-revision", "reject", "handoff-legal", "handoff-board"];
        foreach (var e in rows.OrderBy(x => x.At).ThenBy(x => System.Array.IndexOf(order, x.Action)))
        {
            var from = e.From ?? status;
            status = e.To ?? status;
            // Legal opinions are internal to the legal department (A9).
            var legal = e.Key == "legal";
            log.Add(Entry(e.At, e.Key, e.Actor ?? "", e.Action, from, status, legal && !seesLegal ? null : e.Note, legal));
        }

        return new JsonArray(log.ToArray());

        JsonObject Entry(DateTime at, string key, string actorName, string action, string from, string to, string? note, bool @internal) => new()
        {
            ["at"] = Time(at),
            ["stepKey"] = key,
            ["actorName"] = actorName,
            ["action"] = action,
            ["from"] = from,
            ["to"] = to,
            ["note"] = note,
            ["version"] = r.RecordVersion,
            ["internal"] = @internal
        };
    }

    private static JsonArray Array(IEnumerable<JsonNode> nodes) => new(nodes.ToArray());

    /// <summary>Text of a JSON value: a string as is, any other value as JSON; null when absent or JSON null.</summary>
    private static string? Text(JsonNode? node) => node switch
    {
        null => null,
        JsonValue v when v.TryGetValue<string>(out var s) => s,
        _ => node.ToJsonString()
    };

    private static string? AuditActorName(string? valueAfter) =>
        valueAfter is null ? null : Text(JsonNode.Parse(valueAfter)?["auditActor"]?["name"]);

    /// <summary>Timestamps in the format PostgreSQL uses for timestamptz in JSON (UTC).</summary>
    private static JsonNode? Time(DateTime? value) =>
        value is DateTime t
            ? new DateTimeOffset(DateTime.SpecifyKind(t, DateTimeKind.Utc)).ToString("yyyy-MM-dd'T'HH:mm:ss.FFFFFFzzz", CultureInfo.InvariantCulture)
            : null;
}

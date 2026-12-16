using System.Text.RegularExpressions;
using QTKD.Domain.Contracts;

namespace QTKD.Application.Features.Drafts;

/// <summary>A parsed form key: the kind of form, the record it edits (if any) and, for customers, the edit form.</summary>
public sealed record DraftKey(string Kind, string Code, string Form);

/// <summary>Form keys of every create/edit form that keeps an autosaved draft.</summary>
public static partial class DraftKeys
{
    public const string ContractNew = "contract-new";
    public const string ContractEdit = "contract-edit";
    public const string AppendixNew = "appendix-new";
    public const string AppendixEdit = "appendix-edit";
    public const string AreaNew = "area-new";
    public const string AreaEdit = "area-edit";
    public const string CustomerNew = "customer-new";
    public const string CustomerEdit = "customer-edit";
    public const string PriceListNew = "price-list-new";
    public const string PriceListEdit = "price-list-edit";
    public const string PriceRevision = "price-revision";
    public const string OutputNew = "output-new";
    public const string OutputEdit = "output-edit";
    public const string OutputUnlock = "output-unlock";

    public static string EditContract(string code) => $"{ContractEdit}:{code}";
    public static string NewAppendix(string parentCode) => $"{AppendixNew}:{parentCode}";
    public static string EditAppendix(string code) => $"{AppendixEdit}:{code}";
    public static string EditArea(string code) => $"{AreaEdit}:{code}";
    public static string EditPriceList(string code) => $"{PriceListEdit}:{code}";
    public static string EditOutput(Guid lineId) => $"{OutputEdit}:{lineId}";
    public static string UnlockOutput(Guid periodId) => $"{OutputUnlock}:{periodId}";
    // "." separates the form, never "/": an encoded "/" is not decoded in a route segment.
    public static string EditCustomer(string code, string form) => $"{CustomerEdit}:{code}.{form}";
    public static string ReviseFrom(string priceListCode) => $"{PriceRevision}:{priceListCode}";

    public static DraftKey Parse(string formKey)
    {
        var key = formKey ?? "";
        if (NewForm().IsMatch(key)) return new(key, "", "");
        if (EditForm().Match(key) is { Success: true } edit) return new(edit.Groups[1].Value, edit.Groups[2].Value, "");
        if (CustomerForm().Match(key) is { Success: true } customer) return new(CustomerEdit, customer.Groups[1].Value, customer.Groups[2].Value);
        throw new BusinessException("VALIDATION", 422);
    }

    [GeneratedRegex(@"^(contract-new|area-new|customer-new|price-list-new|output-new)$")]
    private static partial Regex NewForm();

    [GeneratedRegex(@"^(contract-edit|appendix-new|appendix-edit|area-edit|price-list-edit|price-revision|output-edit|output-unlock):([^\s:/]{1,80})$")]
    private static partial Regex EditForm();

    [GeneratedRegex(@"^customer-edit:([^\s:/.]{1,80})\.(edit|tax|add-person|edit-person:[0-9a-f-]{36})$")]
    private static partial Regex CustomerForm();
}

/// <summary>Decides, for the kinds of forms of one feature, who may keep a draft and which record version it edits.</summary>
public interface IDraftScope
{
    IReadOnlyCollection<string> Kinds { get; }

    /// <summary>The authorization policy the actor needs to keep a draft of this kind.</summary>
    string Policy(string kind);

    /// <summary>Throws when the actor may not keep the draft; returns the edited record's version, or null for a new record.</summary>
    Task<int?> CurrentVersionAsync(Actor actor, Guid session, DraftKey key, CancellationToken ct);
}

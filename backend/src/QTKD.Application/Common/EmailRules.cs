using System.Text.RegularExpressions;

namespace QTKD.Application.Common;

/// <summary>Address syntax shared by the forms that store an email; keep in step with frontend/src/utils/contactRules.ts.</summary>
public static partial class EmailRules
{
    public const int MaxLength = 254;

    public static bool IsValid(string value) => value.Length <= MaxLength && Pattern().IsMatch(value);

    [GeneratedRegex(@"\A[A-Za-z0-9!#$%&'*+/=?^_`{|}~-]+(?:\.[A-Za-z0-9!#$%&'*+/=?^_`{|}~-]+)*@(?:[A-Za-z0-9](?:[A-Za-z0-9-]*[A-Za-z0-9])?\.)+[A-Za-z][A-Za-z0-9-]*[A-Za-z0-9]\z")]
    private static partial Regex Pattern();
}

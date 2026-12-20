namespace QTKD.Application.Common;

/// <summary>The company seal stamped beside the company representative's signature on signed documents.</summary>
public static class CompanySeal
{
    public static readonly byte[] Png = Load();
    public static readonly string DataUri = "data:image/png;base64," + Convert.ToBase64String(Png);

    private static byte[] Load()
    {
        using var stream = typeof(CompanySeal).Assembly.GetManifestResourceStream("QTKD.CompanySeal.png")
            ?? throw new InvalidOperationException("Company seal resource is missing.");
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }
}

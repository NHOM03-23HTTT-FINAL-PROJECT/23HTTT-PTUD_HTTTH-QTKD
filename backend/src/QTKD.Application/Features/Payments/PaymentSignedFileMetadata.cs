using System.Text;
using QTKD.Application.Features.Contracts;

namespace QTKD.Application.Features.Payments;

public static class PaymentSignedFileMetadata
{
    // Correct presentation metadata for legacy files without changing their pinned bytes or hash.
    public static FileMetadata Normalize(FileMetadata file, byte[] bytes)
    {
        var prefix = Encoding.UTF8.GetString(bytes, 0, Math.Min(bytes.Length, 512)).TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
        var format = prefix.StartsWith("<!doctype html", StringComparison.OrdinalIgnoreCase) ||
                     prefix.StartsWith("<html", StringComparison.OrdinalIgnoreCase)
            ? (Type: "text/html; charset=utf-8", Extension: ".html")
            : prefix.StartsWith("%PDF-", StringComparison.Ordinal)
                ? (Type: "application/pdf", Extension: ".pdf") : default;
        if (format.Type is null) return file;
        var name = Path.GetFileName(file.Name.Replace('\\', '/'));
        if (string.IsNullOrWhiteSpace(name)) name = "bang-thanh-toan-da-ky";
        name = Path.ChangeExtension(name, format.Extension);
        return new(file.Id, name, file.Size, format.Type, file.StorageKey);
    }
}

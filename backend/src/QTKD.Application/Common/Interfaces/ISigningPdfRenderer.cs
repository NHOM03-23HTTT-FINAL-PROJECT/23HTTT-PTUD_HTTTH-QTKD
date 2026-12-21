namespace QTKD.Application.Common.Interfaces;

/// <summary>Exports the signed contract or appendix evidence page as a PDF without loading external resources.</summary>
public interface ISigningPdfRenderer
{
    byte[] Render(string html);
}

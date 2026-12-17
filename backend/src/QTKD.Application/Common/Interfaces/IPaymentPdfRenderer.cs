namespace QTKD.Application.Common.Interfaces;

/// <summary>Exports the application's signed payment HTML without loading external resources.</summary>
public interface IPaymentPdfRenderer
{
    byte[] Render(string html);
}

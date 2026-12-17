using System.Security.Cryptography;
using System.Text;
using QTKD.Domain.Contracts;
using QTKD.Domain.Entities;
using QTKD.Domain.Enums;
using QTKD.Domain.Signatures;

namespace QTKD.Application.Features.Signatures;

// Shared by contracts and payment statements. Services validate canvas input before saving these changes in their document transaction.
public static class CompanyFirstSigning
{
    public static SigningSession CreateSession(Guid id, DocumentRecordType type, Guid documentId, Guid signerId,
        string customerName, string customerEmail, Guid requestedBy, DateTime now) => new()
    {
        SigningSessionId = id, RecordType = type,
        ContractId = type == DocumentRecordType.Contract ? documentId : null,
        StatementId = type == DocumentRecordType.PaymentStatement ? documentId : null,
        ProviderSessionId = $"whiteboard:{id:N}", Status = SigningStatus.PendingSend,
        CompanySignerId = signerId, CustomerSignerName = customerName.Trim(),
        CustomerSignerEmail = customerEmail.Trim(), SentBy = requestedBy, SentAt = now
    };

    public static (SigningEvidence Evidence, string CustomerToken, string CompanyToken) CreateEvidence(
        Guid id, int version, string snapshot, string fingerprint, string companyName, string companyEmail,
        DateTime now, DateTime expiresAt)
    {
        var customerToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var companyToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        return (new SigningEvidence
        {
            SigningSessionId = id, DocumentVersion = version, Snapshot = snapshot,
            RequestFingerprint = fingerprint, CompanySignerName = companyName, CompanySignerEmail = companyEmail,
            CustomerTokenHash = Hash(customerToken), CompanyTokenHash = Hash(companyToken),
            CreatedAt = now, ExpiresAt = expiresAt
        }, customerToken, companyToken);
    }

    public static void SignCompany(SigningSession session, SigningEvidence evidence, string canvas, DateTime now)
    {
        if (session.CompanySignedAt is not null)
            throw new BusinessException("SIGNING_CLOSED", 409);
        evidence.CompanyCanvas = canvas;
        session.CompanySignedAt = now;
    }

    public static void SignCustomer(SigningSession session, SigningEvidence evidence, string? canvas, Guid fileId, DateTime now)
    {
        if (session.CompanySignedAt is null) throw new BusinessException("COMPANY_SIGNATURE_REQUIRED", 409);
        evidence.CustomerCanvas = canvas;
        session.CustomerSignedAt = now;
        session.SignedFileId = fileId;
        session.Status = SigningStatus.Succeeded;
        session.ResultAt = now;
    }

    private static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
}

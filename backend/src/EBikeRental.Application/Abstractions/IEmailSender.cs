namespace EBikeRental.Application.Abstractions;

/// <summary>
/// Boundary for outgoing transactional email (receipts sent to customers).
/// </summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}

public sealed record EmailMessage(
    string To,
    string Subject,
    string TextBody,
    IReadOnlyList<EmailAttachment> Attachments);

public sealed record EmailAttachment(
    string FileName,
    string ContentType,
    byte[] Content);

public sealed class EmailDeliveryException(string message, Exception? innerException = null)
    : Exception(message, innerException);

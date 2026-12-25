using System.Net.Sockets;
using EBikeRental.Application.Abstractions;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace EBikeRental.Infrastructure.Mail;

public sealed class SmtpEmailSender(SmtpOptions options) : IEmailSender
{
    /// <summary>
    /// Port 465 expects an implicit TLS connection (SMTPS), while 587/25 use a
    /// plaintext connection upgraded with STARTTLS. System.Net.Mail.SmtpClient
    /// supports only STARTTLS, so MailKit is used here instead.
    /// </summary>
    public static bool UsesImplicitTls(SmtpOptions smtpOptions)
        => smtpOptions.UseSsl && smtpOptions.Port == 465;

    private static SecureSocketOptions ResolveSecureSocketOptions(SmtpOptions smtpOptions)
    {
        if (!smtpOptions.UseSsl)
        {
            return SecureSocketOptions.None;
        }

        return UsesImplicitTls(smtpOptions)
            ? SecureSocketOptions.SslOnConnect
            : SecureSocketOptions.StartTls;
    }

    public async Task SendAsync(
        EmailMessage message,
        CancellationToken cancellationToken = default)
    {
        if (!options.IsConfigured)
        {
            throw new EmailDeliveryException(
                "SMTP не настроен: задайте Smtp:Host и Smtp:FromEmail.");
        }

        if (string.IsNullOrWhiteSpace(message.To))
        {
            throw new EmailDeliveryException("Не указан email получателя.");
        }

        try
        {
            var mail = BuildMimeMessage(message);
            using var client = new SmtpClient
            {
                Timeout = Math.Max(1, options.TimeoutSeconds) * 1000,
                CheckCertificateRevocation = options.CheckCertificateRevocation
            };

            await client.ConnectAsync(
                options.Host,
                options.Port,
                ResolveSecureSocketOptions(options),
                cancellationToken).ConfigureAwait(false);

            if (!string.IsNullOrWhiteSpace(options.Username))
            {
                await client.AuthenticateAsync(
                    options.Username,
                    options.Password,
                    cancellationToken).ConfigureAwait(false);
            }

            await client.SendAsync(mail, cancellationToken).ConfigureAwait(false);

            if (client.IsConnected)
            {
                await client.DisconnectAsync(
                    quit: true,
                    cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
            when (exception is SmtpCommandException
                or SmtpProtocolException
                or AuthenticationException
                or SocketException
                or IOException
                or TimeoutException
                or OperationCanceledException
                or FormatException
                or ArgumentException
                or NotSupportedException)
        {
            throw new EmailDeliveryException(
                $"Не удалось отправить письмо по SMTP: {exception.Message}",
                exception);
        }
    }

    private MimeMessage BuildMimeMessage(EmailMessage message)
    {
        var mail = new MimeMessage();
        mail.From.Add(new MailboxAddress(options.FromName, options.FromEmail));
        mail.To.Add(MailboxAddress.Parse(message.To.Trim()));
        mail.Subject = message.Subject;

        var body = new BodyBuilder
        {
            TextBody = message.TextBody
        };

        foreach (var attachment in message.Attachments)
        {
            body.Attachments.Add(
                attachment.FileName,
                attachment.Content,
                ContentType.Parse(attachment.ContentType));
        }

        mail.Body = body.ToMessageBody();
        return mail;
    }
}

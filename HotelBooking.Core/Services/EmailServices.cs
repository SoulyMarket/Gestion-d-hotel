using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace HotelBooking.Core.Services;

public record EmailAttachment(string FileName, byte[] Content, string ContentType = "application/octet-stream");

public record EmailMessage(string To, string Subject, string HtmlBody, IReadOnlyList<EmailAttachment>? Attachments = null);

/// <summary>Envoi d'e-mails. Deux implémentations : MailKit (réel) et Logging (faux, pour développer sans SMTP).</summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken ct = default);
}

/// <summary>Envoi réel via SMTP avec MailKit.</summary>
public class MailKitEmailSender : IEmailSender
{
    private readonly SmtpSettings _smtp;
    private readonly ILogger<MailKitEmailSender> _log;

    public MailKitEmailSender(IOptions<SmtpSettings> smtp, ILogger<MailKitEmailSender> log)
    {
        _smtp = smtp.Value;
        _log = log;
    }

    public async Task SendAsync(EmailMessage m, CancellationToken ct = default)
    {
        try
        {
            var mime = new MimeMessage();
            var from = string.IsNullOrWhiteSpace(_smtp.FromAddress) ? _smtp.User : _smtp.FromAddress;
            mime.From.Add(new MailboxAddress(_smtp.FromName, from));
            mime.To.Add(MailboxAddress.Parse(m.To));
            mime.Subject = m.Subject;

            var body = new BodyBuilder { HtmlBody = m.HtmlBody };
            foreach (var a in m.Attachments ?? Array.Empty<EmailAttachment>())
                body.Attachments.Add(a.FileName, a.Content, ContentType.Parse(a.ContentType));
            mime.Body = body.ToMessageBody();

            using var client = new SmtpClient();
            await client.ConnectAsync(_smtp.Host, _smtp.Port,
                _smtp.UseSsl ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTlsWhenAvailable, ct);
            if (!string.IsNullOrWhiteSpace(_smtp.User))
                await client.AuthenticateAsync(_smtp.User, _smtp.Password, ct);
            await client.SendAsync(mime, ct);
            await client.DisconnectAsync(true, ct);

            _log.LogInformation("E-mail envoyé à {To} : {Subject}", m.To, m.Subject);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Échec de l'envoi de l'e-mail à {To} : {Subject}", m.To, m.Subject);
            throw; // l'appelant décide quoi faire (le notifier l'ignore en arrière-plan)
        }
    }
}

/// <summary>Faux expéditeur : écrit l'e-mail dans les logs. Utilisé tant que le SMTP n'est pas configuré.</summary>
public class LoggingEmailSender : IEmailSender
{
    private readonly ILogger<LoggingEmailSender> _log;

    public LoggingEmailSender(ILogger<LoggingEmailSender> log) => _log = log;

    public Task SendAsync(EmailMessage m, CancellationToken ct = default)
    {
        var attachments = string.Join(", ", (m.Attachments ?? Array.Empty<EmailAttachment>())
            .Select(a => $"{a.FileName} ({a.Content.Length / 1024} Ko)"));
        _log.LogWarning("[E-MAIL SIMULÉ - SMTP non configuré] À: {To} | Sujet: {Subject} | Pièces jointes: {Attachments}",
            m.To, m.Subject, string.IsNullOrEmpty(attachments) ? "aucune" : attachments);
        return Task.CompletedTask;
    }
}

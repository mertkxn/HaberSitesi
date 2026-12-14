using System.Net;
using System.Threading.Channels;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using SonGun.Models;

namespace SonGun.Services;

/// <summary>
/// Represents an email payload queued for asynchronous SMTP delivery.
/// </summary>
public sealed record EmailMessage(string To, string Subject, string HtmlBody, string TextBody);

/// <summary>
/// Queues non-blocking email notifications for authentication and editor content events.
/// </summary>
public interface IEmailNotificationService
{
    void QueueLoginAlert(string recipientEmail, string username, string role, string ipAddress, string userAgent, DateTime utcTimestamp);
    void QueueEditorContentAlert(string adminEmail, string editorUsername, string actionLabel, string newsTitle, int newsId, DateTime utcTimestamp);
}

/// <summary>
/// Bounded channel-backed producer that formats and enqueues notification emails without blocking callers.
/// </summary>
public sealed class EmailNotificationService : IEmailNotificationService
{
    private readonly Channel<EmailMessage> _channel;
    private readonly EmailSettings _emailSettings;
    private readonly ILogger<EmailNotificationService> _logger;

    public EmailNotificationService(
        IOptions<EmailSettings> emailSettings,
        ILogger<EmailNotificationService> logger)
    {
        _emailSettings = emailSettings.Value;
        _logger = logger;

        var options = new BoundedChannelOptions(100)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false
        };

        _channel = Channel.CreateBounded<EmailMessage>(options);
    }

    /// <summary>
    /// Exposes the channel reader consumed by <see cref="EmailBackgroundWorker"/>.
    /// </summary>
    public ChannelReader<EmailMessage> Reader => _channel.Reader;

    /// <inheritdoc />
    public void QueueLoginAlert(
        string recipientEmail,
        string username,
        string role,
        string ipAddress,
        string userAgent,
        DateTime utcTimestamp)
    {
        var safeUser = string.IsNullOrWhiteSpace(username) ? "Bilinmiyor" : username.Trim();
        var safeRole = string.IsNullOrWhiteSpace(role) ? "Bilinmiyor" : role.Trim();
        var safeIp = string.IsNullOrWhiteSpace(ipAddress) ? "Unknown" : ipAddress.Trim();
        var safeUserAgent = TruncateUserAgent(userAgent);
        var (utcText, turkeyText) = FormatTimestamps(utcTimestamp);

        const string subject = "SON GÜN - Hesabınıza Giriş Yapıldı";

        var htmlBody = $"""
            <!DOCTYPE html>
            <html lang="tr">
            <head><meta charset="utf-8" /></head>
            <body style="font-family: Arial, sans-serif; color: #1f2937; line-height: 1.5;">
                <h2 style="color: #991b1b;">SON GÜN - Güvenlik Bildirimi</h2>
                <p>Yönetim paneli hesabınıza yeni bir giriş yapıldı.</p>
                <table style="border-collapse: collapse; margin-top: 12px;">
                    <tr><td style="padding: 4px 12px 4px 0; font-weight: bold;">Kullanıcı:</td><td>{WebUtility.HtmlEncode(safeUser)}</td></tr>
                    <tr><td style="padding: 4px 12px 4px 0; font-weight: bold;">Rol:</td><td>{WebUtility.HtmlEncode(safeRole)}</td></tr>
                    <tr><td style="padding: 4px 12px 4px 0; font-weight: bold;">IP Adresi:</td><td>{WebUtility.HtmlEncode(safeIp)}</td></tr>
                    <tr><td style="padding: 4px 12px 4px 0; font-weight: bold;">Tarayıcı / Cihaz:</td><td>{WebUtility.HtmlEncode(safeUserAgent)}</td></tr>
                    <tr><td style="padding: 4px 12px 4px 0; font-weight: bold;">Tarih (TR):</td><td>{WebUtility.HtmlEncode(turkeyText)}</td></tr>
                    <tr><td style="padding: 4px 12px 4px 0; font-weight: bold;">Tarih (UTC):</td><td>{WebUtility.HtmlEncode(utcText)}</td></tr>
                </table>
            </body>
            </html>
            """;

        var textBody = $"""
            SON GÜN - Güvenlik Bildirimi

            Yönetim paneli hesabınıza yeni bir giriş yapıldı.

            Kullanıcı: {safeUser}
            Rol: {safeRole}
            IP Adresi: {safeIp}
            Tarayıcı / Cihaz: {safeUserAgent}
            Tarih (TR): {turkeyText}
            Tarih (UTC): {utcText}
            """;

        TryQueueEmail(recipientEmail, subject, htmlBody, textBody);
    }

    /// <inheritdoc />
    public void QueueEditorContentAlert(
        string adminEmail,
        string editorUsername,
        string actionLabel,
        string newsTitle,
        int newsId,
        DateTime utcTimestamp)
    {
        var safeEditor = string.IsNullOrWhiteSpace(editorUsername) ? "Editor" : editorUsername.Trim();
        var safeAction = string.IsNullOrWhiteSpace(actionLabel) ? "İçerik İşlemi" : actionLabel.Trim();
        var safeTitle = string.IsNullOrWhiteSpace(newsTitle) ? "(Başlıksız)" : newsTitle.Trim();
        var (utcText, turkeyText) = FormatTimestamps(utcTimestamp);

        const string subject = "SON GÜN - Editör İçerik Bildirimi";

        var htmlBody = $"""
            <!DOCTYPE html>
            <html lang="tr">
            <head><meta charset="utf-8" /></head>
            <body style="font-family: Arial, sans-serif; color: #1f2937; line-height: 1.5;">
                <h2 style="color: #991b1b;">SON GÜN - Editör İçerik Bildirimi</h2>
                <p>Bir editör haber içeriği üzerinde işlem gerçekleştirdi.</p>
                <table style="border-collapse: collapse; margin-top: 12px;">
                    <tr><td style="padding: 4px 12px 4px 0; font-weight: bold;">İşlem:</td><td>{WebUtility.HtmlEncode(safeAction)}</td></tr>
                    <tr><td style="padding: 4px 12px 4px 0; font-weight: bold;">Editör:</td><td>{WebUtility.HtmlEncode(safeEditor)}</td></tr>
                    <tr><td style="padding: 4px 12px 4px 0; font-weight: bold;">Haber Başlığı:</td><td>{WebUtility.HtmlEncode(safeTitle)}</td></tr>
                    <tr><td style="padding: 4px 12px 4px 0; font-weight: bold;">Haber ID:</td><td>{WebUtility.HtmlEncode(newsId.ToString())}</td></tr>
                    <tr><td style="padding: 4px 12px 4px 0; font-weight: bold;">Tarih (TR):</td><td>{WebUtility.HtmlEncode(turkeyText)}</td></tr>
                    <tr><td style="padding: 4px 12px 4px 0; font-weight: bold;">Tarih (UTC):</td><td>{WebUtility.HtmlEncode(utcText)}</td></tr>
                </table>
            </body>
            </html>
            """;

        var textBody = $"""
            SON GÜN - Editör İçerik Bildirimi

            Bir editör haber içeriği üzerinde işlem gerçekleştirdi.

            İşlem: {safeAction}
            Editör: {safeEditor}
            Haber Başlığı: {safeTitle}
            Haber ID: {newsId}
            Tarih (TR): {turkeyText}
            Tarih (UTC): {utcText}
            """;

        TryQueueEmail(adminEmail, subject, htmlBody, textBody);
    }

    private void TryQueueEmail(string recipientEmail, string subject, string htmlBody, string textBody)
    {
        if (!_emailSettings.Enabled)
        {
            _logger.LogDebug("Email notifications are disabled. Skipping email with subject '{Subject}'.", subject);
            return;
        }

        if (string.IsNullOrWhiteSpace(_emailSettings.SmtpHost))
        {
            _logger.LogWarning("SMTP host is not configured. Skipping email notification '{Subject}'.", subject);
            return;
        }

        if (string.IsNullOrWhiteSpace(recipientEmail))
        {
            _logger.LogWarning("Recipient email address is empty. Skipping email notification '{Subject}'.", subject);
            return;
        }

        var sanitizedSubject = SanitizeSubject(subject);
        var message = new EmailMessage(recipientEmail.Trim(), sanitizedSubject, htmlBody, textBody);

        if (!_channel.Writer.TryWrite(message))
        {
            _logger.LogWarning("Failed to enqueue email notification '{Subject}' to {Recipient}.", sanitizedSubject, message.To);
            return;
        }

        _logger.LogDebug("Queued email notification '{Subject}' for {Recipient}.", sanitizedSubject, message.To);
    }

    private static string SanitizeSubject(string subject)
    {
        return subject.Replace("\r", string.Empty).Replace("\n", string.Empty).Trim();
    }

    private static string TruncateUserAgent(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent))
        {
            return "Bilinmiyor";
        }

        var trimmed = userAgent.Trim();
        return trimmed.Length > 200 ? trimmed[..200] : trimmed;
    }

    private static (string UtcText, string TurkeyText) FormatTimestamps(DateTime utcTimestamp)
    {
        var utc = utcTimestamp.Kind == DateTimeKind.Utc
            ? utcTimestamp
            : utcTimestamp.ToUniversalTime();

        var utcOffset = new DateTimeOffset(utc, TimeSpan.Zero);
        var turkeyTime = utcOffset.ToOffset(TimeSpan.FromHours(3));

        return (
            utcOffset.ToString("yyyy-MM-dd HH:mm:ss 'UTC'"),
            turkeyTime.ToString("yyyy-MM-dd HH:mm:ss '+03:00'")
        );
    }
}

/// <summary>
/// Background worker that drains queued email messages and dispatches them via MailKit SMTP.
/// </summary>
public sealed class EmailBackgroundWorker : BackgroundService
{
    private readonly EmailNotificationService _notificationService;
    private readonly EmailSettings _emailSettings;
    private readonly ILogger<EmailBackgroundWorker> _logger;

    public EmailBackgroundWorker(
        EmailNotificationService notificationService,
        IOptions<EmailSettings> emailSettings,
        ILogger<EmailBackgroundWorker> logger)
    {
        _notificationService = notificationService;
        _emailSettings = emailSettings.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Email background worker started.");

        try
        {
            await foreach (var message in _notificationService.Reader.ReadAllAsync(stoppingToken))
            {
                try
                {
                    await SendEmailAsync(message, stoppingToken);
                    _logger.LogInformation("Sent email notification '{Subject}' to {Recipient}.", message.Subject, message.To);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to send email notification '{Subject}' to {Recipient}.", message.Subject, message.To);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Graceful shutdown requested.
        }

        _logger.LogInformation("Email background worker stopped.");
    }

    private async Task SendEmailAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var mimeMessage = new MimeMessage();
        mimeMessage.From.Add(new MailboxAddress(_emailSettings.FromName, _emailSettings.FromAddress));
        mimeMessage.To.Add(MailboxAddress.Parse(message.To));
        mimeMessage.Subject = message.Subject;

        var bodyBuilder = new BodyBuilder
        {
            HtmlBody = message.HtmlBody,
            TextBody = message.TextBody
        };
        mimeMessage.Body = bodyBuilder.ToMessageBody();

        using var client = new SmtpClient
        {
            Timeout = 15000
        };

        var secureSocketOptions = !_emailSettings.UseSsl
            ? SecureSocketOptions.None
            : _emailSettings.SmtpPort == 465
                ? SecureSocketOptions.SslOnConnect
                : SecureSocketOptions.StartTls;

        await client.ConnectAsync(_emailSettings.SmtpHost, _emailSettings.SmtpPort, secureSocketOptions, cancellationToken);

        if (!string.IsNullOrWhiteSpace(_emailSettings.SmtpUsername))
        {
            await client.AuthenticateAsync(_emailSettings.SmtpUsername, _emailSettings.SmtpPassword, cancellationToken);
        }

        await client.SendAsync(mimeMessage, cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
    }
}

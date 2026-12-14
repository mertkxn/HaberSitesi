namespace SonGun.Models;

/// <summary>
/// Configuration options for outgoing SMTP email notifications.
/// </summary>
public class EmailSettings
{
    public const string SectionName = "EmailSettings";

    public bool Enabled { get; set; } = true;
    public string SmtpHost { get; set; } = string.Empty;
    public int SmtpPort { get; set; } = 1025;
    public string SmtpUsername { get; set; } = string.Empty;
    public string SmtpPassword { get; set; } = string.Empty;
    public bool UseSsl { get; set; } = false;
    public string FromAddress { get; set; } = "noreply@songun.local";
    public string FromName { get; set; } = "SON GUN Haber";
}

namespace ToolRequests.Services;

public sealed class EmailOptions
{
    public string Mode { get; set; } = "Development";
    public string FromEmail { get; set; } = "noreply@example.com";
    public string FromName { get; set; } = "Tool Requests";
    public string SmtpHost { get; set; } = "smtp.office365.com";
    public int SmtpPort { get; set; } = 587;
    public bool EnableSsl { get; set; } = true;
    public string? UserName { get; set; }
    public string? Password { get; set; }
}

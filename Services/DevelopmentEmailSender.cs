using ToolRequests.Models;

namespace ToolRequests.Services;

public sealed class DevelopmentEmailSender : IEmailSender
{
    private readonly List<EmailMessage> _outbox = [];
    private readonly Lock _lock = new();
    private readonly ILogger<DevelopmentEmailSender> _logger;

    public DevelopmentEmailSender(ILogger<DevelopmentEmailSender> logger)
    {
        _logger = logger;
    }

    public Task SendAsync(EmailMessage message)
    {
        lock (_lock)
        {
            _outbox.Add(message);
        }

        _logger.LogInformation("Email queued for {ToEmail}: {Subject}", message.ToEmail, message.Subject);
        return Task.CompletedTask;
    }

    public IReadOnlyList<EmailMessage> GetOutbox()
    {
        lock (_lock)
        {
            return _outbox
                .OrderByDescending(message => message.CreatedAt)
                .Select(message => new EmailMessage
                {
                    ToName = message.ToName,
                    ToEmail = message.ToEmail,
                    Subject = message.Subject,
                    Body = message.Body,
                    CreatedAt = message.CreatedAt
                })
                .ToList();
        }
    }
}

using ToolRequests.Models;

namespace ToolRequests.Services;

public interface IEmailSender
{
    Task SendAsync(EmailMessage message);
}

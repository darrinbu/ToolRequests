using ToolRequests.Models;

namespace ToolRequests.Services;

public sealed class ApprovalNotificationService
{
    private readonly ToolRequestStore _store;
    private readonly IEmailSender _emailSender;
    private readonly ILogger<ApprovalNotificationService> _logger;

    public ApprovalNotificationService(
        ToolRequestStore store,
        IEmailSender emailSender,
        ILogger<ApprovalNotificationService> logger)
    {
        _store = store;
        _emailSender = emailSender;
        _logger = logger;
    }

    public async Task<NotificationResult> NotifyCurrentApproverAsync(int requestId, string baseUrl)
    {
        var request = _store.GetById(requestId);
        var step = request?.ApprovalSteps.FirstOrDefault(item => item.Decision == ApprovalDecision.Pending);

        if (request is null)
        {
            return NotificationResult.Skipped($"Request #{requestId} was not found.");
        }

        if (step is null)
        {
            return NotificationResult.Skipped($"Request #{requestId} has no pending approver.");
        }

        var approver = _store.GetUserByName(step.ApproverName);
        if (approver is null)
        {
            return NotificationResult.Skipped($"Notification skipped: approver '{step.ApproverName}' was not found in the synced directory.");
        }

        if (string.IsNullOrWhiteSpace(approver.Email))
        {
            return NotificationResult.Skipped($"Notification skipped: {approver.FullName} does not have an email address in the synced directory.");
        }

        var approvalUrl = $"{baseUrl}/Approvals?role={step.Role}";
        var detailUrl = $"{baseUrl}/Requests/Details/{request.Id}";

        try
        {
            await _emailSender.SendAsync(new EmailMessage
            {
                ToName = approver.FullName,
                ToEmail = approver.Email,
                Subject = $"Tool request #{request.Id} waiting for your approval",
                Body = $"""
Hello {approver.FullName},

Tool request #{request.Id} is waiting for your approval.

Request: {request.ToolDescription}
Department: {request.Department}
Amount: {request.DollarAmount:C}
Due date: {request.DueDate:MMM d, yyyy}

Approval queue: {approvalUrl}
Request details: {detailUrl}
"""
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send approval notification for request {RequestId} to {ApproverEmail}.", request.Id, approver.Email);
            return NotificationResult.Failed($"Notification failed for {approver.FullName} <{approver.Email}>: {ex.Message}");
        }

        _logger.LogInformation("Sent approval notification for request {RequestId} to {ApproverEmail}.", request.Id, approver.Email);
        return NotificationResult.Sent($"Notification sent to {approver.FullName} <{approver.Email}>.");
    }
}

public sealed record NotificationResult(bool WasSent, bool WasSkipped, string Message)
{
    public static NotificationResult Sent(string message)
    {
        return new NotificationResult(true, false, message);
    }

    public static NotificationResult Skipped(string message)
    {
        return new NotificationResult(false, true, message);
    }

    public static NotificationResult Failed(string message)
    {
        return new NotificationResult(false, false, message);
    }
}

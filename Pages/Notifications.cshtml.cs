using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.ComponentModel.DataAnnotations;
using ToolRequests.Models;
using ToolRequests.Services;

namespace ToolRequests.Pages;

public class NotificationsModel : PageModel
{
    private readonly DevelopmentEmailSender _developmentEmailSender;
    private readonly IEmailSender _emailSender;
    private readonly ToolRequestStore _store;

    public NotificationsModel(
        DevelopmentEmailSender developmentEmailSender,
        IEmailSender emailSender,
        ToolRequestStore store)
    {
        _developmentEmailSender = developmentEmailSender;
        _emailSender = emailSender;
        _store = store;
    }

    [BindProperty]
    [EmailAddress]
    public string? TestToEmail { get; set; }

    public IReadOnlyList<EmailMessage> Messages { get; private set; } = [];

    public IActionResult OnGet()
    {
        if (!CurrentApprover.IsAdmin(HttpContext.Session))
        {
            return RedirectToPage("/Account/Login", new { returnUrl = Url.Page("/Notifications") });
        }

        Messages = _developmentEmailSender.GetOutbox();
        return Page();
    }

    public async Task<IActionResult> OnPostTestAsync()
    {
        if (!CurrentApprover.IsAdmin(HttpContext.Session))
        {
            return RedirectToPage("/Account/Login", new { returnUrl = Url.Page("/Notifications") });
        }

        var currentApproverName = CurrentApprover.GetName(HttpContext.Session);
        var currentApprover = string.IsNullOrWhiteSpace(currentApproverName)
            ? null
            : _store.GetUserByName(currentApproverName);
        var toEmail = string.IsNullOrWhiteSpace(TestToEmail)
            ? currentApprover?.Email
            : TestToEmail.Trim();

        if (string.IsNullOrWhiteSpace(toEmail))
        {
            ModelState.AddModelError(nameof(TestToEmail), "Enter an email address for the test.");
            Messages = _developmentEmailSender.GetOutbox();
            return Page();
        }

        if (!ModelState.IsValid)
        {
            Messages = _developmentEmailSender.GetOutbox();
            return Page();
        }

        try
        {
            await _emailSender.SendAsync(new EmailMessage
            {
                ToName = toEmail,
                ToEmail = toEmail,
                Subject = "Tool Requests email test",
                Body = $"""
Hello,

This is a test email from the Tool Requests prototype.

If you received this, approval notifications can be sent through the configured email sender.
"""
            });

            TempData["Message"] = $"Test email sent to {toEmail}.";
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"Test email failed: {ex.Message}";
        }

        return RedirectToPage();
    }
}

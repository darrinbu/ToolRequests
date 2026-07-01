using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ToolRequests.Models;
using ToolRequests.Services;

namespace ToolRequests.Pages.Approvals;

public class IndexModel : PageModel
{
    private readonly ToolRequestStore _store;
    private readonly ApprovalNotificationService _notifications;

    public IndexModel(ToolRequestStore store, ApprovalNotificationService notifications)
    {
        _store = store;
        _notifications = notifications;
    }

    [BindProperty(SupportsGet = true)]
    public ApprovalRole Role { get; set; } = ApprovalRole.Supervisor;

    [BindProperty]
    public string? Notes { get; set; }

    public IReadOnlyList<ToolRequest> Requests { get; private set; } = [];
    public string? CurrentApproverName { get; private set; }
    public ApprovalRole? CurrentApproverRole { get; private set; }

    public IActionResult OnGet()
    {
        CurrentApproverName = CurrentApprover.GetName(HttpContext.Session);
        CurrentApproverRole = CurrentApprover.GetRole(HttpContext.Session);

        if (CurrentApproverName is null || CurrentApproverRole is null || CurrentApproverRole != Role)
        {
            return RedirectToPage("/Account/Login", new { role = Role, returnUrl = Url.Page("/Approvals/Index", new { role = Role }) });
        }

        Requests = Role == ApprovalRole.Manager
            ? _store.GetAll()
            : _store.GetPendingForApprover(Role, CurrentApproverName);
        return Page();
    }

    public async Task<IActionResult> OnPostApproveAsync(int id, ApprovalRole role)
    {
        var approverName = CurrentApprover.GetName(HttpContext.Session);
        if (approverName is null || CurrentApprover.GetRole(HttpContext.Session) != role)
        {
            return RedirectToPage("/Account/Login", new { role });
        }

        if (_store.Decide(id, role, approverName, ApprovalDecision.Approved, Notes))
        {
            var notification = await _notifications.NotifyCurrentApproverAsync(id, GetBaseUrl());
            TempData[notification.WasSent ? "NotificationMessage" : "NotificationWarning"] = notification.Message;
        }

        return RedirectToPage(new { role });
    }

    public IActionResult OnPostReject(int id, ApprovalRole role)
    {
        var approverName = CurrentApprover.GetName(HttpContext.Session);
        if (approverName is null || CurrentApprover.GetRole(HttpContext.Session) != role)
        {
            return RedirectToPage("/Account/Login", new { role });
        }

        _store.Decide(id, role, approverName, ApprovalDecision.Rejected, Notes);
        return RedirectToPage(new { role });
    }

    private string GetBaseUrl()
    {
        return $"{Request.Scheme}://{Request.Host}";
    }
}

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ToolRequests.Models;
using ToolRequests.Services;

namespace ToolRequests.Pages.Account;

public class LoginModel : PageModel
{
    private readonly ToolRequestStore _store;

    public LoginModel(ToolRequestStore store)
    {
        _store = store;
    }

    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    [BindProperty]
    public string? ApproverName { get; set; }

    public IReadOnlyList<CompanyUser> Approvers { get; private set; } = [];

    public void OnGet()
    {
        LoadApprovers();
    }

    public IActionResult OnPost()
    {
        LoadApprovers();

        if (string.IsNullOrWhiteSpace(ApproverName))
        {
            ModelState.AddModelError(nameof(ApproverName), "Choose an approver.");
            return Page();
        }

        var approver = Approvers.FirstOrDefault(user => user.FullName == ApproverName);
        if (approver is null)
        {
            ModelState.AddModelError(nameof(ApproverName), "Choose a valid approver.");
            return Page();
        }

        var approvalRole = approver.Role switch
        {
            CompanyRole.Supervisor => ApprovalRole.Supervisor,
            CompanyRole.Manager => ApprovalRole.Manager,
            CompanyRole.OperationsManager => ApprovalRole.Operations,
            CompanyRole.MaintenanceManager => ApprovalRole.Maintenance,
            _ => ApprovalRole.Supervisor
        };

        CurrentApprover.SignIn(HttpContext.Session, approver.FullName, approvalRole, approver.IsAdmin);

        if (!string.IsNullOrWhiteSpace(ReturnUrl) && Url.IsLocalUrl(ReturnUrl))
        {
            if (!ReturnUrl.Contains("/Approvals", StringComparison.OrdinalIgnoreCase)
                || ReturnUrl.Contains($"role={approvalRole}", StringComparison.OrdinalIgnoreCase))
            {
                return LocalRedirect(ReturnUrl);
            }
        }

        return RedirectToPage("/Approvals/Index", new { role = approvalRole });
    }

    private void LoadApprovers()
    {
        Approvers = _store.GetUsers()
            .ToList();
    }
}

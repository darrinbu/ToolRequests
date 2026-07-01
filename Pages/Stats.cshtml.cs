using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ToolRequests.Models;
using ToolRequests.Services;

namespace ToolRequests.Pages;

public class StatsModel : PageModel
{
    private readonly ToolRequestStore _store;

    public StatsModel(ToolRequestStore store)
    {
        _store = store;
    }

    [BindProperty(SupportsGet = true)]
    public int? Year { get; set; }

    public string ApproverName { get; private set; } = string.Empty;
    public ApprovalRole Role { get; private set; }
    public IReadOnlyList<int> Years { get; private set; } = [];
    public IReadOnlyList<SpendSummary> Summaries { get; private set; } = [];
    public decimal TotalSpend => Summaries.Sum(summary => summary.TotalAmount);
    public int TotalRequests => Summaries.Sum(summary => summary.RequestCount);

    public IActionResult OnGet()
    {
        var approverName = CurrentApprover.GetName(HttpContext.Session);
        var role = CurrentApprover.GetRole(HttpContext.Session);

        if (approverName is null || role is null)
        {
            return RedirectToPage("/Account/Login", new { returnUrl = Url.Page("/Stats") });
        }

        ApproverName = approverName;
        Role = role.Value;
        Years = _store.GetSpendYears(Role, ApproverName);
        Year ??= Years.FirstOrDefault(DateTime.Today.Year);
        Summaries = _store.GetSpendSummary(Role, ApproverName, Year);

        return Page();
    }
}

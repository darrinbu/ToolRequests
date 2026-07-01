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

    [BindProperty(SupportsGet = true)]
    public string? Department { get; set; }

    [BindProperty(SupportsGet = true)]
    public SpendPeriodView Period { get; set; } = SpendPeriodView.Monthly;

    public string ApproverName { get; private set; } = string.Empty;
    public ApprovalRole Role { get; private set; }
    public IReadOnlyList<int> Years { get; private set; } = [];
    public IReadOnlyList<string> Departments { get; private set; } = [];
    public IReadOnlyList<SpendSummary> Summaries { get; private set; } = [];
    public bool CanSelectDepartment { get; private set; }
    public decimal TotalSpend => Summaries.Sum(summary => summary.TotalAmount);
    public int TotalRequests => Summaries.Sum(summary => summary.RequestCount);
    public string SelectedDepartmentLabel => string.IsNullOrWhiteSpace(Department) ? "All departments" : Department;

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
        CanSelectDepartment = Role is ApprovalRole.Operations or ApprovalRole.Maintenance || _store.IsSeniorManagement(ApproverName);
        Departments = _store.GetSpendDepartments(Role, ApproverName);

        if (!string.IsNullOrWhiteSpace(Department)
            && !Departments.Contains(Department, StringComparer.OrdinalIgnoreCase))
        {
            Department = null;
        }

        Years = _store.GetSpendYears(Role, ApproverName, Department);
        Year = Years.Count == 0
            ? DateTime.Today.Year
            : Year is int selectedYear && Years.Contains(selectedYear)
                ? selectedYear
                : Years[0];
        Summaries = _store.GetSpendSummary(Role, ApproverName, Year, Department, Period);

        return Page();
    }
}

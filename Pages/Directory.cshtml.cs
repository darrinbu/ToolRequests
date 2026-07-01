using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ToolRequests.Models;
using ToolRequests.Services;

namespace ToolRequests.Pages;

public class DirectoryModel : PageModel
{
    private readonly ToolRequestStore _store;

    public DirectoryModel(ToolRequestStore store)
    {
        _store = store;
    }

    public IReadOnlyList<CompanyUser> Users { get; private set; } = [];
    public IReadOnlyDictionary<string, DepartmentApprovalRoute> Routes { get; private set; } =
        new Dictionary<string, DepartmentApprovalRoute>();

    public IActionResult OnGet()
    {
        if (!CurrentApprover.IsAdmin(HttpContext.Session))
        {
            return RedirectToPage("/Account/Login", new { returnUrl = Url.Page("/Directory") });
        }

        Users = _store.GetUsers();
        Routes = _store.GetDepartmentRoutes();
        return Page();
    }
}

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ToolRequests.Services;

namespace ToolRequests.Pages.Account;

public class LogoutModel : PageModel
{
    public IActionResult OnGet()
    {
        CurrentApprover.SignOut(HttpContext.Session);
        return RedirectToPage("/Account/Login");
    }
}

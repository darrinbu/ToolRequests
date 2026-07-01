using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ToolRequests.Models;
using ToolRequests.Services;

namespace ToolRequests.Pages.Requests;

public class DetailsModel : PageModel
{
    private readonly ToolRequestStore _store;

    public DetailsModel(ToolRequestStore store)
    {
        _store = store;
    }

    public ToolRequest? RequestItem { get; private set; }

    public IActionResult OnGet(int id)
    {
        RequestItem = _store.GetById(id);
        return RequestItem is null ? NotFound() : Page();
    }
}

using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ToolRequests.Services;

namespace ToolRequests.Pages.Diagnostics;

public class UserJsonModel : PageModel
{
    private readonly OrgApiClient _orgApiClient;
    private readonly ToolRequestStore _store;

    public UserJsonModel(OrgApiClient orgApiClient, ToolRequestStore store)
    {
        _orgApiClient = orgApiClient;
        _store = store;
    }

    [BindProperty(SupportsGet = true)]
    public string Search { get; set; } = "Dana Clark";

    public string Json { get; private set; } = "{}";

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        if (!CurrentApprover.IsAdmin(HttpContext.Session))
        {
            return RedirectToPage("/Account/Login", new { returnUrl = Url.Page("/Diagnostics/UserJson", new { search = Search }) });
        }

        var debugRecord = await _orgApiClient.FindEmployeeDebugRecordAsync(Search, cancellationToken);
        var syncedUser = debugRecord is null ? null : _store.GetUserByName(debugRecord.Parsed.FullName);
        var rawApiObject = debugRecord is null
            ? (JsonElement?)null
            : JsonSerializer.Deserialize<JsonElement>(debugRecord.RawJson);
        var rawFieldPaths = rawApiObject is null
            ? new List<JsonFieldDebugItem>()
            : FlattenJson(rawApiObject.Value).ToList();
        var emailCandidateFields = rawApiObject is null
            ? new List<JsonFieldDebugItem>()
            : FlattenJson(rawApiObject.Value)
                .Where(field => LooksLikeEmailField(field.Path, field.Value))
                .ToList();

        Json = JsonSerializer.Serialize(new
        {
            search = Search,
            parsedByApp = debugRecord?.Parsed,
            syncedUser,
            emailCandidateFields,
            rawFieldPaths,
            rawApiObject
        }, new JsonSerializerOptions { WriteIndented = true });

        return Page();
    }

    private static IEnumerable<JsonFieldDebugItem> FlattenJson(JsonElement element, string path = "$")
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    foreach (var item in FlattenJson(property.Value, $"{path}.{property.Name}"))
                    {
                        yield return item;
                    }
                }

                break;
            case JsonValueKind.Array:
                var index = 0;
                foreach (var item in element.EnumerateArray())
                {
                    foreach (var nestedItem in FlattenJson(item, $"{path}[{index}]"))
                    {
                        yield return nestedItem;
                    }

                    index++;
                }

                if (index == 0)
                {
                    yield return new JsonFieldDebugItem(path, "Array", "[]");
                }

                break;
            default:
                yield return new JsonFieldDebugItem(
                        path,
                        element.ValueKind.ToString(),
                        element.ValueKind == JsonValueKind.Null ? null : element.ToString());
                break;
        }
    }

    private static bool LooksLikeEmailField(string path, string? value)
    {
        return path.Contains("email", StringComparison.OrdinalIgnoreCase)
            || path.Contains("mail", StringComparison.OrdinalIgnoreCase)
            || (!string.IsNullOrWhiteSpace(value)
                && value.Contains('@')
                && value.Contains('.'));
    }

    private sealed record JsonFieldDebugItem(string Path, string Type, string? Value);
}

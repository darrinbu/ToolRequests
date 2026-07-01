using System.Text.Json;
using Microsoft.Extensions.Options;
using ToolRequests.Models;

namespace ToolRequests.Services;

public sealed class OrgApiClient
{
    private readonly HttpClient _httpClient;
    private readonly OrgApiOptions _options;
    private readonly ILogger<OrgApiClient> _logger;

    public OrgApiClient(HttpClient httpClient, IOptions<OrgApiOptions> options, ILogger<OrgApiClient> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<IReadOnlyList<OrgEmployeeRecord>> GetEmployeesAsync(CancellationToken cancellationToken)
    {
        using var document = await GetEmployeeDocumentAsync(cancellationToken);
        var employeeElements = GetEmployeeElements(document.RootElement).ToList();
        var employees = employeeElements
            .Select(MapEmployee)
            .Where(employee => !string.IsNullOrWhiteSpace(employee.FullName))
            .ToList();

        if (employeeElements.Count > 0 && employees.Count == 0)
        {
            _logger.LogWarning(
                "Org API returned {ElementCount} records, but none mapped to employees. First record fields: {Fields}",
                employeeElements.Count,
                string.Join(", ", GetPropertyNames(employeeElements[0])));
        }

        if (employeeElements.Count == 0)
        {
            _logger.LogWarning(
                "Org API response did not contain a recognizable employee array. Root type: {RootType}. Top-level fields: {Fields}",
                document.RootElement.ValueKind,
                string.Join(", ", GetPropertyNames(document.RootElement)));
        }

        return employees;
    }

    public async Task<OrgEmployeeDebugRecord?> FindEmployeeDebugRecordAsync(string searchText, CancellationToken cancellationToken)
    {
        using var document = await GetEmployeeDocumentAsync(cancellationToken);
        var employeeElements = GetEmployeeElements(document.RootElement).ToList();

        foreach (var element in employeeElements)
        {
            var parsed = MapEmployee(element);
            var rawJson = JsonSerializer.Serialize(element, new JsonSerializerOptions { WriteIndented = true });
            if (IsEmployeeMatch(parsed, rawJson, searchText))
            {
                return new OrgEmployeeDebugRecord
                {
                    Parsed = parsed,
                    RawJson = rawJson
                };
            }
        }

        return null;
    }

    private async Task<JsonDocument> GetEmployeeDocumentAsync(CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, _options.Endpoint);
        request.Headers.TryAddWithoutValidation(
            _options.ApiKeyHeaderName,
            string.IsNullOrWhiteSpace(_options.ApiKeyHeaderValuePrefix)
                ? _options.ApiKey
                : $"{_options.ApiKeyHeaderValuePrefix} {_options.ApiKey}");

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
    }

    private static bool IsEmployeeMatch(OrgEmployeeRecord parsed, string rawJson, string searchText)
    {
        if (string.IsNullOrWhiteSpace(searchText))
        {
            return false;
        }

        if (parsed.FullName.Equals(searchText, StringComparison.OrdinalIgnoreCase)
            || parsed.FullName.Contains(searchText, StringComparison.OrdinalIgnoreCase)
            || parsed.EmployeeId.Equals(searchText, StringComparison.OrdinalIgnoreCase)
            || rawJson.Contains(searchText, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var terms = searchText
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(term => term.Length >= 2)
            .ToList();

        return terms.Count > 0
            && terms.All(term => rawJson.Contains(term, StringComparison.OrdinalIgnoreCase));
    }

    private static IEnumerable<JsonElement> GetEmployeeElements(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Array)
        {
            return root.EnumerateArray();
        }

        foreach (var propertyName in new[] { "employees", "Employees", "employeeList", "EmployeeList", "data", "Data", "items", "Items", "value", "Value", "results", "Results", "records", "Records" })
        {
            if (TryGetProperty(root, propertyName, out var array) && array.ValueKind == JsonValueKind.Array)
            {
                return array.EnumerateArray();
            }
        }

        var firstArray = FindFirstArray(root);
        return firstArray?.EnumerateArray() ?? [];
    }

    private static OrgEmployeeRecord MapEmployee(JsonElement element)
    {
        var firstName = ReadNullableString(element, "firstName", "FirstName", "first_name", "First_Name", "givenName", "GivenName", "given_name", "Given_Name", "preferredFirstName", "PreferredFirstName");
        var lastName = ReadNullableString(element, "lastName", "LastName", "last_name", "Last_Name", "surname", "Surname", "familyName", "FamilyName", "family_name", "Family_Name");
        var fullName = ReadString(element, "fullName", "FullName", "full_name", "Full_Name", "employeeFullName", "EmployeeFullName", "employee_full_name", "Employee_Full_Name", "name", "Name", "displayName", "DisplayName", "display_name", "Display_Name", "employeeName", "EmployeeName", "employee_name", "Employee_Name", "preferredName", "PreferredName");

        if (string.IsNullOrWhiteSpace(fullName))
        {
            fullName = $"{firstName} {lastName}".Trim();
        }

        return new OrgEmployeeRecord
        {
            EmployeeId = ReadString(element, "employeeId", "EmployeeId", "employeeID", "EmployeeID", "id", "Id", "empNo", "EmpNo", "employeeNumber", "EmployeeNumber"),
            FullName = fullName,
            Email = ReadString(element, "email", "Email", "emailAddress", "EmailAddress", "email_address", "Email_Address", "mail", "Mail", "workEmail", "WorkEmail", "workEmailAddress", "WorkEmailAddress", "businessEmail", "BusinessEmail", "companyEmail", "CompanyEmail", "primaryEmail", "PrimaryEmail", "userPrincipalName", "UserPrincipalName", "upn", "UPN"),
            Department = ReadString(element, "department", "Department", "departmentName", "DepartmentName", "dept", "Dept", "departmentDescription", "DepartmentDescription"),
            WorkCenterLocation = ReadString(element, "workCenterLocation", "WorkCenterLocation", "workCenter", "WorkCenter", "location", "Location", "site", "Site", "plant", "Plant"),
            ManagerId = ReadEmployeeReferenceId(element, "managerEmployeeId", "ManagerEmployeeId", "managerEmployeeID", "ManagerEmployeeID", "managerId", "ManagerId", "managerID", "ManagerID", "manager", "Manager", "reportsToId", "ReportsToId", "reportsTo", "ReportsTo", "supervisorId", "SupervisorId", "supervisor", "Supervisor", "directManagerId", "DirectManagerId", "directManager", "DirectManager"),
            SupervisorName = ReadNullableString(element, "supervisor", "Supervisor", "supervisorName", "SupervisorName", "reportsTo", "ReportsTo", "directManager", "DirectManager"),
            ManagerName = ReadNullableString(element, "manager", "Manager", "managerName", "ManagerName", "departmentManager", "DepartmentManager"),
            RoleText = ReadNullableString(element, "role", "Role", "jobTitle", "JobTitle", "title", "Title", "position", "Position")
        };
    }

    private static string ReadString(JsonElement element, params string[] names)
    {
        return ReadNullableString(element, names) ?? string.Empty;
    }

    private static string? ReadNullableString(JsonElement element, params string[] names)
    {
        foreach (var name in names)
        {
            if (!TryGetProperty(element, name, out var value))
            {
                continue;
            }

            if (value.ValueKind == JsonValueKind.String)
            {
                return value.GetString();
            }

            if (value.ValueKind is JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False)
            {
                return value.ToString();
            }

            if (value.ValueKind == JsonValueKind.Object)
            {
                var nestedName = ReadNullableString(value, "fullName", "FullName", "name", "Name", "displayName", "DisplayName", "employeeName", "EmployeeName");
                if (!string.IsNullOrWhiteSpace(nestedName))
                {
                    return nestedName;
                }
            }
        }

        return null;
    }

    private static string? ReadEmployeeReferenceId(JsonElement element, params string[] names)
    {
        foreach (var name in names)
        {
            if (!TryGetProperty(element, name, out var value))
            {
                continue;
            }

            if (value.ValueKind == JsonValueKind.String)
            {
                return value.GetString();
            }

            if (value.ValueKind == JsonValueKind.Number)
            {
                return value.ToString();
            }

            if (value.ValueKind == JsonValueKind.Object)
            {
                var id = ReadNullableString(value, "employeeId", "EmployeeId", "employeeID", "EmployeeID", "id", "Id", "empNo", "EmpNo", "employeeNumber", "EmployeeNumber");
                if (!string.IsNullOrWhiteSpace(id))
                {
                    return id;
                }
            }
        }

        return null;
    }

    private static bool TryGetProperty(JsonElement element, string name, out JsonElement value)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
            }
        }

        value = default;
        return false;
    }

    private static JsonElement? FindFirstArray(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            return element;
        }

        if (element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var property in element.EnumerateObject())
        {
            var nested = FindFirstArray(property.Value);
            if (nested is not null)
            {
                return nested;
            }
        }

        return null;
    }

    private static IEnumerable<string> GetPropertyNames(JsonElement element)
    {
        return element.ValueKind == JsonValueKind.Object
            ? element.EnumerateObject().Select(property => property.Name).Take(40)
            : [];
    }
}

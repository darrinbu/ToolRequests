using Microsoft.Extensions.Options;
using ToolRequests.Models;

namespace ToolRequests.Services;

public sealed class OrgDirectorySyncService : IHostedService
{
    private readonly OrgApiClient _client;
    private readonly ToolRequestStore _store;
    private readonly OrgApiOptions _options;
    private readonly ILogger<OrgDirectorySyncService> _logger;

    public OrgDirectorySyncService(
        OrgApiClient client,
        ToolRequestStore store,
        IOptions<OrgApiOptions> options,
        ILogger<OrgDirectorySyncService> logger)
    {
        _client = client;
        _store = store;
        _options = options.Value;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!_options.Enabled)
        {
            _store.SetDirectorySyncStatus(false, 0, 0, "Org API sync is disabled.");
            return;
        }

        if (string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            _logger.LogWarning("Org API sync is enabled but no API key is configured.");
            _store.SetDirectorySyncStatus(false, 0, 0, "Org API sync is enabled but no API key is configured.");
            return;
        }

        try
        {
            var employees = await _client.GetEmployeesAsync(cancellationToken);
            var routes = BuildRoutes(employees);
            _store.ReplaceDirectory(BuildUsers(employees, routes), routes);
            _store.SetDirectorySyncStatus(
                employees.Count > 0,
                employees.Count,
                routes.Count,
                employees.Count > 0
                    ? $"Synced {employees.Count} employees and {routes.Count} approval routes from the org API."
                    : "Org API returned no mapped employees. The app is using fallback users only.");
            _logger.LogInformation(
                "Synced {EmployeeCount} employees and {RouteCount} approval routes from the org API.",
                employees.Count,
                routes.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Org API sync failed. Demo directory remains active.");
            _store.SetDirectorySyncStatus(false, 0, 0, $"Org API sync failed: {ex.Message}");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }

    private IReadOnlyList<CompanyUser> BuildUsers(
        IReadOnlyList<OrgEmployeeRecord> employees,
        IReadOnlyDictionary<string, DepartmentApprovalRoute> routes)
    {
        var employeesByReference = BuildEmployeeReferenceMap(employees);

        var supervisorRefs = employees
            .Select(employee => employee.ManagerId)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var managerRefs = supervisorRefs
            .Select(managerRef => ResolveEmployee(employeesByReference, managerRef)?.ManagerId)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var users = employees.Select((employee, index) =>
        {
            var role = ClassifyRole(employee, supervisorRefs, managerRefs);
            var directManager = ResolveEmployee(employeesByReference, employee.ManagerId);
            var secondLevelManager = ResolveEmployee(employeesByReference, directManager?.ManagerId);

            if (employee.FullName.Equals(_options.OperationsManagerName, StringComparison.OrdinalIgnoreCase))
            {
                role = CompanyRole.OperationsManager;
            }

            if (employee.FullName.Equals(_options.MaintenanceManagerName, StringComparison.OrdinalIgnoreCase))
            {
                role = CompanyRole.MaintenanceManager;
            }

            return new CompanyUser
            {
                Id = index + 1,
                EmployeeId = employee.EmployeeId,
                FullName = employee.FullName,
                Email = GetKnownEmailFallback(employee),
                Department = employee.Department,
                WorkCenterLocation = employee.WorkCenterLocation,
                ManagerId = employee.ManagerId,
                SupervisorName = directManager?.FullName ?? employee.SupervisorName ?? employee.ManagerId,
                ManagerName = secondLevelManager?.FullName ?? employee.ManagerName ?? directManager?.ManagerId,
                Role = role,
                IsAdmin = IsDiagnosticUser(employee)
            };
        }).ToList();

        ApplyApproverResponsibilityDisplay(users, routes);
        EnsureSystemApprover(users, _options.OperationsManagerName, CompanyRole.OperationsManager, "Operations");
        EnsureSystemApprover(users, _options.MaintenanceManagerName, CompanyRole.MaintenanceManager, "Maintenance");

        return users;
    }

    private Dictionary<string, DepartmentApprovalRoute> BuildRoutes(IReadOnlyList<OrgEmployeeRecord> employees)
    {
        var employeesByReference = BuildEmployeeReferenceMap(employees);

        return employees
            .Where(employee => !string.IsNullOrWhiteSpace(employee.Department))
            .Where(employee => !string.IsNullOrWhiteSpace(employee.ManagerId))
            .GroupBy(employee => employee.Department, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                group => group.Key,
                group =>
                {
                    var directManager = group
                        .Where(employee => !string.IsNullOrWhiteSpace(employee.ManagerId))
                        .GroupBy(employee => employee.ManagerId!, StringComparer.OrdinalIgnoreCase)
                        .OrderByDescending(group => group.Count())
                        .Select(group => ResolveEmployee(employeesByReference, group.Key))
                        .FirstOrDefault(employee => employee is not null);

                    var secondLevelManager = ResolveEmployee(employeesByReference, directManager?.ManagerId);

                    var supervisor = directManager?.FullName
                        ?? group.Select(employee => employee.SupervisorName).FirstOrDefault(name => !string.IsNullOrWhiteSpace(name))
                        ?? group.Select(employee => employee.ManagerId).FirstOrDefault(name => !string.IsNullOrWhiteSpace(name))
                        ?? "Default Supervisor";
                    var manager = secondLevelManager?.FullName
                        ?? group.Select(employee => employee.ManagerName).FirstOrDefault(name => !string.IsNullOrWhiteSpace(name))
                        ?? directManager?.ManagerId
                        ?? "Default Manager";

                    return new DepartmentApprovalRoute(
                        supervisor,
                        manager,
                        _options.OperationsManagerName,
                        _options.MaintenanceManagerName);
                },
                StringComparer.OrdinalIgnoreCase);
    }

    private static CompanyRole ClassifyRole(
        OrgEmployeeRecord employee,
        HashSet<string?> supervisorRefs,
        HashSet<string?> managerRefs)
    {
        var roleText = employee.RoleText ?? string.Empty;

        if (roleText.Contains("maintenance", StringComparison.OrdinalIgnoreCase)
            && roleText.Contains("manager", StringComparison.OrdinalIgnoreCase))
        {
            return CompanyRole.MaintenanceManager;
        }

        if (roleText.Contains("operations", StringComparison.OrdinalIgnoreCase)
            && roleText.Contains("manager", StringComparison.OrdinalIgnoreCase))
        {
            return CompanyRole.OperationsManager;
        }

        if (roleText.Contains("manager", StringComparison.OrdinalIgnoreCase)
            || managerRefs.Contains(employee.EmployeeId)
            || managerRefs.Contains(employee.FullName))
        {
            return CompanyRole.Manager;
        }

        if (roleText.Contains("supervisor", StringComparison.OrdinalIgnoreCase)
            || supervisorRefs.Contains(employee.EmployeeId)
            || supervisorRefs.Contains(employee.FullName))
        {
            return CompanyRole.Supervisor;
        }

        return CompanyRole.Requester;
    }

    private static void EnsureSystemApprover(
        List<CompanyUser> users,
        string fullName,
        CompanyRole role,
        string department)
    {
        var existing = users.FirstOrDefault(user => user.FullName.Equals(fullName, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            existing.Role = role;
            if (string.IsNullOrWhiteSpace(existing.Department)
                || existing.Department.Equals("92", StringComparison.OrdinalIgnoreCase))
            {
                existing.Department = department;
            }

            return;
        }

        users.Add(new CompanyUser
        {
            Id = users.Count + 1,
            FullName = fullName,
            Department = department,
            WorkCenterLocation = $"{department} Office",
            Email = string.Empty,
            Role = role,
            IsAdmin = false
        });
    }

    private static bool IsDiagnosticUser(OrgEmployeeRecord employee)
    {
        return employee.FullName.Equals("Darrin Bueckert", StringComparison.OrdinalIgnoreCase)
            || IsItDepartment(employee.Department);
    }

    private static string GetKnownEmailFallback(OrgEmployeeRecord employee)
    {
        if (!string.IsNullOrWhiteSpace(employee.Email))
        {
            return employee.Email;
        }

        return employee.FullName.Equals("Darrin Bueckert", StringComparison.OrdinalIgnoreCase)
            ? "dbueckert@tripleerv.com"
            : string.Empty;
    }

    private static bool IsItDepartment(string? department)
    {
        if (string.IsNullOrWhiteSpace(department))
        {
            return false;
        }

        var normalized = department.Trim();
        return normalized.Equals("IT", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("I.T.", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("Information Technology", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("Information Systems", StringComparison.OrdinalIgnoreCase);
    }

    private static void ApplyApproverResponsibilityDisplay(
        List<CompanyUser> users,
        IReadOnlyDictionary<string, DepartmentApprovalRoute> routes)
    {
        foreach (var user in users)
        {
            var responsibleDepartments = user.Role switch
            {
                CompanyRole.Supervisor => routes
                    .Where(route => route.Value.Supervisor.Equals(user.FullName, StringComparison.OrdinalIgnoreCase))
                    .Select(route => route.Key),
                CompanyRole.Manager => routes
                    .Where(route => route.Value.Manager.Equals(user.FullName, StringComparison.OrdinalIgnoreCase))
                    .Select(route => route.Key),
                CompanyRole.OperationsManager => routes
                    .Where(route => route.Value.OperationsManager.Equals(user.FullName, StringComparison.OrdinalIgnoreCase))
                    .Select(route => route.Key),
                CompanyRole.MaintenanceManager => routes
                    .Where(route => route.Value.MaintenanceManager.Equals(user.FullName, StringComparison.OrdinalIgnoreCase))
                    .Select(route => route.Key),
                _ => []
            };

            var departments = responsibleDepartments
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(department => department)
                .ToList();

            if (departments.Count > 0)
            {
                user.Department = string.Join(" / ", departments);
            }
        }
    }

    private static OrgEmployeeRecord? ResolveEmployee(
        IReadOnlyDictionary<string, OrgEmployeeRecord> employeesByReference,
        string? employeeReference)
    {
        if (string.IsNullOrWhiteSpace(employeeReference))
        {
            return null;
        }

        if (employeesByReference.TryGetValue(employeeReference, out var employee))
        {
            return employee;
        }

        return employeesByReference.TryGetValue(NormalizeReference(employeeReference), out employee)
            ? employee
            : null;
    }

    private static Dictionary<string, OrgEmployeeRecord> BuildEmployeeReferenceMap(IReadOnlyList<OrgEmployeeRecord> employees)
    {
        var references = new Dictionary<string, OrgEmployeeRecord>(StringComparer.OrdinalIgnoreCase);

        foreach (var employee in employees)
        {
            AddReference(references, employee.EmployeeId, employee);
            AddReference(references, employee.FullName, employee);
        }

        return references;
    }

    private static void AddReference(
        Dictionary<string, OrgEmployeeRecord> references,
        string? key,
        OrgEmployeeRecord employee)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return;
        }

        references.TryAdd(key, employee);
        references.TryAdd(NormalizeReference(key), employee);
    }

    private static string NormalizeReference(string value)
    {
        var normalized = new string(value
            .Trim()
            .ToLowerInvariant()
            .Where(character => char.IsLetterOrDigit(character) || char.IsWhiteSpace(character))
            .ToArray());

        return string.Join(' ', normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}

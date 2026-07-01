namespace ToolRequests.Models;

public enum CompanyRole
{
    Requester,
    Supervisor,
    Manager,
    OperationsManager,
    MaintenanceManager
}

public sealed class CompanyUser
{
    public int Id { get; set; }
    public string EmployeeId { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public string WorkCenterLocation { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? ManagerId { get; set; }
    public string? SupervisorName { get; set; }
    public string? ManagerName { get; set; }
    public CompanyRole Role { get; set; }
    public bool IsAdmin { get; set; }
}

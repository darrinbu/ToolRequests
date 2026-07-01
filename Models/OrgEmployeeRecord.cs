namespace ToolRequests.Models;

public sealed class OrgEmployeeRecord
{
    public string EmployeeId { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public string WorkCenterLocation { get; set; } = string.Empty;
    public string? ManagerId { get; set; }
    public string? SupervisorName { get; set; }
    public string? ManagerName { get; set; }
    public string? RoleText { get; set; }
}

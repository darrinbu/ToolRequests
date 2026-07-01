namespace ToolRequests.Models;

public sealed class DirectorySyncStatus
{
    public DateTime? LastAttemptAt { get; set; }
    public bool WasSuccessful { get; set; }
    public int EmployeeCount { get; set; }
    public int RouteCount { get; set; }
    public string Message { get; set; } = "Directory has not synced yet.";
}

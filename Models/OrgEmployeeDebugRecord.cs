namespace ToolRequests.Models;

public sealed class OrgEmployeeDebugRecord
{
    public OrgEmployeeRecord Parsed { get; set; } = new();
    public string RawJson { get; set; } = "{}";
}

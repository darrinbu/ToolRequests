namespace ToolRequests.Services;

public sealed class OrgApiOptions
{
    public bool Enabled { get; set; }
    public string Endpoint { get; set; } = "https://api.triplee.net/employee/list";
    public string ApiKey { get; set; } = string.Empty;
    public string ApiKeyHeaderName { get; set; } = "x-apikey";
    public string ApiKeyHeaderValuePrefix { get; set; } = string.Empty;
    public string OperationsManagerName { get; set; } = "Kevin Peters";
    public string MaintenanceManagerName { get; set; } = "Waldemar Grewe";
}

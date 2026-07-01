namespace ToolRequests.Models;

public sealed class SpendSummary
{
    public string Department { get; set; } = string.Empty;
    public int Year { get; set; }
    public int? Month { get; set; }
    public decimal TotalAmount { get; set; }
    public int RequestCount { get; set; }
}

public enum SpendPeriodView
{
    Monthly,
    Yearly
}

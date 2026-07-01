using System.ComponentModel.DataAnnotations;

namespace ToolRequests.Models;

public enum RequestStatus
{
    Draft,
    PendingSupervisor,
    PendingManager,
    PendingOperations,
    PendingMaintenance,
    Approved,
    Rejected
}

public enum ApprovalRole
{
    Supervisor,
    Manager,
    Operations,
    Maintenance
}

public enum ApprovalDecision
{
    Pending,
    Approved,
    Rejected
}

public sealed class ToolRequest
{
    public int Id { get; set; }

    [DataType(DataType.Date)]
    public DateOnly RequestDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    [Required, Display(Name = "Requested by")]
    public string RequestedBy { get; set; } = string.Empty;

    [Required]
    public string Department { get; set; } = string.Empty;

    [Display(Name = "WorkCenter / Location")]
    public string WorkCenterLocation { get; set; } = string.Empty;

    [Required, Display(Name = "Description of the tool")]
    public string ToolDescription { get; set; } = string.Empty;

    [Range(1, 100000), Display(Name = "QTY")]
    public int Quantity { get; set; } = 1;

    [Range(0.01, 1000000), DataType(DataType.Currency), Display(Name = "Dollar Amount")]
    public decimal DollarAmount { get; set; }

    [Required, Display(Name = "Explanation as to why")]
    public string Explanation { get; set; } = string.Empty;

    [Display(Name = "SWP #")]
    public string? SwpNumber { get; set; }

    [Display(Name = "Applicable for SWP")]
    public bool IsSwpApplicable { get; set; }

    [Required, DataType(DataType.Date), Display(Name = "Due Date")]
    public DateOnly DueDate { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddDays(7));

    public RequestStatus Status { get; set; } = RequestStatus.PendingSupervisor;
    public string SupervisorName { get; set; } = string.Empty;
    public string ManagerName { get; set; } = string.Empty;
    public string? OperationsManagerName { get; set; }
    public string? RoutingNote { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public List<RequestAttachment> Attachments { get; set; } = [];
    public List<ApprovalStep> ApprovalSteps { get; set; } = [];
}

public sealed class RequestAttachment
{
    public int Id { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public string StoredFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public DateTime UploadedAt { get; set; } = DateTime.Now;
}

public sealed class ApprovalStep
{
    public int Id { get; set; }
    public ApprovalRole Role { get; set; }
    public string ApproverName { get; set; } = string.Empty;
    public ApprovalDecision Decision { get; set; } = ApprovalDecision.Pending;
    public string? Notes { get; set; }
    public DateTime? DecidedAt { get; set; }
}

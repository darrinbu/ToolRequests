using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ToolRequests.Models;
using ToolRequests.Services;

namespace ToolRequests.Pages.Requests;

public class CreateModel : PageModel
{
    private readonly ToolRequestStore _store;
    private readonly IWebHostEnvironment _environment;
    private readonly ApprovalNotificationService _notifications;

    public CreateModel(ToolRequestStore store, IWebHostEnvironment environment, ApprovalNotificationService notifications)
    {
        _store = store;
        _environment = environment;
        _notifications = notifications;
    }

    [BindProperty]
    public ToolRequest RequestForm { get; set; } = new();

    [BindProperty]
    public List<IFormFile>? Attachments { get; set; }

    [BindProperty]
    public string? SelectedRequesterName { get; set; }

    public IReadOnlyList<string> Departments { get; private set; } = [];
    public IReadOnlyList<CompanyUser> Requesters { get; private set; } = [];
    public string OperationsManagerName { get; private set; } = string.Empty;
    public string MaintenanceManagerName { get; private set; } = string.Empty;
    public decimal OperationsApprovalThreshold { get; private set; }
    public DirectorySyncStatus DirectoryStatus { get; private set; } = new();

    public void OnGet()
    {
        LoadDirectory();
    }

    public bool IsSeniorManagementRequester(string? requesterName)
    {
        return _store.IsSeniorManagementRequester(requesterName);
    }

    public async Task<IActionResult> OnPostAsync()
    {
        LoadDirectory();
        var requester = Requesters.FirstOrDefault(user => user.FullName == SelectedRequesterName);
        RequestForm.RequestedBy = requester?.FullName ?? string.Empty;
        if (requester is not null)
        {
            RequestForm.Department = requester.Department;
            RequestForm.WorkCenterLocation = string.IsNullOrWhiteSpace(RequestForm.WorkCenterLocation)
                ? (string.IsNullOrWhiteSpace(requester.WorkCenterLocation) ? RequestForm.Department : requester.WorkCenterLocation)
                : RequestForm.WorkCenterLocation;
        }
        else if (string.IsNullOrWhiteSpace(RequestForm.WorkCenterLocation))
        {
            RequestForm.WorkCenterLocation = RequestForm.Department;
        }

        if (!RequestForm.IsSwpApplicable)
        {
            RequestForm.SwpNumber = null;
        }

        ModelState.Remove("RequestForm.RequestedBy");
        ModelState.Remove("RequestForm.Department");
        ModelState.Remove("RequestForm.WorkCenterLocation");
        ModelState.Remove(nameof(Attachments));

        if (requester is null)
        {
            ModelState.AddModelError(nameof(SelectedRequesterName), "Choose a valid requester from the directory.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var savedAttachments = new List<RequestAttachment>();
        var uploadPath = Path.Combine(_environment.ContentRootPath, "App_Data", "Uploads");
        Directory.CreateDirectory(uploadPath);

        foreach (var file in (Attachments ?? []).Where(file => file.Length > 0))
        {
            var storedFileName = $"{Guid.NewGuid():N}{Path.GetExtension(file.FileName)}";
            var filePath = Path.Combine(uploadPath, storedFileName);

            await using var stream = System.IO.File.Create(filePath);
            await file.CopyToAsync(stream);

            savedAttachments.Add(new RequestAttachment
            {
                OriginalFileName = Path.GetFileName(file.FileName),
                StoredFileName = storedFileName,
                ContentType = file.ContentType,
                SizeBytes = file.Length
            });
        }

        var id = _store.Create(RequestForm, savedAttachments);
        var notification = await _notifications.NotifyCurrentApproverAsync(id, GetBaseUrl());
        TempData["Message"] = "Request submitted and sent to the supervisor queue.";
        TempData[notification.WasSent ? "NotificationMessage" : "NotificationWarning"] = notification.Message;
        return RedirectToPage("/Requests/Details", new { id });
    }

    private void LoadDirectory()
    {
        Requesters = _store.GetUsers()
            .OrderBy(user => user.FullName)
            .ToList();
        Departments = _store.GetDepartmentRoutes().Keys.ToList();
        OperationsManagerName = _store.OperationsManagerName;
        MaintenanceManagerName = _store.MaintenanceManagerName;
        OperationsApprovalThreshold = _store.OperationsApprovalThreshold;
        DirectoryStatus = _store.GetDirectorySyncStatus();
    }

    private string GetBaseUrl()
    {
        return $"{Request.Scheme}://{Request.Host}";
    }
}

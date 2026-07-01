using ToolRequests.Models;

namespace ToolRequests.Services;

public sealed class ToolRequestStore
{
    private const string DefaultMaintenanceManagerName = "Waldemar Grewe";
    private const string DefaultOperationsManagerName = "Kevin Peters";
    private const decimal OperationsApprovalThresholdAmount = 1000m;
    private static readonly HashSet<string> SeniorManagementRequesters = new(StringComparer.OrdinalIgnoreCase)
    {
        "Darrin Bueckert",
        "Phillip Vallelly",
        "Kevin Peters",
        "Ryan Elias",
        "Mike Elias",
        "Andy Schmidt"
    };
    private readonly List<ToolRequest> _requests = [];
    private readonly List<CompanyUser> _users = [];
    private readonly Lock _lock = new();
    private int _nextRequestId = 1;
    private int _nextAttachmentId = 1;
    private int _nextApprovalStepId = 1;
    private string _operationsManagerName = DefaultOperationsManagerName;
    private string _maintenanceManagerName = DefaultMaintenanceManagerName;
    private DirectorySyncStatus _directorySyncStatus = new();

    private Dictionary<string, DepartmentApprovalRoute> _departmentApprovers =
        new(StringComparer.OrdinalIgnoreCase);

    public ToolRequestStore()
    {
        AddEssentialUsers();
    }

    public string OperationsManagerName
    {
        get
        {
            lock (_lock)
            {
                return _operationsManagerName;
            }
        }
    }

    public string MaintenanceManagerName
    {
        get
        {
            lock (_lock)
            {
                return _maintenanceManagerName;
            }
        }
    }

    public decimal OperationsApprovalThreshold => OperationsApprovalThresholdAmount;

    public bool IsSeniorManagementRequester(string? requesterName)
    {
        return IsSeniorManagement(requesterName);
    }

    public bool IsSeniorManagement(string? name)
    {
        return !string.IsNullOrWhiteSpace(name)
            && SeniorManagementRequesters.Contains(name);
    }

    public bool RequiresManagerApproval(string? supervisorName)
    {
        return !IsSeniorManagementRequester(supervisorName);
    }

    public bool RequiresOperationsApproval(string? requesterName, decimal dollarAmount)
    {
        return dollarAmount > OperationsApprovalThresholdAmount
            && !IsSeniorManagementRequester(requesterName);
    }

    public IReadOnlyList<CompanyUser> GetUsers()
    {
        lock (_lock)
        {
            return _users
                .OrderBy(user => user.Role)
                .ThenBy(user => user.Department)
                .ThenBy(user => user.FullName)
                .Select(Clone)
                .ToList();
        }
    }

    public DirectorySyncStatus GetDirectorySyncStatus()
    {
        lock (_lock)
        {
            return new DirectorySyncStatus
            {
                LastAttemptAt = _directorySyncStatus.LastAttemptAt,
                WasSuccessful = _directorySyncStatus.WasSuccessful,
                EmployeeCount = _directorySyncStatus.EmployeeCount,
                RouteCount = _directorySyncStatus.RouteCount,
                Message = _directorySyncStatus.Message
            };
        }
    }

    public void SetDirectorySyncStatus(bool wasSuccessful, int employeeCount, int routeCount, string message)
    {
        lock (_lock)
        {
            _directorySyncStatus = new DirectorySyncStatus
            {
                LastAttemptAt = DateTime.Now,
                WasSuccessful = wasSuccessful,
                EmployeeCount = employeeCount,
                RouteCount = routeCount,
                Message = message
            };
        }
    }

    public IReadOnlyList<CompanyUser> GetRequesters()
    {
        lock (_lock)
        {
            return _users
                .Where(user => user.Role == CompanyRole.Requester)
                .OrderBy(user => user.FullName)
                .Select(Clone)
                .ToList();
        }
    }

    public IReadOnlyList<CompanyUser> GetApprovers()
    {
        lock (_lock)
        {
            return _users
                .Where(user => user.Role != CompanyRole.Requester || user.IsAdmin)
                .OrderBy(user => user.Role)
                .ThenBy(user => user.FullName)
                .Select(Clone)
                .ToList();
        }
    }

    public CompanyUser? GetUserByName(string fullName)
    {
        lock (_lock)
        {
            var user = _users.FirstOrDefault(user => user.FullName.Equals(fullName, StringComparison.OrdinalIgnoreCase));
            return user is null ? null : Clone(user);
        }
    }

    public void ReplaceDirectory(
        IReadOnlyList<CompanyUser> users,
        IReadOnlyDictionary<string, DepartmentApprovalRoute> departmentRoutes)
    {
        lock (_lock)
        {
            if (users.Count > 0)
            {
                _users.Clear();
                _users.AddRange(users.Select(Clone));
            }

            if (departmentRoutes.Count > 0)
            {
                _departmentApprovers = departmentRoutes.ToDictionary(
                    route => route.Key,
                    route => route.Value,
                    StringComparer.OrdinalIgnoreCase);
                _operationsManagerName = departmentRoutes.Values
                    .Select(route => route.OperationsManager)
                    .FirstOrDefault(name => !string.IsNullOrWhiteSpace(name))
                    ?? _operationsManagerName;
                _maintenanceManagerName = departmentRoutes.Values
                    .Select(route => route.MaintenanceManager)
                    .FirstOrDefault(name => !string.IsNullOrWhiteSpace(name))
                    ?? _maintenanceManagerName;
            }
        }
    }

    public IReadOnlyDictionary<string, DepartmentApprovalRoute> GetDepartmentRoutes()
    {
        lock (_lock)
        {
            return _departmentApprovers
                .OrderBy(route => route.Key)
                .ToDictionary(route => route.Key, route => route.Value, StringComparer.OrdinalIgnoreCase);
        }
    }

    public IReadOnlyList<ToolRequest> GetAll()
    {
        lock (_lock)
        {
            return _requests
                .OrderByDescending(request => request.CreatedAt)
                .Select(Clone)
                .ToList();
        }
    }

    public ToolRequest? GetById(int id)
    {
        lock (_lock)
        {
            var request = _requests.FirstOrDefault(item => item.Id == id);
            return request is null ? null : Clone(request);
        }
    }

    public IReadOnlyList<ToolRequest> GetPendingForRole(ApprovalRole role)
    {
        return GetPendingForApprover(role, null);
    }

    public IReadOnlyList<ToolRequest> GetPendingForApprover(ApprovalRole role, string? approverName)
    {
        lock (_lock)
        {
            return _requests
                .Where(request => request.ApprovalSteps.Any(step => step.Role == role && step.Decision == ApprovalDecision.Pending))
                .Where(request => IsCurrentApproval(request, role))
                .Where(request => string.IsNullOrWhiteSpace(approverName) || request.ApprovalSteps.Any(step => step.Role == role && step.ApproverName == approverName))
                .OrderBy(request => request.DueDate)
                .Select(Clone)
                .ToList();
        }
    }

    public IReadOnlyList<SpendSummary> GetSpendSummary(
        ApprovalRole role,
        string approverName,
        int? year,
        string? department,
        SpendPeriodView periodView)
    {
        lock (_lock)
        {
            var visibleDepartments = GetVisibleDepartments(role, approverName);
            var selectedDepartment = string.IsNullOrWhiteSpace(department) ? null : department.Trim();
            var approvedRequests = _requests
                .Where(request => request.Status == RequestStatus.Approved)
                .Where(request => visibleDepartments is null || visibleDepartments.Contains(request.Department))
                .Where(request => selectedDepartment is null || request.Department.Equals(selectedDepartment, StringComparison.OrdinalIgnoreCase))
                .Where(request => year is null || request.CreatedAt.Year == year);

            if (periodView == SpendPeriodView.Yearly)
            {
                return approvedRequests
                    .GroupBy(request => new { request.Department, request.CreatedAt.Year })
                    .Select(group => new SpendSummary
                    {
                        Department = group.Key.Department,
                        Year = group.Key.Year,
                        Month = null,
                        TotalAmount = group.Sum(request => request.DollarAmount),
                        RequestCount = group.Count()
                    })
                    .OrderByDescending(summary => summary.Year)
                    .ThenBy(summary => summary.Department)
                    .ToList();
            }

            return approvedRequests
                .GroupBy(request => new { request.Department, request.CreatedAt.Year, request.CreatedAt.Month })
                .Select(group => new SpendSummary
                {
                    Department = group.Key.Department,
                    Year = group.Key.Year,
                    Month = group.Key.Month,
                    TotalAmount = group.Sum(request => request.DollarAmount),
                    RequestCount = group.Count()
                })
                .OrderByDescending(summary => summary.Year)
                .ThenByDescending(summary => summary.Month)
                .ThenBy(summary => summary.Department)
                .ToList();
        }
    }

    public IReadOnlyList<string> GetSpendDepartments(ApprovalRole role, string approverName)
    {
        lock (_lock)
        {
            var visibleDepartments = GetVisibleDepartments(role, approverName);

            return _requests
                .Where(request => request.Status == RequestStatus.Approved)
                .Where(request => visibleDepartments is null || visibleDepartments.Contains(request.Department))
                .Select(request => request.Department)
                .Distinct()
                .OrderBy(department => department)
                .ToList();
        }
    }

    public IReadOnlyList<int> GetSpendYears(ApprovalRole role, string approverName, string? department = null)
    {
        lock (_lock)
        {
            var visibleDepartments = GetVisibleDepartments(role, approverName);
            var selectedDepartment = string.IsNullOrWhiteSpace(department) ? null : department.Trim();

            return _requests
                .Where(request => request.Status == RequestStatus.Approved)
                .Where(request => visibleDepartments is null || visibleDepartments.Contains(request.Department))
                .Where(request => selectedDepartment is null || request.Department.Equals(selectedDepartment, StringComparison.OrdinalIgnoreCase))
                .Select(request => request.CreatedAt.Year)
                .Distinct()
                .OrderByDescending(year => year)
                .ToList();
        }
    }

    public int Create(ToolRequest request, IEnumerable<RequestAttachment> attachments)
    {
        lock (_lock)
        {
            var approvers = ResolveApprovalRouteForRequest(request);
            request.Id = _nextRequestId++;
            request.CreatedAt = DateTime.Now;
            request.Status = RequestStatus.PendingSupervisor;
            request.SupervisorName = approvers.Supervisor;
            var requiresManagerApproval = RequiresManagerApproval(approvers.Supervisor);
            var requiresOperationsApproval = requiresManagerApproval
                && !IsSeniorManagementRequester(approvers.Manager)
                && RequiresOperationsApproval(request.RequestedBy, request.DollarAmount);
            request.ManagerName = requiresManagerApproval ? approvers.Manager : string.Empty;
            request.OperationsManagerName = requiresOperationsApproval
                ? approvers.OperationsManager
                : null;
            request.Attachments = attachments.Select(attachment =>
            {
                attachment.Id = _nextAttachmentId++;
                return attachment;
            }).ToList();

            request.ApprovalSteps =
            [
                NewStep(ApprovalRole.Supervisor, approvers.Supervisor)
            ];

            if (requiresManagerApproval)
            {
                request.ApprovalSteps.Add(NewStep(ApprovalRole.Manager, approvers.Manager));
            }

            if (requiresOperationsApproval)
            {
                request.ApprovalSteps.Add(NewStep(ApprovalRole.Operations, approvers.OperationsManager));
            }

            request.ApprovalSteps.Add(NewStep(ApprovalRole.Maintenance, approvers.MaintenanceManager));

            _requests.Add(request);
            return request.Id;
        }
    }

    public bool Decide(int requestId, ApprovalRole role, string approverName, ApprovalDecision decision, string? notes)
    {
        lock (_lock)
        {
            var request = _requests.FirstOrDefault(item => item.Id == requestId);
            var step = request?.ApprovalSteps.FirstOrDefault(item => item.Role == role);

            if (request is null || step is null || step.Decision != ApprovalDecision.Pending)
            {
                return false;
            }

            if (!IsCurrentApproval(request, role))
            {
                return false;
            }

            if (!string.Equals(step.ApproverName, approverName, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            step.Decision = decision;
            step.Notes = notes;
            step.DecidedAt = DateTime.Now;

            request.Status = decision == ApprovalDecision.Rejected
                ? RequestStatus.Rejected
                : GetNextStatus(request);

            return true;
        }
    }

    public (string Supervisor, string Manager) ResolveApprovers(string department)
    {
        return _departmentApprovers.TryGetValue(department, out var approvers)
            ? (approvers.Supervisor, approvers.Manager)
            : ("Default Supervisor", "Default Manager");
    }

    public DepartmentApprovalRoute ResolveApprovalRoute(string department)
    {
        return _departmentApprovers.TryGetValue(department, out var approvers)
            ? approvers
            : new DepartmentApprovalRoute("Default Supervisor", "Default Manager", _operationsManagerName, _maintenanceManagerName);
    }

    private DepartmentApprovalRoute ResolveApprovalRouteForRequest(ToolRequest request)
    {
        var requester = _users.FirstOrDefault(user =>
            user.FullName.Equals(request.RequestedBy, StringComparison.OrdinalIgnoreCase));

        if (requester is not null
            && !string.IsNullOrWhiteSpace(requester.SupervisorName))
        {
            var departmentRoute = ResolveApprovalRoute(request.Department);
            return new DepartmentApprovalRoute(
                requester.SupervisorName,
                string.IsNullOrWhiteSpace(requester.ManagerName) ? departmentRoute.Manager : requester.ManagerName,
                departmentRoute.OperationsManager,
                departmentRoute.MaintenanceManager);
        }

        request.RoutingNote = requester is null
            ? "Requester was not found in the synced directory."
            : "Requester manager chain was missing from the synced directory.";
        return ResolveApprovalRoute(request.Department);
    }

    private ApprovalStep NewStep(ApprovalRole role, string approverName)
    {
        return new ApprovalStep
        {
            Id = _nextApprovalStepId++,
            Role = role,
            ApproverName = approverName
        };
    }

    private static bool IsCurrentApproval(ToolRequest request, ApprovalRole role)
    {
        return (request.Status, role) switch
        {
            (RequestStatus.PendingSupervisor, ApprovalRole.Supervisor) => true,
            (RequestStatus.PendingManager, ApprovalRole.Manager) => true,
            (RequestStatus.PendingOperations, ApprovalRole.Operations) => true,
            (RequestStatus.PendingMaintenance, ApprovalRole.Maintenance) => true,
            _ => false
        };
    }

    private static RequestStatus GetNextStatus(ToolRequest request)
    {
        if (request.ApprovalSteps.Any(step => step.Role == ApprovalRole.Manager && step.Decision == ApprovalDecision.Pending))
        {
            return RequestStatus.PendingManager;
        }

        if (request.ApprovalSteps.Any(step => step.Role == ApprovalRole.Operations && step.Decision == ApprovalDecision.Pending))
        {
            return RequestStatus.PendingOperations;
        }

        if (request.ApprovalSteps.Any(step => step.Role == ApprovalRole.Maintenance && step.Decision == ApprovalDecision.Pending))
        {
            return RequestStatus.PendingMaintenance;
        }

        return RequestStatus.Approved;
    }

    private HashSet<string>? GetVisibleDepartments(ApprovalRole role, string approverName)
    {
        if (role is ApprovalRole.Operations or ApprovalRole.Maintenance || IsSeniorManagement(approverName))
        {
            return null;
        }

        var departments = _departmentApprovers
            .Where(route => role switch
            {
                ApprovalRole.Supervisor => route.Value.Supervisor.Equals(approverName, StringComparison.OrdinalIgnoreCase),
                ApprovalRole.Manager => route.Value.Manager.Equals(approverName, StringComparison.OrdinalIgnoreCase),
                _ => false
            })
            .Select(route => route.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return departments.Count == 0 ? [] : departments;
    }

    private void AddEssentialUsers()
    {
        _users.AddRange(
        [
            new CompanyUser
            {
                Id = 1,
                FullName = "Darrin Bueckert",
                Department = "IT",
                Email = "dbueckert@tripleerv.com",
                Role = CompanyRole.Supervisor,
                IsAdmin = true
            },
            new CompanyUser
            {
                Id = 2,
                FullName = DefaultOperationsManagerName,
                Department = "Operations",
                Role = CompanyRole.OperationsManager
            },
            new CompanyUser
            {
                Id = 3,
                FullName = DefaultMaintenanceManagerName,
                Department = "Maintenance",
                Role = CompanyRole.MaintenanceManager
            }
        ]);
    }

    private static ToolRequest Clone(ToolRequest request)
    {
        return new ToolRequest
        {
            Id = request.Id,
            RequestDate = request.RequestDate,
            RequestedBy = request.RequestedBy,
            Department = request.Department,
            WorkCenterLocation = request.WorkCenterLocation,
            ToolDescription = request.ToolDescription,
            Quantity = request.Quantity,
            DollarAmount = request.DollarAmount,
            Explanation = request.Explanation,
            SwpNumber = request.SwpNumber,
            IsSwpApplicable = request.IsSwpApplicable,
            DueDate = request.DueDate,
            Status = request.Status,
            SupervisorName = request.SupervisorName,
            ManagerName = request.ManagerName,
            OperationsManagerName = request.OperationsManagerName,
            RoutingNote = request.RoutingNote,
            CreatedAt = request.CreatedAt,
            Attachments = request.Attachments.Select(attachment => new RequestAttachment
            {
                Id = attachment.Id,
                OriginalFileName = attachment.OriginalFileName,
                StoredFileName = attachment.StoredFileName,
                ContentType = attachment.ContentType,
                SizeBytes = attachment.SizeBytes,
                UploadedAt = attachment.UploadedAt
            }).ToList(),
            ApprovalSteps = request.ApprovalSteps.Select(step => new ApprovalStep
            {
                Id = step.Id,
                Role = step.Role,
                ApproverName = step.ApproverName,
                Decision = step.Decision,
                Notes = step.Notes,
                DecidedAt = step.DecidedAt
            }).ToList()
        };
    }

    private static CompanyUser Clone(CompanyUser user)
    {
        return new CompanyUser
        {
            Id = user.Id,
            EmployeeId = user.EmployeeId,
            FullName = user.FullName,
            Department = user.Department,
            WorkCenterLocation = user.WorkCenterLocation,
            Email = user.Email,
            ManagerId = user.ManagerId,
            SupervisorName = user.SupervisorName,
            ManagerName = user.ManagerName,
            Role = user.Role,
            IsAdmin = user.IsAdmin
        };
    }
}

public sealed record DepartmentApprovalRoute(string Supervisor, string Manager, string OperationsManager, string MaintenanceManager);

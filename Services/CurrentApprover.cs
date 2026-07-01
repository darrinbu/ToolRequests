using ToolRequests.Models;

namespace ToolRequests.Services;

public static class CurrentApprover
{
    public const string UserNameKey = "ApproverName";
    public const string RoleKey = "ApproverRole";
    public const string IsAdminKey = "ApproverIsAdmin";

    public static string? GetName(ISession session)
    {
        return session.GetString(UserNameKey);
    }

    public static ApprovalRole? GetRole(ISession session)
    {
        var roleText = session.GetString(RoleKey);
        return Enum.TryParse<ApprovalRole>(roleText, out var role) ? role : null;
    }

    public static bool IsAdmin(ISession session)
    {
        return bool.TryParse(session.GetString(IsAdminKey), out var isAdmin) && isAdmin;
    }

    public static void SignIn(ISession session, string name, ApprovalRole role, bool isAdmin)
    {
        session.SetString(UserNameKey, name);
        session.SetString(RoleKey, role.ToString());
        session.SetString(IsAdminKey, isAdmin.ToString());
    }

    public static void SignOut(ISession session)
    {
        session.Remove(UserNameKey);
        session.Remove(RoleKey);
        session.Remove(IsAdminKey);
    }
}

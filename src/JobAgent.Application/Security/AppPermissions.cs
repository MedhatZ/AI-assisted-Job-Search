namespace JobAgent.Application.Security;

public static class AppRoles
{
    public const string Owner = "Owner";
    public const string Admin = "Admin";
    public const string Operator = "Operator";
    public const string Viewer = "Viewer";

    public static IReadOnlyList<string> All { get; } = [Owner, Admin, Operator, Viewer];
}

public static class AppPermissions
{
    public const string ManageProfile = "ManageProfile";
    public const string ManageDocuments = "ManageDocuments";
    public const string ManageJobs = "ManageJobs";
    public const string ManageApplications = "ManageApplications";
    public const string SubmitApplications = "SubmitApplications";
    public const string ManageAutomation = "ManageAutomation";
    public const string ManageSettings = "ManageSettings";
    public const string ManageMailbox = "ManageMailbox";
    public const string ViewAnalytics = "ViewAnalytics";
    public const string ManageUsers = "ManageUsers";
    public const string ViewOperations = "ViewOperations";

    public static IReadOnlyList<string> All { get; } =
    [
        ManageProfile, ManageDocuments, ManageJobs, ManageApplications, SubmitApplications,
        ManageAutomation, ManageSettings, ManageMailbox, ViewAnalytics, ManageUsers, ViewOperations
    ];

    public static IReadOnlyList<string> ForRole(string role) => role switch
    {
        AppRoles.Owner => All,
        AppRoles.Admin => All.Where(p => p != ManageUsers).Concat([ManageUsers]).Distinct().ToList(),
        AppRoles.Operator =>
        [
            ManageProfile, ManageDocuments, ManageJobs, ManageApplications, SubmitApplications,
            ManageAutomation, ManageMailbox, ViewAnalytics, ViewOperations
        ],
        AppRoles.Viewer => [ManageJobs, ManageApplications, ViewAnalytics],
        _ => []
    };
}

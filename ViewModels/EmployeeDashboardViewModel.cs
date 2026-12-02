namespace ANDtr.Web.Features.Dashboard;

/// <summary>
/// Figures shown on the employee dashboard.
/// </summary>
public class EmployeeDashboardViewModel
{
    public string EmployeeName { get; set; } = string.Empty;
    public int TotalNotices { get; set; }
    public int Class1Count { get; set; }
    public int MyReviewsCount { get; set; }
    public int SharedReviewsCount { get; set; }
}

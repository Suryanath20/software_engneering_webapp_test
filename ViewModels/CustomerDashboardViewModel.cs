using ANDtr.Web.Services;

namespace ANDtr.Web.Features.Dashboard;

/// <summary>
/// Figures and shared reviews shown on the customer dashboard.
/// </summary>
public class CustomerDashboardViewModel
{
    public string CustomerName { get; set; } = string.Empty;
    public string CompanyName { get; set; } = string.Empty;
    public int SharedReviewsCount { get; set; }
    public int CustomerCommentsCount { get; set; }
    public List<SharedReviewItemDto> SharedReviews { get; set; } = new();
}

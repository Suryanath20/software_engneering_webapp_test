using ANDtr.Web.Models;
using ANDtr.Web.Services;

namespace ANDtr.Web.Features.Sharing;

/// <summary>
/// Data for the Sharing page: the reviews and customers to choose from,
/// and the current shares of the selected review.
/// </summary>
public class ShareViewModel
{
    public int? SelectedReviewId { get; set; }

    public List<RiskReview> AvailableReviews { get; set; } = new();
    public List<ApplicationUser> AvailableCustomers { get; set; } = new();

    public RiskReview? SelectedReview { get; set; }
    public List<ShareItemDto> CurrentShares { get; set; } = new();
}

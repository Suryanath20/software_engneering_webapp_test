namespace ANDtr.Web.Services;

/// <summary>
/// A review shared with a customer, as shown on the customer's pages.
/// </summary>
public class SharedReviewItemDto
{
    public int ShareId { get; set; }
    public int ReviewId { get; set; }
    public string ReviewTitle { get; set; } = string.Empty;
    public string SharedByName { get; set; } = string.Empty;
    public string? Message { get; set; }
    public DateTime SharedAt { get; set; }
    public int NoticeCount { get; set; }
    public int CustomerCommentCount { get; set; }
}

/// <summary>
/// One share of a review, as shown to employees on the Sharing page.
/// </summary>
public class ShareItemDto
{
    public int ShareId { get; set; }
    public int ReviewId { get; set; }
    public string ReviewTitle { get; set; } = string.Empty;
    public string CustomerId { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string CustomerCompany { get; set; } = string.Empty;
    public DateTime SharedAt { get; set; }
    public bool IsActive { get; set; }
}

/// <summary>
/// US-03: Sharing risk reviews with customers and checking customer access.
/// </summary>
public interface IShareService
{
    Task<(bool Success, string Message)> ShareReviewAsync(int reviewId, string customerId, string sharedById, string? message = null);
    Task<bool> StopSharingAsync(int shareId);
    Task<List<ShareItemDto>> GetSharesForReviewAsync(int reviewId);
    Task<List<SharedReviewItemDto>> GetSharedReviewsForCustomerAsync(string customerId, string? search = null);
    Task<bool> CanCustomerAccessReviewAsync(string customerId, int reviewId);
}

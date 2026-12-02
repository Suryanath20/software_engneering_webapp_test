using Microsoft.EntityFrameworkCore;
using ANDtr.Web.Data;
using ANDtr.Web.Models;

namespace ANDtr.Web.Services;

/// <summary>
/// US-03: Shares risk reviews with customers. A share is never deleted:
/// stopping it sets RevokedAt, so there is a record of who had access and when.
/// </summary>
public class ShareService : IShareService
{
    private readonly AppDbContext _db;

    public ShareService(AppDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Shares a review with an active customer, unless it is already shared with them.
    /// </summary>
    public async Task<(bool Success, string Message)> ShareReviewAsync(int reviewId, string customerId, string sharedById, string? message = null)
    {
        var review = await _db.RiskReviews.FindAsync(reviewId);
        if (review == null)
        {
            return (false, "Review not found.");
        }

        var customer = await _db.Users.FindAsync(customerId);
        if (customer == null || !customer.IsActive)
        {
            return (false, "Customer not found or inactive.");
        }

        // Reviews can only be shared with customer accounts, not employees.
        var isCustomer = await (from userRole in _db.UserRoles
                                join role in _db.Roles on userRole.RoleId equals role.Id
                                where userRole.UserId == customerId && role.Name == "Customer"
                                select userRole).AnyAsync();
        if (!isCustomer)
        {
            return (false, "Reviews can only be shared with customer accounts.");
        }

        var alreadyShared = await _db.ReviewShares
            .AnyAsync(s => s.ReviewId == reviewId && s.CustomerId == customerId && s.RevokedAt == null);
        if (alreadyShared)
        {
            return (false, "This review is already shared with this customer.");
        }

        _db.ReviewShares.Add(new ReviewShare
        {
            ReviewId = reviewId,
            CustomerId = customerId,
            SharedById = sharedById,
            SharedAt = DateTime.UtcNow,
            Message = string.IsNullOrWhiteSpace(message) ? null : message.Trim()
        });

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return (false, "The review could not be shared. Please try again.");
        }

        return (true, "The review has been shared. The customer can now open it from Shared with Me.");
    }

    /// <summary>
    /// Stops an active share. Returns false if the share does not exist or was already stopped.
    /// </summary>
    public async Task<bool> StopSharingAsync(int shareId)
    {
        var share = await _db.ReviewShares.FindAsync(shareId);
        if (share == null || share.RevokedAt != null)
        {
            return false;
        }

        share.RevokedAt = DateTime.UtcNow;

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Lists every share of a review, active and stopped, newest first.
    /// </summary>
    public async Task<List<ShareItemDto>> GetSharesForReviewAsync(int reviewId)
    {
        return await _db.ReviewShares
            .AsNoTracking()
            .Where(s => s.ReviewId == reviewId)
            .OrderByDescending(s => s.SharedAt)
            .Select(s => new ShareItemDto
            {
                ShareId = s.Id,
                ReviewId = s.ReviewId,
                ReviewTitle = s.Review.Title,
                CustomerId = s.CustomerId,
                CustomerName = s.Customer.FullName,
                CustomerCompany = s.Customer.CompanyName ?? string.Empty,
                SharedAt = s.SharedAt,
                IsActive = s.RevokedAt == null
            })
            .ToListAsync();
    }

    /// <summary>
    /// Lists the reviews currently shared with a customer, optionally filtered by title or summary.
    /// </summary>
    public async Task<List<SharedReviewItemDto>> GetSharedReviewsForCustomerAsync(string customerId, string? search = null)
    {
        var query = _db.ReviewShares
            .AsNoTracking()
            .Where(s => s.CustomerId == customerId && s.RevokedAt == null);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(s => s.Review.Title.Contains(term) || (s.Review.Summary != null && s.Review.Summary.Contains(term)));
        }

        return await query
            .OrderByDescending(s => s.SharedAt)
            .Select(s => new SharedReviewItemDto
            {
                ShareId = s.Id,
                ReviewId = s.ReviewId,
                ReviewTitle = s.Review.Title,
                SharedByName = s.SharedBy.FullName != "" ? s.SharedBy.FullName : "ANDtr Risk Team",
                Message = s.Message,
                SharedAt = s.SharedAt,
                NoticeCount = s.Review.ReviewNotices.Count,
                CustomerCommentCount = s.Review.Comments.Count(c => c.AuthorId == customerId)
            })
            .ToListAsync();
    }

    /// <summary>
    /// Server-side check used by every customer page: true only if the review is actively shared with this customer.
    /// </summary>
    public async Task<bool> CanCustomerAccessReviewAsync(string customerId, int reviewId)
    {
        return await _db.ReviewShares
            .AnyAsync(s => s.CustomerId == customerId && s.ReviewId == reviewId && s.RevokedAt == null);
    }
}

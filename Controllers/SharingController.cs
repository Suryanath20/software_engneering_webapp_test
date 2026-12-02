using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ANDtr.Web.Data;
using ANDtr.Web.Models;
using ANDtr.Web.Services;

namespace ANDtr.Web.Features.Sharing;

/// <summary>
/// US-03: Lets employees share a risk review with a customer and stop sharing it.
/// </summary>
[Authorize(Roles = "Employee")]
public class SharingController : Controller
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IShareService _shareService;

    public SharingController(
        AppDbContext db,
        UserManager<ApplicationUser> userManager,
        IShareService shareService)
    {
        _db = db;
        _userManager = userManager;
        _shareService = shareService;
    }

    /// <summary>
    /// Shows the sharing form, the selected review and who it is shared with.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Index(int? reviewId = null)
    {
        var reviews = await _db.RiskReviews
            .Include(r => r.ReviewNotices)
            .Include(r => r.Shares)
            .OrderByDescending(r => r.UpdatedAt)
            .ToListAsync();

        // Only active customer accounts can be picked.
        var customers = (await _userManager.GetUsersInRoleAsync("Customer"))
            .Where(c => c.IsActive)
            .OrderBy(c => c.FullName)
            .ToList();

        // Default to the most recently updated review.
        var selectedReview = reviews.FirstOrDefault(r => r.Id == reviewId) ?? reviews.FirstOrDefault();

        var model = new ShareViewModel
        {
            SelectedReviewId = selectedReview?.Id,
            AvailableReviews = reviews,
            AvailableCustomers = customers,
            SelectedReview = selectedReview
        };

        if (selectedReview != null)
        {
            model.CurrentShares = await _shareService.GetSharesForReviewAsync(selectedReview.Id);
        }

        return View("Sharing", model);
    }

    /// <summary>
    /// Shares the chosen review with the chosen customer.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Share(int reviewId, string customerId, string? message)
    {
        var employeeId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";

        if (string.IsNullOrWhiteSpace(customerId))
        {
            TempData["Error"] = "Select a customer to share with.";
            return RedirectToAction(nameof(Index), new { reviewId });
        }

        var result = await _shareService.ShareReviewAsync(reviewId, customerId, employeeId, message);
        if (result.Success)
        {
            TempData["Success"] = result.Message;
        }
        else
        {
            TempData["Error"] = result.Message;
        }

        return RedirectToAction(nameof(Index), new { reviewId });
    }

    /// <summary>
    /// Stops sharing a review. The customer loses access straight away.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> StopSharing(int shareId, int? reviewId = null)
    {
        var stopped = await _shareService.StopSharingAsync(shareId);

        if (stopped)
        {
            TempData["Success"] = "Sharing has been stopped.";
        }
        else
        {
            TempData["Error"] = "Could not stop sharing. It may already have been stopped.";
        }

        return RedirectToAction(nameof(Index), new { reviewId });
    }
}

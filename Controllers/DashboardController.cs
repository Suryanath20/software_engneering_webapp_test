using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ANDtr.Web.Data;
using ANDtr.Web.Models;
using ANDtr.Web.Services;

namespace ANDtr.Web.Features.Dashboard;

/// <summary>
/// US-02: Shows a different dashboard for employees and customers.
/// </summary>
[Authorize]
public class DashboardController : Controller
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IShareService _shareService;

    public DashboardController(
        AppDbContext db,
        UserManager<ApplicationUser> userManager,
        IShareService shareService)
    {
        _db = db;
        _userManager = userManager;
        _shareService = shareService;
    }

    /// <summary>
    /// Sends the user to the dashboard for their role.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        if (User.IsInRole("Customer"))
        {
            return await Customer();
        }

        if (User.IsInRole("Employee"))
        {
            return await Employee();
        }

        // A signed-in user with no role should not see either dashboard.
        return RedirectToAction("AccessDenied", "Accounts");
    }

    /// <summary>
    /// Employee dashboard: dataset totals, the employee's reviews and how many reviews are shared.
    /// </summary>
    [HttpGet]
    [Authorize(Roles = "Employee")]
    public async Task<IActionResult> Employee()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
        var user = await _userManager.FindByIdAsync(userId);

        var totalNotices = await _db.RecallNotices.CountAsync();
        var class1Count = await _db.RecallNotices.CountAsync(n => n.RecallClass == "1");
        var myReviewsCount = await _db.RiskReviews.CountAsync(r => r.CreatedById == userId);
        var sharedReviewsCount = await _db.ReviewShares
            .Where(s => s.RevokedAt == null)
            .Select(s => s.ReviewId)
            .Distinct()
            .CountAsync();

        var model = new EmployeeDashboardViewModel
        {
            EmployeeName = user?.FullName ?? "Employee",
            TotalNotices = totalNotices,
            Class1Count = class1Count,
            MyReviewsCount = myReviewsCount,
            SharedReviewsCount = sharedReviewsCount
        };

        return View("EmployeeDashboard", model);
    }

    /// <summary>
    /// Customer dashboard: only the reviews currently shared with this customer.
    /// </summary>
    [HttpGet]
    [Authorize(Roles = "Customer")]
    public async Task<IActionResult> Customer()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
        var user = await _userManager.FindByIdAsync(userId);

        var sharedReviews = await _shareService.GetSharedReviewsForCustomerAsync(userId);
        var commentCount = await _db.Comments.CountAsync(c => c.AuthorId == userId);

        var model = new CustomerDashboardViewModel
        {
            CustomerName = user?.FullName ?? "Customer",
            CompanyName = user?.CompanyName ?? "Partner Hospital",
            SharedReviewsCount = sharedReviews.Count,
            CustomerCommentsCount = commentCount,
            SharedReviews = sharedReviews
        };

        return View("CustomerDashboard", model);
    }
}

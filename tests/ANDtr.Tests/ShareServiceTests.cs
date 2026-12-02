using Microsoft.AspNetCore.Identity;
using ANDtr.Web.Data;
using ANDtr.Web.Models;
using ANDtr.Web.Services;
using Xunit;

namespace ANDtr.Tests;

/// <summary>
/// US-03 tests: sharing reviews, stopping sharing and customer access checks.
/// </summary>
public class ShareServiceTests
{
    /// <summary>
    /// Creates one employee, two customers (with their roles) and one review.
    /// </summary>
    private async Task<(string empId, string cust1Id, string cust2Id, int reviewId)> SetupBaseData(AppDbContext db)
    {
        var employeeRole = new IdentityRole("Employee") { Id = "role-emp" };
        var customerRole = new IdentityRole("Customer") { Id = "role-cust" };

        var employee = new ApplicationUser
        {
            Id = "emp-1",
            UserName = "emp@andtr.test",
            FullName = "Suryanath Sunil",
            IsActive = true
        };

        var cust1 = new ApplicationUser
        {
            Id = "cust-1",
            UserName = "cust1@client.test",
            FullName = "Maya Patel",
            CompanyName = "Northfield Medical",
            IsActive = true
        };

        var cust2 = new ApplicationUser
        {
            Id = "cust-2",
            UserName = "cust2@client.test",
            FullName = "Daniel Okafor",
            CompanyName = "Westbridge Hospital",
            IsActive = true
        };

        var review = new RiskReview
        {
            Id = 10,
            Title = "Anesthesia gas machine leak review",
            CreatedById = employee.Id,
            Status = "Published"
        };

        db.Roles.AddRange(employeeRole, customerRole);
        db.Users.AddRange(employee, cust1, cust2);
        db.UserRoles.AddRange(
            new IdentityUserRole<string> { UserId = employee.Id, RoleId = employeeRole.Id },
            new IdentityUserRole<string> { UserId = cust1.Id, RoleId = customerRole.Id },
            new IdentityUserRole<string> { UserId = cust2.Id, RoleId = customerRole.Id });
        db.RiskReviews.Add(review);
        await db.SaveChangesAsync();

        return (employee.Id, cust1.Id, cust2.Id, review.Id);
    }

    [Fact]
    public async Task Customer_CannotAccess_UnsharedReview()
    {
        using var db = TestDbContextFactory.Create("Share_Unshared_Db");
        var (_, cust1Id, _, reviewId) = await SetupBaseData(db);
        var service = new ShareService(db);

        var canAccess = await service.CanCustomerAccessReviewAsync(cust1Id, reviewId);

        Assert.False(canAccess);
    }

    [Fact]
    public async Task Customer_CanAccess_ActivelySharedReview()
    {
        using var db = TestDbContextFactory.Create("Share_Shared_Db");
        var (empId, cust1Id, _, reviewId) = await SetupBaseData(db);
        var service = new ShareService(db);

        var (success, _) = await service.ShareReviewAsync(reviewId, cust1Id, empId, "Please review.");

        Assert.True(success);
        Assert.True(await service.CanCustomerAccessReviewAsync(cust1Id, reviewId));
    }

    [Fact]
    public async Task Customer_CannotAccess_ReviewSharedWithOtherCustomer()
    {
        using var db = TestDbContextFactory.Create("Share_OtherCustomer_Db");
        var (empId, cust1Id, cust2Id, reviewId) = await SetupBaseData(db);
        var service = new ShareService(db);

        await service.ShareReviewAsync(reviewId, cust1Id, empId);

        Assert.False(await service.CanCustomerAccessReviewAsync(cust2Id, reviewId));
    }

    [Fact]
    public async Task StopSharing_RevokesCustomerAccess()
    {
        using var db = TestDbContextFactory.Create("Share_Revoke_Db");
        var (empId, cust1Id, _, reviewId) = await SetupBaseData(db);
        var service = new ShareService(db);

        await service.ShareReviewAsync(reviewId, cust1Id, empId);
        var shareId = (await service.GetSharesForReviewAsync(reviewId))[0].ShareId;

        var stopped = await service.StopSharingAsync(shareId);

        Assert.True(stopped);
        Assert.False(await service.CanCustomerAccessReviewAsync(cust1Id, reviewId));
    }

    [Fact]
    public async Task ShareReview_PreventsDuplicateActiveShare()
    {
        using var db = TestDbContextFactory.Create("Share_Duplicate_Db");
        var (empId, cust1Id, _, reviewId) = await SetupBaseData(db);
        var service = new ShareService(db);

        await service.ShareReviewAsync(reviewId, cust1Id, empId);
        var (success, message) = await service.ShareReviewAsync(reviewId, cust1Id, empId);

        Assert.False(success);
        Assert.Contains("already shared", message);
    }

    [Fact]
    public async Task ShareReview_Fails_WhenReviewDoesNotExist()
    {
        using var db = TestDbContextFactory.Create("Share_NoReview_Db");
        var (empId, cust1Id, _, _) = await SetupBaseData(db);
        var service = new ShareService(db);

        var (success, message) = await service.ShareReviewAsync(999, cust1Id, empId);

        Assert.False(success);
        Assert.Equal("Review not found.", message);
    }

    [Fact]
    public async Task ShareReview_Fails_WhenCustomerIsInactive()
    {
        using var db = TestDbContextFactory.Create("Share_Inactive_Db");
        var (empId, cust1Id, _, reviewId) = await SetupBaseData(db);
        var customer = await db.Users.FindAsync(cust1Id);
        customer!.IsActive = false;
        await db.SaveChangesAsync();
        var service = new ShareService(db);

        var (success, _) = await service.ShareReviewAsync(reviewId, cust1Id, empId);

        Assert.False(success);
        Assert.False(await service.CanCustomerAccessReviewAsync(cust1Id, reviewId));
    }

    [Fact]
    public async Task ShareReview_Fails_WhenUserIsNotACustomer()
    {
        using var db = TestDbContextFactory.Create("Share_NotCustomer_Db");
        var (empId, _, _, reviewId) = await SetupBaseData(db);
        var service = new ShareService(db);

        // Try to share with the employee account instead of a customer.
        var (success, message) = await service.ShareReviewAsync(reviewId, empId, empId);

        Assert.False(success);
        Assert.Contains("customer accounts", message);
    }

    [Fact]
    public async Task StopSharing_ReturnsFalse_WhenAlreadyStopped()
    {
        using var db = TestDbContextFactory.Create("Share_StopTwice_Db");
        var (empId, cust1Id, _, reviewId) = await SetupBaseData(db);
        var service = new ShareService(db);

        await service.ShareReviewAsync(reviewId, cust1Id, empId);
        var shareId = (await service.GetSharesForReviewAsync(reviewId))[0].ShareId;
        await service.StopSharingAsync(shareId);

        var stoppedAgain = await service.StopSharingAsync(shareId);

        Assert.False(stoppedAgain);
    }

    [Fact]
    public async Task ShareReview_CanShareAgain_AfterSharingStopped()
    {
        using var db = TestDbContextFactory.Create("Share_Reshare_Db");
        var (empId, cust1Id, _, reviewId) = await SetupBaseData(db);
        var service = new ShareService(db);

        await service.ShareReviewAsync(reviewId, cust1Id, empId);
        var shareId = (await service.GetSharesForReviewAsync(reviewId))[0].ShareId;
        await service.StopSharingAsync(shareId);

        var (success, _) = await service.ShareReviewAsync(reviewId, cust1Id, empId);

        Assert.True(success);
        Assert.True(await service.CanCustomerAccessReviewAsync(cust1Id, reviewId));
        Assert.Equal(2, (await service.GetSharesForReviewAsync(reviewId)).Count);
    }

    [Fact]
    public async Task GetSharedReviewsForCustomer_FiltersBySearchTerm()
    {
        using var db = TestDbContextFactory.Create("Share_Search_Db");
        var (empId, cust1Id, _, reviewId) = await SetupBaseData(db);
        db.RiskReviews.Add(new RiskReview { Id = 11, Title = "Infusion pump review", CreatedById = empId });
        await db.SaveChangesAsync();
        var service = new ShareService(db);

        await service.ShareReviewAsync(reviewId, cust1Id, empId, "Please check the leak findings.");
        await service.ShareReviewAsync(11, cust1Id, empId);

        var all = await service.GetSharedReviewsForCustomerAsync(cust1Id);
        var filtered = await service.GetSharedReviewsForCustomerAsync(cust1Id, "Infusion");

        Assert.Equal(2, all.Count);
        Assert.Single(filtered);
        Assert.Equal("Infusion pump review", filtered[0].ReviewTitle);
        Assert.Contains(all, r => r.Message == "Please check the leak findings.");
    }
}

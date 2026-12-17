using System.Linq.Expressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Quire.Web.Data;
using Quire.Web.Models;
using Quire.Web.ViewModels;

namespace Quire.Web.Services;

public interface ICustomerService
{
    Task<PagedResult<CustomerListItemViewModel>> SearchAsync(string? search, int page, CancellationToken cancellationToken = default);
    Task<CustomerDetailsViewModel?> GetDetailsAsync(string id, CancellationToken cancellationToken = default);
    Task<bool> SetDeactivatedAsync(string id, bool deactivated);
}

/// <summary>Admin view of customer accounts.</summary>
public class CustomerService(ApplicationDbContext db, UserManager<ApplicationUser> users) : ICustomerService
{
    public Task<PagedResult<CustomerListItemViewModel>> SearchAsync(
        string? search, int page, CancellationToken cancellationToken = default)
    {
        var query = Customers();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(u =>
                u.Email!.Contains(term) || u.Profile!.FirstName.Contains(term) || u.Profile.LastName.Contains(term));
        }

        return query.OrderByDescending(u => u.CreatedAtUtc).ThenBy(u => u.Id)
            .Select(ToListItem)
            .ToPagedResultAsync(page, 15, cancellationToken);
    }

    public async Task<CustomerDetailsViewModel?> GetDetailsAsync(string id, CancellationToken cancellationToken = default)
    {
        var summary = await Customers().Where(u => u.Id == id).Select(ToListItem).FirstOrDefaultAsync(cancellationToken);
        if (summary is null)
        {
            return null;
        }

        var phone = await db.Users.Where(u => u.Id == id).Select(u => u.PhoneNumber).FirstAsync(cancellationToken);
        var addresses = await db.Addresses.AsNoTracking().Where(a => a.UserId == id).ToListAsync(cancellationToken);
        var orders = await db.Orders.AsNoTracking()
            .Where(o => o.UserId == id)
            .OrderByDescending(o => o.PlacedAtUtc)
            .Take(20)
            .Select(OrderService.ToSummary)
            .ToListAsync(cancellationToken);

        return new CustomerDetailsViewModel(summary, phone, addresses, orders);
    }

    public async Task<bool> SetDeactivatedAsync(string id, bool deactivated)
    {
        var user = await users.FindByIdAsync(id);

        // Admin accounts are refused here, so an admin cannot lock out a colleague or themselves.
        if (user is null || !await users.IsInRoleAsync(user, AppRoles.Customer))
        {
            return false;
        }

        // Identity already refuses sign-in while LockoutEnd is in the future, so deactivation reuses it.
        await users.SetLockoutEndDateAsync(user, deactivated ? DateTimeOffset.MaxValue : null);
        await users.ResetAccessFailedCountAsync(user);

        // A new security stamp makes existing login cookies invalid, ending sessions on all devices.
        await users.UpdateSecurityStampAsync(user);
        return true;
    }

    private IQueryable<ApplicationUser> Customers() =>
        from user in db.Users.AsNoTracking()
        join userRole in db.UserRoles on user.Id equals userRole.UserId
        join role in db.Roles on userRole.RoleId equals role.Id
        where role.Name == AppRoles.Customer
        select user;

    // A lock caused by wrong passwords lasts minutes and is not a deactivation.
    private static readonly DateTimeOffset DeactivatedFrom = new(9000, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly Expression<Func<ApplicationUser, CustomerListItemViewModel>> ToListItem =
        u => new CustomerListItemViewModel(
            u.Id,
            u.Profile!.FirstName + " " + u.Profile.LastName,
            u.Email!,
            u.CreatedAtUtc,
            u.Orders.Count,
            u.Orders.Where(o => o.Status == OrderStatus.Delivered).Sum(o => o.Total),
            u.LockoutEnd != null && u.LockoutEnd > DeactivatedFrom);
}

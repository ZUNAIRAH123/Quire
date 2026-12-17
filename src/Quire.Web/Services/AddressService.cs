using Microsoft.EntityFrameworkCore;
using Quire.Web.Data;
using Quire.Web.Models;
using Quire.Web.ViewModels;

namespace Quire.Web.Services;

public interface IAddressService
{
    Task<IReadOnlyList<Address>> GetAllAsync(string userId, CancellationToken cancellationToken = default);
    Task<AddressFormViewModel?> GetFormAsync(string userId, int id, CancellationToken cancellationToken = default);
    Task<ServiceResult> SaveAsync(string userId, AddressFormViewModel form);
    Task DeleteAsync(string userId, int id);
}

/// <summary>Every query here includes the user id, so customers only ever see their own addresses.</summary>
public class AddressService(ApplicationDbContext db) : IAddressService
{
    private const int MaxAddresses = 10;

    public async Task<IReadOnlyList<Address>> GetAllAsync(string userId, CancellationToken cancellationToken = default) =>
        await db.Addresses.AsNoTracking()
            .Where(a => a.UserId == userId)
            .OrderByDescending(a => a.IsDefault).ThenBy(a => a.Label)
            .ToListAsync(cancellationToken);

    public Task<AddressFormViewModel?> GetFormAsync(string userId, int id, CancellationToken cancellationToken = default) =>
        db.Addresses.AsNoTracking()
            .Where(a => a.Id == id && a.UserId == userId)
            .Select(a => new AddressFormViewModel
            {
                Id = a.Id,
                Label = a.Label,
                RecipientName = a.RecipientName,
                PhoneNumber = a.PhoneNumber,
                Line1 = a.Line1,
                Line2 = a.Line2,
                City = a.City,
                Region = a.Region,
                PostalCode = a.PostalCode,
                Country = a.Country,
                IsDefault = a.IsDefault
            })
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<ServiceResult> SaveAsync(string userId, AddressFormViewModel form)
    {
        var all = await db.Addresses.Where(a => a.UserId == userId).ToListAsync();
        var address = all.FirstOrDefault(a => a.Id == form.Id);

        if (address is null)
        {
            if (form.Id != 0)
            {
                return ServiceResult.Fail("Address not found.");
            }

            if (all.Count >= MaxAddresses)
            {
                return ServiceResult.Fail($"You can save up to {MaxAddresses} addresses. Delete one to add another.");
            }

            address = new Address
            {
                UserId = userId, Label = "", RecipientName = "", PhoneNumber = "",
                Line1 = "", City = "", PostalCode = "", Country = ""
            };
            db.Addresses.Add(address);
        }

        address.Label = form.Label.Trim();
        address.RecipientName = form.RecipientName.Trim();
        address.PhoneNumber = form.PhoneNumber.Trim();
        address.Line1 = form.Line1.Trim();
        address.Line2 = form.Line2?.Trim();
        address.City = form.City.Trim();
        address.Region = form.Region?.Trim();
        address.PostalCode = form.PostalCode.Trim();
        address.Country = form.Country.Trim();

        // Exactly one address is the default: the chosen one, or the first one ever saved.
        var others = all.Where(a => a.Id != address.Id).ToList();
        address.IsDefault = form.IsDefault || others.All(a => !a.IsDefault);
        if (address.IsDefault)
        {
            others.ForEach(a => a.IsDefault = false);
        }

        await db.SaveChangesAsync();
        return ServiceResult.Success();
    }

    public async Task DeleteAsync(string userId, int id)
    {
        var all = await db.Addresses.Where(a => a.UserId == userId).OrderBy(a => a.Id).ToListAsync();
        var address = all.FirstOrDefault(a => a.Id == id);
        if (address is null)
        {
            return;
        }

        db.Addresses.Remove(address);
        if (address.IsDefault && all.FirstOrDefault(a => a.Id != id) is { } next)
        {
            next.IsDefault = true;
        }

        await db.SaveChangesAsync();
    }
}

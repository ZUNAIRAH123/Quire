using Microsoft.EntityFrameworkCore;
using Quire.Web.Data;
using Quire.Web.Models;
using Quire.Web.ViewModels;

namespace Quire.Web.Services;

public interface ICategoryService
{
    Task<IReadOnlyList<CategoryListItemViewModel>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<CategoryFormViewModel?> GetFormAsync(int id, CancellationToken cancellationToken = default);
    Task<ServiceResult> SaveAsync(CategoryFormViewModel form);
    Task<ServiceResult> DeleteAsync(int id);
}

public class CategoryService(ApplicationDbContext db) : ICategoryService
{
    public async Task<IReadOnlyList<CategoryListItemViewModel>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await db.Categories.AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new CategoryListItemViewModel(c.Id, c.Name, c.Description, c.IsActive, c.Products.Count))
            .ToListAsync(cancellationToken);

    public Task<CategoryFormViewModel?> GetFormAsync(int id, CancellationToken cancellationToken = default) =>
        db.Categories.AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new CategoryFormViewModel
            {
                Id = c.Id, Name = c.Name, Description = c.Description, IsActive = c.IsActive
            })
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<ServiceResult> SaveAsync(CategoryFormViewModel form)
    {
        var name = form.Name.Trim();
        var slug = SlugGenerator.Create(name);

        if (await db.Categories.AnyAsync(c => c.Id != form.Id && (c.Name == name || c.Slug == slug)))
        {
            return ServiceResult.Fail("A category with this name already exists.");
        }

        Category? category;
        if (form.Id == 0)
        {
            category = new Category { Name = name, Slug = slug };
            db.Categories.Add(category);
        }
        else
        {
            category = await db.Categories.FindAsync(form.Id);
            if (category is null)
            {
                return ServiceResult.Fail("Category not found.");
            }
        }

        category.Name = name;
        category.Slug = slug;
        category.Description = form.Description?.Trim();
        category.IsActive = form.IsActive;
        await db.SaveChangesAsync();
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> DeleteAsync(int id)
    {
        if (await db.Products.AnyAsync(p => p.CategoryId == id))
        {
            return ServiceResult.Fail("This category still has products. Move them to another category first, or hide this one.");
        }

        var deleted = await db.Categories.Where(c => c.Id == id).ExecuteDeleteAsync();
        return deleted == 0 ? ServiceResult.Fail("Category not found.") : ServiceResult.Success();
    }
}

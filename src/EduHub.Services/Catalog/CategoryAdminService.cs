using EduHub.Data;
using EduHub.Data.Entities;
using Microsoft.EntityFrameworkCore;
using System.Text.RegularExpressions;

namespace EduHub.Services.Catalog;

public sealed record CategoryAdminItem(int Id, string Name, string Slug, string? ParentName);

public sealed class CategoryAdminService(ApplicationDbContext db)
{
    private static readonly (string Name, string Slug)[] Starter =
    [
        ("Programming", "programming"), ("Web Development", "web-development"),
        ("Database", "database"), ("Data Science", "data-science"),
        ("Artificial Intelligence", "artificial-intelligence"), ("Cybersecurity", "cybersecurity"),
        ("Cloud Computing", "cloud-computing"), ("UI/UX Design", "ui-ux-design"), ("Business", "business")
    ];

    public async Task<IReadOnlyList<CategoryAdminItem>> ListAsync(string? query, CancellationToken ct)
    {
        var q = (query ?? "").Trim();
        if (q.Length > 120) q = q[..120];
        return await db.Categories.AsNoTracking().Where(c => q == "" || c.Name.Contains(q) || c.Slug.Contains(q))
            .OrderBy(c => c.Name).Select(c => new CategoryAdminItem(c.CategoryId, c.Name, c.Slug,
                c.ParentCategory == null ? null : c.ParentCategory.Name)).ToListAsync(ct);
    }

    public async Task<string?> SaveAsync(int id, string? name, string? slug, CancellationToken ct, int? parentId = null)
    {
        name = (name ?? "").Trim();
        slug = (slug ?? "").Trim().ToLowerInvariant();
        if (name.Length is < 1 or > 256) return "Enter a category name (1–256 characters).";
        if (id == 0)
        {
            if (parentId.HasValue && !await db.Categories.AnyAsync(c => c.CategoryId == parentId,ct))
                return "Select an existing parent category.";
            if (slug.Length is < 1 or > 64 || !Regex.IsMatch(slug, "^[a-z0-9]+(?:-[a-z0-9]+)*$"))
                return "Enter a unique lowercase slug with letters, numbers and hyphens (max 64).";
            if (await db.Categories.AnyAsync(c => c.Slug == slug, ct)) return "That slug already exists.";
            db.Categories.Add(new Category { Name = name, Slug = slug, ParentCategoryId = parentId });
        }
        else
        {
            var category = await db.Categories.SingleOrDefaultAsync(c => c.CategoryId == id, ct);
            if (category is null) return "Category not found.";
            category.Name = name;
        }
        try { await db.SaveChangesAsync(ct); return null; }
        catch (DbUpdateException) { return "Category could not be saved. Refresh the list and try again."; }
    }

    public async Task<int> AddStarterAsync(CancellationToken ct)
    {
        var existing = await db.Categories.AsNoTracking().Select(c => new { c.Name, c.Slug }).ToListAsync(ct);
        var missing = Starter.Where(s => !existing.Any(e => string.Equals(e.Slug, s.Slug, StringComparison.OrdinalIgnoreCase)
            || string.Equals(e.Name, s.Name, StringComparison.OrdinalIgnoreCase))).ToArray();
        db.Categories.AddRange(missing.Select(s => new Category { Name = s.Name, Slug = s.Slug }));
        await db.SaveChangesAsync(ct);
        return missing.Length;
    }
}

using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OnlineShop.Web.Data;
using OnlineShop.Web.Models;

namespace OnlineShop.Web.Pages.Admin.Sections;

/// <summary>
/// «Разделы главной» (05.12.2026, план, пункт 54): цветные плитки главной и группы меню каталога.
/// Здесь видно, сколько в каждом разделе категорий и товаров, и какие категории с товарами не попали ни в один:
/// в меню они в «Другое», на главной их не видно.
/// </summary>
public class IndexModel(ShopDbContext db) : PageModel
{
    public record Row(HomeSection Section, int Categories, int Products);
    public record Loose(int Id, string Name, string Brand, int Products);

    public List<Row> Rows { get; private set; } = [];
    public List<Loose> Unassigned { get; private set; } = [];

    public async Task OnGetAsync()
    {
        var sections = await db.HomeSections.AsNoTracking().Include(s => s.Categories)
            .OrderBy(s => s.SortOrder).ThenBy(s => s.Id).ToListAsync();
        var counts = await db.Products.Where(p => p.IsActive)
            .GroupBy(p => p.CategoryId).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);
        Rows = sections.Select(s => new Row(s, s.Categories.Count,
            s.Categories.Sum(c => counts.GetValueOrDefault(c.CategoryId)))).ToList();

        var inSection = sections.SelectMany(s => s.Categories.Select(c => c.CategoryId)).ToHashSet();
        Unassigned = (await db.Categories.AsNoTracking().Where(c => c.IsActive)
                .Select(c => new { c.Id, c.Name, Brand = c.Brand.Name }).ToListAsync())
            .Where(c => !inSection.Contains(c.Id) && counts.GetValueOrDefault(c.Id) > 0)
            .Select(c => new Loose(c.Id, c.Name, c.Brand, counts[c.Id]))
            .OrderBy(c => c.Brand).ThenBy(c => c.Name)
            .ToList();
    }
}

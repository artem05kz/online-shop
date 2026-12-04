using Microsoft.EntityFrameworkCore;
using OnlineShop.Web.Data;
using OnlineShop.Web.Models;

namespace OnlineShop.Web.Services;

/// <summary>
/// Разделы главной из базы (05.12.2026, план, пункт 54). Читаются один раз за запрос, как <see cref="WashCatalog"/>:
/// правка в панели видна со следующего открытия страницы. В страницах доступны как <c>Sections</c>.
/// </summary>
public class HomeSectionCatalog(ShopDbContext db)
{
    /// <param name="CategoryIds">Категории раздела, выбранные в панели.</param>
    public record Section(int Id, string Key, string Title, string Color, string? Image, IReadOnlySet<int> CategoryIds);

    private List<Section>? _all;

    /// <summary>Разделы, которые видны на сайте, по порядку.</summary>
    public IReadOnlyList<Section> All => _all ??= db.HomeSections.AsNoTracking()
        .Where(s => s.IsActive)
        .OrderBy(s => s.SortOrder).ThenBy(s => s.Id)
        .Select(s => new { s.Id, s.Key, s.Title, s.Color, s.Image, Ids = s.Categories.Select(c => c.CategoryId).ToList() })
        .AsEnumerable()
        .Select(s => new Section(s.Id, s.Key, s.Title, s.Color, s.Image, s.Ids.ToHashSet()))
        .ToList();

    public bool Contains(Section section, Category category) => section.CategoryIds.Contains(category.Id);

    /// <summary>Первый раздел, в который входит категория (по его цвету красится шапка категории).</summary>
    public Section? Of(Category category) => All.FirstOrDefault(s => Contains(s, category));

    public Section? Find(string key) => All.FirstOrDefault(s => s.Key == key);
}

using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OnlineShop.Web.Data;
using OnlineShop.Web.Infrastructure;
using OnlineShop.Web.Models;

namespace OnlineShop.Web.Pages.Admin.Sections;

/// <summary>
/// Раздел главной: название, цвет плитки, картинка, порядок, показывать ли, и категории галочками (05.12.2026).
/// Картинки берутся из wwwroot/img/sections: новую рисует дизайнер и кладёт туда при обновлении сайта.
/// </summary>
public class EditModel(ShopDbContext db, IWebHostEnvironment env) : PageModel
{
    private const string TooLong = "Не длиннее {1} символов.";

    public class SectionInput
    {
        [Display(Name = "Название на плитке")]
        [Required(ErrorMessage = "Обязательное поле."), StringLength(60, ErrorMessage = TooLong)]
        public string Title { get; set; } = "";

        [Display(Name = "Цвет плитки")]
        [Required(ErrorMessage = "Выберите цвет.")]
        public string Color { get; set; } = "#33332F";

        [Display(Name = "Картинка")]
        public string? Image { get; set; }

        [Display(Name = "Порядок на главной")]
        [Range(0, 999, ErrorMessage = "От {1} до {2}.")]
        public int SortOrder { get; set; }

        public bool IsActive { get; set; } = true;

        public List<int> CategoryIds { get; set; } = [];
    }

    public record CategoryOption(int Id, string Name, int Products, bool IsChild, bool IsActive, List<string> OtherSections);
    public record BrandGroup(string Brand, List<CategoryOption> Categories);

    [BindProperty(SupportsGet = true)] public int? Id { get; set; }
    [BindProperty] public SectionInput Input { get; set; } = new();
    public List<BrandGroup> Brands { get; private set; } = [];
    public List<string> Images { get; private set; } = [];
    public bool IsNew => Id is null;

    public async Task<IActionResult> OnGetAsync()
    {
        if (Id is { } id)
        {
            var s = await db.HomeSections.Include(x => x.Categories).AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (s is null)
            {
                return NotFound();
            }
            Input = new SectionInput
            {
                Title = s.Title, Color = s.Color, Image = s.Image, SortOrder = s.SortOrder, IsActive = s.IsActive,
                CategoryIds = s.Categories.Select(c => c.CategoryId).ToList(),
            };
        }
        else
        {
            Input.SortOrder = (await db.HomeSections.MaxAsync(s => (int?)s.SortOrder) ?? 0) + 1;
        }
        await LoadAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var section = Id is { } id ? await db.HomeSections.Include(x => x.Categories).FirstOrDefaultAsync(x => x.Id == id) : null;
        if (Id is not null && section is null)
        {
            return NotFound();
        }
        // Пустое поле приходит как null: страница с ошибкой должна открыться, а не упасть.
        Input.Title ??= "";
        var color = (Input.Color ?? "").Trim();
        Input.Color = Regex.IsMatch(color, "^#[0-9a-fA-F]{6}$") ? color : "#33332F";
        if (!Regex.IsMatch(color, "^#[0-9a-fA-F]{6}$"))
        {
            ModelState.AddModelError("Input.Color", "Цвет в виде #RRGGBB, например #2E9BE0.");
        }
        LoadImages();
        var image = string.IsNullOrWhiteSpace(Input.Image) ? null : Input.Image;
        if (image is not null && !Images.Contains(image))
        {
            ModelState.AddModelError("Input.Image", "Такой картинки нет.");
        }
        if (!ModelState.IsValid)
        {
            await LoadAsync();
            return Page();
        }

        if (section is null)
        {
            section = new HomeSection { Key = "s-" + Guid.NewGuid().ToString("N")[..10] };
            db.HomeSections.Add(section);
        }
        section.Title = Input.Title.Trim();
        section.Color = color.ToUpperInvariant();
        section.Image = image;
        section.SortOrder = Input.SortOrder;
        section.IsActive = Input.IsActive;

        var wanted = (await db.Categories.Where(c => Input.CategoryIds.Contains(c.Id)).Select(c => c.Id).ToListAsync()).ToHashSet();
        section.Categories.RemoveAll(c => !wanted.Contains(c.CategoryId));
        foreach (var categoryId in wanted.Where(cid => section.Categories.All(c => c.CategoryId != cid)))
        {
            section.Categories.Add(new HomeSectionCategory { CategoryId = categoryId });
        }
        await db.SaveChangesAsync();
        TempData.Flash($"Раздел «{section.Title}» сохранён. На сайте уже новый вид.");
        return RedirectToPage("Index");
    }

    private void LoadImages()
    {
        var dir = Path.Combine(env.WebRootPath, "img", "sections");
        Images = Directory.Exists(dir)
            ? Directory.GetFiles(dir).Select(Path.GetFileName).Where(f => f is not null && Regex.IsMatch(f, @"\.(webp|png|jpe?g)$", RegexOptions.IgnoreCase))
                .Select(f => f!).Order().ToList()
            : [];
    }

    private async Task LoadAsync()
    {
        LoadImages();
        var counts = await db.Products.Where(p => p.IsActive)
            .GroupBy(p => p.CategoryId).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);
        var membership = (await db.HomeSectionCategories.Where(x => Id == null || x.HomeSectionId != Id)
                .Select(x => new { x.CategoryId, x.HomeSection.Title }).ToListAsync())
            .GroupBy(x => x.CategoryId).ToDictionary(g => g.Key, g => g.Select(x => x.Title).ToList());
        var categories = await db.Categories.AsNoTracking()
            .Select(c => new { c.Id, c.Name, c.ParentId, c.IsActive, c.SortOrder, Brand = c.Brand.Name })
            .ToListAsync();
        Brands = categories.GroupBy(c => c.Brand).OrderBy(g => g.Key)
            .Select(g => new BrandGroup(g.Key, g
                .OrderBy(c => c.ParentId ?? c.Id).ThenBy(c => c.ParentId is null ? 0 : 1).ThenBy(c => c.SortOrder).ThenBy(c => c.Name)
                .Select(c => new CategoryOption(c.Id, c.Name, counts.GetValueOrDefault(c.Id), c.ParentId is not null, c.IsActive,
                    membership.GetValueOrDefault(c.Id) ?? []))
                .ToList()))
            .ToList();
    }
}

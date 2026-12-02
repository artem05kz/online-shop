using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OnlineShop.Web.Data;
using OnlineShop.Web.Infrastructure;
using OnlineShop.Web.Models;

namespace OnlineShop.Web.Pages.Admin.WashSettings;

/// <summary>
/// Услуга мойки: добавить или поправить (03.12.2026). Удалять услугу нельзя, только скрыть с сайта:
/// на неё ссылаются прошлые записи и отчёт мойки.
/// </summary>
public class ServiceModel(ShopDbContext db) : PageModel
{
    private const string TooLong = "Не длиннее {1} символов.";

    public class InputModel
    {
        [Display(Name = "Название")]
        [Required(ErrorMessage = "Обязательное поле."), StringLength(100, ErrorMessage = TooLong)]
        public string Name { get; set; } = "";

        [Display(Name = "Что входит")]
        [StringLength(300, ErrorMessage = TooLong)]
        public string? Text { get; set; }

        [Display(Name = "Сколько длится, минут")]
        [Range(10, 600, ErrorMessage = "От {1} до {2} минут.")]
        public int Minutes { get; set; } = 60;

        [Display(Name = "Цена от, ₸")]
        [Range(typeof(decimal), "0", "10000000", ErrorMessage = "Цена от 0 до 10 000 000 ₸.")]
        public decimal? PriceFrom { get; set; }

        [Display(Name = "Очерёдность в списке")]
        [Range(0, 1000, ErrorMessage = "Число от {1} до {2}.")]
        public int SortOrder { get; set; }

        [Display(Name = "Показывать на сайте")] public bool IsActive { get; set; } = true;
    }

    [BindProperty] public InputModel Input { get; set; } = new();
    public int? Id { get; private set; }

    public async Task<IActionResult> OnGetAsync(int? id)
    {
        Id = id;
        if (id is null)
        {
            Input.SortOrder = (await db.WashServices.MaxAsync(s => (int?)s.SortOrder) ?? 0) + 1;
            return Page();
        }
        var s = await db.WashServices.FindAsync(id);
        if (s is null)
        {
            return NotFound();
        }
        Input = new InputModel
        {
            Name = s.Name, Text = s.Text, Minutes = s.Minutes, PriceFrom = s.PriceFrom, SortOrder = s.SortOrder, IsActive = s.IsActive,
        };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int? id)
    {
        Id = id;
        var service = id is null
            // Код услуги нужен записям и адресу страницы; придумывать его менеджеру незачем.
            ? new WashService { Key = "s-" + Guid.NewGuid().ToString("N")[..8] }
            : await db.WashServices.FindAsync(id);
        if (service is null)
        {
            return NotFound();
        }
        // Хотя бы одна услуга должна оставаться на сайте, иначе записаться будет не на что.
        if (!Input.IsActive && !await db.WashServices.AnyAsync(s => s.IsActive && s.Id != service.Id))
        {
            ModelState.AddModelError("Input.IsActive", "Это последняя услуга на сайте. Сначала включите или добавьте другую.");
        }
        if (!ModelState.IsValid)
        {
            return Page();
        }

        service.Name = Input.Name.Trim();
        service.Text = Input.Text?.Trim() ?? "";
        service.Minutes = Input.Minutes;
        service.PriceFrom = Input.PriceFrom is { } price ? decimal.Round(price) : null;
        service.SortOrder = Input.SortOrder;
        service.IsActive = Input.IsActive;
        if (service.Id == 0)
        {
            db.WashServices.Add(service);
        }
        await db.SaveChangesAsync();
        TempData.Flash($"Услуга «{service.Name}» сохранена. На сайте уже новые данные.");
        return RedirectToPage("Index");
    }
}

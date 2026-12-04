using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OnlineShop.Web.Data;
using OnlineShop.Web.Infrastructure;
using OnlineShop.Web.Models;

namespace OnlineShop.Web.Pages.Admin.Delivery;

/// <summary>
/// «Доставка» (05.12.2026, план, пункт 55): сколько стоит доставка по Актау, с какой суммы она бесплатная
/// и «от» какой суммы по области. Раньше суммы были в коде, и ради новой приходилось выкладывать сайт.
/// Раздел только для менеджера (администратору мойки панель его не открывает, AdminAccess).
/// Уже оформленные заказы хранят свою доставку: правка меняет только новые.
/// </summary>
public class IndexModel(ShopDbContext db) : PageModel
{
    private const string Range = "От {1} до {2}.";

    public class DeliveryInput
    {
        [Display(Name = "Доставка по Актау, ₸")]
        [Required(ErrorMessage = "Обязательное поле."), Range(0, 100_000, ErrorMessage = Range)]
        public int? CityFee { get; set; }

        [Display(Name = "Бесплатно от суммы, ₸")]
        [Required(ErrorMessage = "Обязательное поле."), Range(0, 10_000_000, ErrorMessage = Range)]
        public int? FreeFrom { get; set; }

        [Display(Name = "По области от, ₸")]
        [Required(ErrorMessage = "Обязательное поле."), Range(0, 1_000_000, ErrorMessage = Range)]
        public int? RegionFrom { get; set; }
    }

    [BindProperty] public DeliveryInput Input { get; set; } = new();

    public async Task<IActionResult> OnGetAsync()
    {
        var s = await LoadAsync();
        Input = new DeliveryInput { CityFee = s.CityFee, FreeFrom = s.FreeFrom, RegionFrom = s.RegionFrom };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }
        var s = await LoadAsync();
        if (db.Entry(s).State == EntityState.Detached)
        {
            db.DeliverySettings.Add(s);
        }
        s.CityFee = Input.CityFee!.Value;
        s.FreeFrom = Input.FreeFrom!.Value;
        s.RegionFrom = Input.RegionFrom!.Value;
        await db.SaveChangesAsync();
        TempData.Flash("Доставка сохранена. На сайте уже новые суммы, оформленные заказы не изменились.");
        return RedirectToPage();
    }

    /// <summary>Строка с Id = 1 из миграции; если её удалили руками, создаём заново.</summary>
    private async Task<DeliverySettings> LoadAsync() =>
        await db.DeliverySettings.OrderBy(s => s.Id).FirstOrDefaultAsync() ?? DeliverySettings.First();
}

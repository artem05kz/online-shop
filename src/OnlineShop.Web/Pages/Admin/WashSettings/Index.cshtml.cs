using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OnlineShop.Web.Data;
using OnlineShop.Web.Infrastructure;
using OnlineShop.Web.Models;

namespace OnlineShop.Web.Pages.Admin.WashSettings;

/// <summary>
/// «Мойка: услуги и цены» (03.12.2026, план, пункт 46): мойка (адрес, часы, сколько мест, телефон)
/// и список услуг. Раньше всё это было в коде, и ради новой цены приходилось выкладывать сайт.
/// Раздел только для менеджера: цены решает магазин, администратор мойки их не меняет.
/// </summary>
public class IndexModel(ShopDbContext db) : PageModel
{
    private const string TooLong = "Не длиннее {1} символов.";

    public class WashInput
    {
        [Display(Name = "Название")]
        [Required(ErrorMessage = "Обязательное поле."), StringLength(100, ErrorMessage = TooLong)]
        public string Name { get; set; } = "";

        [Display(Name = "Адрес")]
        [Required(ErrorMessage = "Обязательное поле."), StringLength(200, ErrorMessage = TooLong)]
        public string Address { get; set; } = "";

        [Display(Name = "Открывается")]
        [Required(ErrorMessage = "Укажите время, например 9:00.")]
        public string Opens { get; set; } = "";

        [Display(Name = "Закрывается")]
        [Required(ErrorMessage = "Укажите время, например 21:00.")]
        public string Closes { get; set; } = "";

        [Display(Name = "Мест (машин одновременно)")]
        [Range(1, 20, ErrorMessage = "От {1} до {2}.")]
        public int Boxes { get; set; } = 1;

        [Display(Name = "Телефон мойки")]
        [StringLength(30, ErrorMessage = TooLong)]
        public string? Phone { get; set; }

        [Display(Name = "Запись на сколько дней вперёд")]
        [Range(1, 30, ErrorMessage = "От {1} до {2}.")]
        public int DaysAhead { get; set; } = 5;

        [Display(Name = "Не позже чем за, часов")]
        [Range(0, 48, ErrorMessage = "От {1} до {2}.")]
        public int LeadHours { get; set; } = 2;

        [Display(Name = "Ждём опоздавшего, минут")]
        [Range(0, 120, ErrorMessage = "От {1} до {2}.")]
        public int LateMinutes { get; set; } = 15;

        [Display(Name = "Ссылка на мойку в 2ГИС")]
        [Url(ErrorMessage = "Введите ссылку целиком, начиная с https://"), StringLength(500, ErrorMessage = TooLong)]
        public string? MapUrl { get; set; }
    }

    [BindProperty] public WashInput Wash { get; set; } = new();
    public List<WashService> Services { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        var wash = await db.CarWashes.OrderBy(w => w.Id).FirstAsync();
        Wash = new WashInput
        {
            Name = wash.Name, Address = wash.Address, Boxes = wash.Boxes,
            DaysAhead = wash.DaysAhead, LeadHours = wash.LeadHours, LateMinutes = wash.LateMinutes,
            Opens = wash.Opens.ToString("HH:mm", CultureInfo.InvariantCulture),
            Closes = wash.Closes.ToString("HH:mm", CultureInfo.InvariantCulture),
            Phone = wash.Phone.Length > 0 ? PhoneNumbers.Display(wash.Phone) : "", MapUrl = wash.MapUrl,
        };
        await LoadAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostWashAsync()
    {
        var wash = await db.CarWashes.OrderBy(w => w.Id).FirstAsync();
        var opens = Time(Wash.Opens, "Wash.Opens");
        var closes = Time(Wash.Closes, "Wash.Closes");
        if (opens is { } o && closes is { } c && c <= o)
        {
            ModelState.AddModelError("Wash.Closes", "Мойка должна закрываться позже, чем открывается.");
        }
        var phone = PhoneNumbers.Normalize(Wash.Phone);
        if (!string.IsNullOrWhiteSpace(Wash.Phone) && phone.Length == 0)
        {
            ModelState.AddModelError("Wash.Phone", "Похоже, в номере ошибка. Например: +7 775 700-08-88.");
        }
        if (ModelState.IsValid)
        {
            await CheckFutureBookingsAsync(wash, opens!.Value, closes!.Value);
        }
        if (!ModelState.IsValid)
        {
            await LoadAsync();
            return Page();
        }

        wash.Name = Wash.Name.Trim();
        wash.Address = Wash.Address.Trim();
        wash.Opens = opens!.Value;
        wash.Closes = closes!.Value;
        wash.Boxes = Wash.Boxes;
        wash.DaysAhead = Wash.DaysAhead;
        wash.LeadHours = Wash.LeadHours;
        wash.LateMinutes = Wash.LateMinutes;
        wash.Phone = phone;
        wash.MapUrl = Wash.MapUrl?.Trim() ?? "";
        await db.SaveChangesAsync();
        TempData.Flash("Мойка сохранена. На сайте уже новые данные.");
        return RedirectToPage();
    }

    /// <summary>
    /// Предстоящие записи не должны оказаться вне часов работы или на месте, которого больше нет:
    /// их не было бы видно в календаре. Сначала перенесите такие записи, потом меняйте мойку.
    /// </summary>
    private async Task CheckFutureBookingsAsync(CarWash wash, TimeOnly opens, TimeOnly closes)
    {
        var now = OnlineShop.Web.Services.WashSlots.Now();
        var future = await db.WashBookings
            .Where(b => b.WashKey == wash.Key && b.StartsAt >= now
                && (b.Status == WashBookingStatus.New || b.Status == WashBookingStatus.Confirmed || b.Status == WashBookingStatus.Arrived))
            .Select(b => new { b.StartsAt, b.Minutes, b.Box })
            .ToListAsync();
        var outside = future.Count(b => TimeOnly.FromDateTime(b.StartsAt) < opens
            || b.StartsAt.AddMinutes(b.Minutes) > b.StartsAt.Date.Add(closes.ToTimeSpan()));
        if (outside > 0)
        {
            ModelState.AddModelError("Wash.Closes",
                $"{outside} {Plural.Choose(outside, "предстоящая запись выходит", "предстоящие записи выходят", "предстоящих записей выходят")} " +
                "за новые часы работы. Сначала перенесите их в разделе «Записи на мойку».");
        }
        var lostBox = future.Count(b => b.Box > Wash.Boxes);
        if (lostBox > 0)
        {
            ModelState.AddModelError("Wash.Boxes",
                $"{lostBox} {Plural.Choose(lostBox, "предстоящая запись стоит", "предстоящие записи стоят", "предстоящих записей стоят")} " +
                "на месте с номером больше нового числа мест. Сначала пересадите их на другое место.");
        }
    }

    private TimeOnly? Time(string? raw, string key)
    {
        var text = (raw ?? "").Trim().Replace('.', ':');
        if (TimeOnly.TryParseExact(text, ["H:mm", "HH:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            && time.Minute % 30 == 0)
        {
            return time;
        }
        if (ModelState.GetFieldValidationState(key) != Microsoft.AspNetCore.Mvc.ModelBinding.ModelValidationState.Invalid)
        {
            ModelState.AddModelError(key, "Время по получасам, например 9:00 или 20:30.");
        }
        return null;
    }

    private async Task LoadAsync() =>
        Services = await db.WashServices.AsNoTracking().OrderBy(s => s.SortOrder).ThenBy(s => s.Id).ToListAsync();
}

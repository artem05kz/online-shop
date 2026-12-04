using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OnlineShop.Web.Data;
using OnlineShop.Web.Infrastructure;
using OnlineShop.Web.Models;
using OnlineShop.Web.Services;
using OnlineShop.Web.Services.Telegram;
using OnlineShop.Web.ViewModels;

namespace OnlineShop.Web.Controllers;

/// <summary>
/// Запись на автомойку без регистрации: мойка, услуга, день и время, имя и телефон. Запись сразу занимает
/// время (второй человек его уже не выберет) и уходит администратору в Telegram. Клиент видит свою запись
/// по ссылке и может её отменить.
/// </summary>
public class WashController(ShopDbContext db, WashSlots slots, OrderAlerts alerts, WashCatalog catalog) : Controller
{
    public const string PageUrl = "/wash";
    private const int ProductsShown = 5;

    [HttpGet(PageUrl)]
    public async Task<IActionResult> Index(string? wash, string? service, string? date)
    {
        var now = WashSlots.Now();
        var form = new WashForm
        {
            Wash = (catalog.Find(wash) ?? catalog.Main).Key,
            Service = (catalog.FindService(service) ?? catalog.Services[0]).Key,
        };
        // День: из адреса или первый, где есть свободное время.
        var chosen = catalog.Find(form.Wash)!;
        var svc = catalog.FindService(form.Service)!;
        var days = WashSlots.Days(now);
        DateOnly day;
        if (!TryDay(date, out day) || !days.Contains(day))
        {
            day = days[0];
            foreach (var d in days)
            {
                if ((await slots.ForDayAsync(chosen, svc, d, now)).Any(s => s.Free))
                {
                    day = d;
                    break;
                }
            }
        }
        form.Date = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        await FillContactAsync(form);
        return View(await Page(form, now));
    }

    /// <summary>
    /// Вошедшему покупателю имя и телефон подставляются сами, как при оформлении заказа (04.12.2026).
    /// Откуда: прошлая запись на мойку (с машиной), иначе адрес по умолчанию, иначе последний заказ, иначе имя из профиля.
    /// </summary>
    private async Task FillContactAsync(WashForm form)
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return;
        }
        var userId = User.ShopUserId();
        var last = await db.WashBookings.Where(b => b.UserId == userId)
            .OrderByDescending(b => b.CreatedAt).AsNoTracking().FirstOrDefaultAsync();
        if (last is not null)
        {
            form.Name = last.Name;
            form.Phone = last.Phone.Length > 0 ? PhoneNumbers.Display(last.Phone) : "";
            form.Car = last.Car.Length > 0 ? last.Car : null;
            return;
        }
        var address = await db.Addresses.Where(a => a.UserId == userId).Ordered().AsNoTracking().FirstOrDefaultAsync();
        if (address is not null)
        {
            form.Name = address.FullName;
            form.Phone = address.Phone;
            return;
        }
        var order = await db.Orders.Where(o => o.UserId == userId)
            .OrderByDescending(o => o.CreatedAt).AsNoTracking().FirstOrDefaultAsync();
        if (order is not null)
        {
            form.Name = order.ContactName;
            form.Phone = order.ContactPhone;
            return;
        }
        var user = await db.Users.FindAsync(userId);
        form.Name = user?.FullName ?? "";
        form.Phone = user?.PhoneNumber ?? "";
    }

    /// <summary>Свободное время на день: для страницы, когда меняют мойку, услугу или день.</summary>
    [HttpGet(PageUrl + "/slots")]
    public async Task<IActionResult> Slots(string? wash, string? service, string? date)
    {
        if (catalog.Find(wash) is not { } w || catalog.FindService(service) is not { } s || !TryDay(date, out var day))
        {
            return BadRequest();
        }
        var list = await slots.ForDayAsync(w, s, day, WashSlots.Now());
        return Json(list.Select(x => new { time = x.Time.ToString("HH:mm", CultureInfo.InvariantCulture), free = x.Free }));
    }

    [HttpPost(PageUrl)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Book([Bind(Prefix = "Form")] WashForm form)
    {
        var now = WashSlots.Now();
        var wash = catalog.Find(form.Wash);
        var service = catalog.FindService(form.Service);
        if (wash is null) ModelState.AddModelError("Form.Wash", "Выберите мойку.");
        if (service is null) ModelState.AddModelError("Form.Service", "Выберите услугу.");
        // Пустое поле приходит как null (а не ""): ошибку «обязательное поле» уже показывает [Required].
        var phone = PhoneNumbers.Normalize(form.Phone);
        if (!string.IsNullOrWhiteSpace(form.Phone) && phone.Length == 0)
        {
            ModelState.AddModelError("Form.Phone", "Похоже, в номере ошибка. Например: +7 701 123-45-67.");
        }
        if (!form.AcceptPrivacy)
        {
            ModelState.AddModelError("Form.AcceptPrivacy", "Нужно согласие на обработку данных, чтобы администратор смог вам позвонить.");
        }
        DateTime startsAt = default;
        if (!TryDay(form.Date, out var day) || !TimeOnly.TryParseExact(form.Time, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
        {
            ModelState.AddModelError("Form.Time", "Выберите время.");
        }
        else
        {
            startsAt = day.ToDateTime(time);
            if (wash is not null && (await slots.ClosedAsync(wash.Key, [day])).TryGetValue(day, out var reason))
            {
                ModelState.AddModelError("Form.Time", $"В этот день мойка не принимает запись: {reason}. Выберите другой день.");
            }
        }
        if (!ModelState.IsValid)
        {
            return View("Index", await Page(form, now));
        }

        // Проверка «время свободно» и сохранение идут под одним замком (issue #5): иначе два человека,
        // нажавшие «Записаться» в одну секунду, оба увидят свободное время и займут одно место.
        // Сайт работает одним процессом, поэтому замка в памяти достаточно.
        await BookingLock.WaitAsync();
        WashBooking booking;
        try
        {
            if (!await slots.IsFreeAsync(wash!, service!, startsAt, now))
            {
                ModelState.AddModelError("Form.Time", "Это время уже занято. Выберите другое.");
                return View("Index", await Page(form, now));
            }
            booking = await SaveBookingAsync(form, wash!, service!, startsAt, phone);
        }
        finally
        {
            BookingLock.Release();
        }
        alerts.EnqueueBooking(booking.Id, $"{Request.Scheme}://{Request.Host}");
        TempData["WashBooked"] = true;
        return Redirect(LinkPath(booking));
    }

    /// <summary>Один замок на все записи с сайта: проверка свободного времени и сохранение по очереди.</summary>
    private static readonly SemaphoreSlim BookingLock = new(1, 1);

    private async Task<WashBooking> SaveBookingAsync(WashForm form, CarWash wash, WashService service, DateTime startsAt, string phone)
    {
        var booking = new WashBooking
        {
            WashKey = wash.Key, WashName = wash.Name,
            ServiceKey = service.Key, ServiceName = service.Name, Minutes = service.Minutes,
            StartsAt = startsAt,
            Name = (form.Name ?? "").Trim(), Phone = phone,
            Car = form.Car?.Trim() ?? "", Comment = form.Comment?.Trim() ?? "",
            CreatedAt = DateTime.UtcNow,
            UserId = User.Identity?.IsAuthenticated == true ? User.ShopUserId() : null,
            Source = WashSources.Site,
            Price = service.PriceFrom,
            // Место назначается сразу, администратор может поменять его в панели.
            Box = await slots.FreeBoxAsync(wash, startsAt, service.Minutes),
        };
        db.WashBookings.Add(booking);
        await db.SaveChangesAsync();
        return booking;
    }

    public const string MyUrl = "/accounts/wash";

    /// <summary>
    /// «Мои записи на мойку» в кабинете (24.11): записи, сделанные под этим аккаунтом. Сначала предстоящие
    /// (ближайшая первой), ниже прошедшие и отменённые — новые сверху. Записи гостей сюда не попадают.
    /// </summary>
    [Microsoft.AspNetCore.Authorization.Authorize]
    [HttpGet(MyUrl)]
    public async Task<IActionResult> My()
    {
        var userId = User.ShopUserId();
        var all = await db.WashBookings.Where(b => b.UserId == userId).AsNoTracking().ToListAsync();
        var now = WashSlots.Now();
        var upcoming = all.Where(b => b.Holds && b.EndsAt > now).OrderBy(b => b.StartsAt).ToList();
        var past = all.Except(upcoming).OrderByDescending(b => b.StartsAt).ToList();
        return View(new MyWashViewModel { Upcoming = upcoming, Past = past });
    }

    public static string LinkPath(WashBooking booking) => $"{PageUrl}/booking/{booking.AccessToken}";

    [HttpGet(PageUrl + "/booking/{token:length(32)}")]
    public async Task<IActionResult> Booked(string token)
    {
        var booking = await db.WashBookings.AsNoTracking().FirstOrDefaultAsync(b => b.AccessToken == token);
        if (booking is null)
        {
            return NotFound();
        }

        // Пока человек здесь — средства для машины из раздела «Для авто», что есть в наличии.
        var car = HomeSections.All.First(s => s.Key == "car");
        var products = (await db.Products.ForListing().AsNoTracking().ToListAsync())
            .Where(p => p.InStock && HomeSections.Contains(car, p.Category.Name))
            .OrderBy(p => p.Name)
            .Take(ProductsShown)
            .ToList();

        return View(new WashBookedViewModel
        {
            Booking = booking,
            Wash = catalog.Find(booking.WashKey),
            Products = products,
            JustBooked = TempData["WashBooked"] is true,
            JustCancelled = TempData["WashCancelled"] is true,
            CanCancel = booking.Holds && booking.StartsAt > WashSlots.Now(),
        });
    }

    [HttpPost(PageUrl + "/booking/{token:length(32)}/cancel")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(string token)
    {
        var booking = await db.WashBookings.FirstOrDefaultAsync(b => b.AccessToken == token);
        if (booking is null)
        {
            return NotFound();
        }
        if (booking.Holds && booking.StartsAt > WashSlots.Now())
        {
            booking.Status = WashBookingStatus.Cancelled;
            await db.SaveChangesAsync();
            alerts.EnqueueBooking(booking.Id, $"{Request.Scheme}://{Request.Host}", cancelled: true);
            // 01.12.2026: вместо всплывающей подсказки страница сама показывает «Вы отменили запись».
            TempData["WashCancelled"] = true;
        }
        return Redirect(LinkPath(booking));
    }

    private async Task<WashPageViewModel> Page(WashForm form, DateTime now)
    {
        var wash = catalog.Find(form.Wash) ?? catalog.Main;
        var service = catalog.FindService(form.Service) ?? catalog.Services[0];
        var days = WashSlots.Days(now);
        var day = TryDay(form.Date, out var d) && days.Contains(d) ? d : days[0];
        return new WashPageViewModel
        {
            Form = form,
            Washes = catalog.Washes,
            Services = catalog.Services,
            Days = days,
            Slots = await slots.ForDayAsync(wash, service, day, now),
            Closed = await slots.ClosedAsync(wash.Key, days),
        };
    }

    private static bool TryDay(string? value, out DateOnly day) =>
        DateOnly.TryParseExact(value ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day);
}

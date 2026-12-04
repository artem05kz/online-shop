using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OnlineShop.Web.Data;
using OnlineShop.Web.Infrastructure;
using OnlineShop.Web.Models;
using OnlineShop.Web.Services;

namespace OnlineShop.Web.Pages.Admin.Wash;

/// <summary>
/// Записи на мойку (редизайн 24.11). Два вида: «День» — карточки записей выбранного дня с кнопками
/// «Подтвердить», «Помыли», «Отменить»; «Неделя» — календарь на все дни записи, где видно занятое время
/// по боксам. Сверху у каждого дня — сколько записей, сколько ждут подтверждения и насколько занята мойка.
/// </summary>
public class IndexModel(ShopDbContext db, WashCatalog catalog) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? Date { get; set; }
    [BindProperty(SupportsGet = true)] public string? View { get; set; }

    public bool IsWeek => View == "week";

    /// <summary>Сводка дня: записей (без отменённых), ждут подтверждения, занятость мойки в процентах.</summary>
    public record DayInfo(int Count, int Waiting, int LoadPercent);

    /// <summary>Запись в календаре недели: дорожка (бокс) и сколько дорожек занято в этот день.</summary>
    public record Block(WashBooking Booking, int Lane, int Lanes);

    public IReadOnlyDictionary<DateOnly, DayInfo> Info { get; private set; } = new Dictionary<DateOnly, DayInfo>();
    public IReadOnlyDictionary<DateOnly, List<Block>> Week { get; private set; } = new Dictionary<DateOnly, List<Block>>();
    public CarWash Wash => catalog.Main;

    /// <summary>Календарь дня по местам (CRM, 24.11): номер места → записи. Отменённые не показываются.</summary>
    public IReadOnlyDictionary<int, List<WashBooking>> ByBox { get; private set; } = new Dictionary<int, List<WashBooking>>();
    public DateTime Now { get; private set; }

    public DateOnly Day { get; private set; }
    public IReadOnlyList<DateOnly> Days { get; private set; } = [];
    public IReadOnlyList<WashBooking> Bookings { get; private set; } = [];

    /// <summary>Закрытые дни (26.11.2026): день и закрытие. В эти дни с сайта не записаться.</summary>
    public IReadOnlyDictionary<DateOnly, WashClosedDay> Closed { get; private set; } = new Dictionary<DateOnly, WashClosedDay>();
    public WashClosedDay? DayClosed => Closed.GetValueOrDefault(Day);

    /// <summary>Сколько записей занимают время в выбранный день: их нужно обзвонить, если день закрыли.</summary>
    public int DayHolding => Bookings.Count(b => b.Holds);

    /// <summary>Сколько новых (неподтверждённых) записей на каждый день — для отметки на кнопках дней.</summary>
    public IReadOnlyDictionary<DateOnly, int> NewByDay { get; private set; } = new Dictionary<DateOnly, int>();

    public async Task OnGetAsync()
    {
        var now = WashSlots.Now();
        Now = now;
        Days = WashSlots.Days(now, Math.Max(Wash.DaysAhead, CarWashes.AdminDays));
        Day = DateOnly.TryParseExact(Date ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : Days[0];
        var from = Day.ToDateTime(TimeOnly.MinValue);
        Bookings = await db.WashBookings.Where(b => b.StartsAt >= from && b.StartsAt < from.AddDays(1))
            .OrderBy(b => b.StartsAt).ThenBy(b => b.WashKey).AsNoTracking().ToListAsync();

        DateOnly closedFrom = Day < Days[0] ? Day : Days[0], closedTo = Day > Days[^1] ? Day : Days[^1];
        Closed = await db.WashClosedDays.Where(c => c.WashKey == Wash.Key && c.Day >= closedFrom && c.Day <= closedTo)
            .AsNoTracking().ToDictionaryAsync(c => c.Day);

        var first = Days[0].ToDateTime(TimeOnly.MinValue);
        var last = Days[^1].ToDateTime(TimeOnly.MinValue).AddDays(1);
        NewByDay = (await db.WashBookings.Where(b => b.Status == WashBookingStatus.New && b.StartsAt >= first && b.StartsAt < last)
                .Select(b => b.StartsAt).ToListAsync())
            .GroupBy(DateOnly.FromDateTime).ToDictionary(g => g.Key, g => g.Count());

        // Все записи дней записи (без отменённых) — для сводки по дням и календаря недели.
        var all = await db.WashBookings.Where(b => b.StartsAt >= first && b.StartsAt < last && b.Status != WashBookingStatus.Cancelled)
            .OrderBy(b => b.StartsAt).AsNoTracking().ToListAsync();
        var open = (Wash.Closes - Wash.Opens).TotalMinutes * Wash.Boxes;
        Info = Days.ToDictionary(day => day, day =>
        {
            var list = all.Where(b => DateOnly.FromDateTime(b.StartsAt) == day).ToList();
            // «Не приехал» время не занимает: оно свободно для новой записи.
            var minutes = list.Where(b => b.Status != WashBookingStatus.NoShow).Sum(b => b.Minutes);
            return new DayInfo(list.Count, list.Count(b => b.Status == WashBookingStatus.New),
                open <= 0 ? 0 : (int)Math.Min(100, Math.Round(minutes / open * 100)));
        });
        Week = Days.ToDictionary(day => day, day => Lanes(all.Where(b => DateOnly.FromDateTime(b.StartsAt) == day).ToList()));

        // Записи без места (старые) ставим в свободную колонку только для показа — в базе не меняем.
        var columns = Enumerable.Range(1, Wash.Boxes).ToDictionary(n => n, _ => new List<WashBooking>());
        foreach (var b in Bookings.Where(b => b.Status != WashBookingStatus.Cancelled).OrderBy(b => b.Box == 0).ThenBy(b => b.StartsAt))
        {
            var box = b.Box;
            if (box < 1 || box > Wash.Boxes)
            {
                var busy = columns.Where(c => c.Value.Any(o => o.StartsAt < b.EndsAt && o.EndsAt > b.StartsAt)).Select(c => c.Key).ToList();
                box = WashSlots.PickBox(busy, Wash.Boxes);
                if (box == 0)
                {
                    box = 1;
                }
            }
            columns[box].Add(b);
        }
        ByBox = columns;
    }

    /// <summary>Раскладывает записи дня по дорожкам, чтобы пересекающиеся по времени стояли рядом, а не друг на друге.</summary>
    private static List<Block> Lanes(List<WashBooking> day)
    {
        var ends = new List<DateTime>();
        var placed = new List<(WashBooking B, int Lane)>();
        foreach (var b in day.OrderBy(b => b.StartsAt))
        {
            var lane = ends.FindIndex(e => e <= b.StartsAt);
            if (lane < 0)
            {
                ends.Add(b.EndsAt);
                lane = ends.Count - 1;
            }
            else
            {
                ends[lane] = b.EndsAt;
            }
            placed.Add((b, lane));
        }
        var lanes = Math.Max(1, ends.Count);
        return placed.Select(p => new Block(p.B, p.Lane, lanes)).ToList();
    }

    /// <summary>
    /// «Закрыть запись на день» (26.11.2026): непогода, ремонт или другая причина. С сайта на этот день больше
    /// не записаться, клиент видит причину. Уже сделанные записи остаются: администратор обзванивает клиентов.
    /// </summary>
    public async Task<IActionResult> OnPostCloseDayAsync(string date, string? reason, string? other)
    {
        if (!DateOnly.TryParseExact(date ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
        {
            return BadRequest();
        }
        var text = (reason == "other" ? other : reason)?.Trim() ?? "";
        if (text.Length == 0)
        {
            TempData.Flash("Выберите причину или напишите свою: её увидят клиенты на странице записи.", FlashLevel.Error);
            return RedirectToPage(new { date });
        }
        if (text.Length > 120)
        {
            text = text[..120];
        }
        if (!await db.WashClosedDays.AnyAsync(c => c.WashKey == Wash.Key && c.Day == day))
        {
            db.WashClosedDays.Add(new WashClosedDay
            {
                WashKey = Wash.Key, Day = day, Reason = text, ClosedBy = User.Identity?.Name ?? "", CreatedAt = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
        }
        var from = day.ToDateTime(TimeOnly.MinValue);
        var holding = (await db.WashBookings.Where(b => b.WashKey == Wash.Key && b.StartsAt >= from && b.StartsAt < from.AddDays(1)).ToListAsync())
            .Count(b => b.Holds);
        TempData.Flash(holding == 0
            ? "Запись на этот день закрыта. Клиенты увидят причину на странице записи."
            : $"Запись на этот день закрыта. Уже записано: {holding}. Позвоните клиентам, чтобы перенести или отменить.",
            holding == 0 ? FlashLevel.Success : FlashLevel.Info);
        return RedirectToPage(new { date });
    }

    public async Task<IActionResult> OnPostOpenDayAsync(string date)
    {
        if (!DateOnly.TryParseExact(date ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
        {
            return BadRequest();
        }
        var closed = await db.WashClosedDays.Where(c => c.WashKey == Wash.Key && c.Day == day).ToListAsync();
        db.WashClosedDays.RemoveRange(closed);
        await db.SaveChangesAsync();
        TempData.Flash("Запись на этот день снова открыта.");
        return RedirectToPage(new { date });
    }

    public async Task<IActionResult> OnPostStatusAsync(int id, WashBookingStatus status)
    {
        var booking = await db.WashBookings.FindAsync(id);
        if (booking is null)
        {
            return NotFound();
        }
        booking.Status = status;
        if (status == WashBookingStatus.Confirmed && booking.ConfirmedBy.Length == 0)
        {
            booking.ConfirmedBy = User.Identity?.Name ?? "";
        }
        await db.SaveChangesAsync();
        TempData.Flash(status switch
        {
            WashBookingStatus.Confirmed => $"Запись {booking.Name} на {booking.StartsAt:HH:mm} подтверждена.",
            WashBookingStatus.Cancelled => $"Запись {booking.Name} отменена, время освободилось.",
            WashBookingStatus.Done => $"Отмечено, что {booking.Name} помыли.",
            WashBookingStatus.Arrived => $"{booking.Name} приехал, моем.",
            WashBookingStatus.NoShow => $"Отмечено: {booking.Name} не приехал.",
            _ => "Статус изменён.",
        });
        return RedirectToPage(new { date = DateOnly.FromDateTime(booking.StartsAt).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), view = View });
    }
}

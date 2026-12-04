using Microsoft.EntityFrameworkCore;
using OnlineShop.Web.Data;
using OnlineShop.Web.Infrastructure;
using OnlineShop.Web.Models;

namespace OnlineShop.Web.Services;

/// <summary>Время на сетке записи и свободно ли оно.</summary>
public record WashSlot(TimeOnly Time, bool Free);

/// <summary>
/// Свободное время на мойке. Бокс занят записью от начала до конца услуги; на одно время может быть
/// столько записей, сколько боксов. Отменённые записи время не занимают.
/// </summary>
public class WashSlots(ShopDbContext db)
{
    /// <summary>Сейчас по Актау.</summary>
    public static DateTime Now() => Format.ToLocal(DateTime.UtcNow);

    /// <summary>Дни, на которые можно записаться: с сегодня на столько дней, сколько задано у мойки в панели.</summary>
    public static IReadOnlyList<DateOnly> Days(DateTime now, int daysAhead)
    {
        var today = DateOnly.FromDateTime(now);
        return Enumerable.Range(0, Math.Max(1, daysAhead)).Select(today.AddDays).ToList();
    }

    /// <summary>Закрытые дни мойки (26.11.2026) с причиной: «непогода», «ремонт»… В эти дни с сайта не записаться.</summary>
    public async Task<Dictionary<DateOnly, string>> ClosedAsync(string washKey, IEnumerable<DateOnly> days, CancellationToken ct = default)
    {
        var list = days.ToList();
        if (list.Count == 0)
        {
            return [];
        }
        DateOnly first = list.Min(), last = list.Max();
        return await db.WashClosedDays.Where(d => d.WashKey == washKey && d.Day >= first && d.Day <= last)
            .ToDictionaryAsync(d => d.Day, d => d.Reason, ct);
    }

    public async Task<IReadOnlyList<WashSlot>> ForDayAsync(CarWash wash, WashService service, DateOnly day, DateTime now, CancellationToken ct = default)
    {
        var closed = await db.WashClosedDays.AnyAsync(d => d.WashKey == wash.Key && d.Day == day, ct);
        var from = day.ToDateTime(TimeOnly.MinValue);
        var to = from.AddDays(1);
        var taken = await db.WashBookings
            .Where(b => b.WashKey == wash.Key && b.StartsAt < to && b.StartsAt >= from.AddHours(-12)
                        && (b.Status == WashBookingStatus.New || b.Status == WashBookingStatus.Confirmed || b.Status == WashBookingStatus.Arrived))
            .Select(b => new { b.StartsAt, b.Minutes })
            .ToListAsync(ct);

        var earliest = now.AddHours(wash.LeadHours);
        var slots = new List<WashSlot>();
        var close = day.ToDateTime(wash.Closes);
        for (var start = day.ToDateTime(wash.Opens); start.AddMinutes(service.Minutes) <= close; start = start.AddMinutes(CarWashes.SlotStep))
        {
            var end = start.AddMinutes(service.Minutes);
            var overlapping = taken.Count(b => b.StartsAt < end && b.StartsAt.AddMinutes(b.Minutes) > start);
            slots.Add(new WashSlot(TimeOnly.FromDateTime(start), !closed && start >= earliest && overlapping < wash.Boxes));
        }
        return slots;
    }

    /// <summary>Можно ли записаться на это время: на сетке, в пределах дней записи и свободно.</summary>
    public async Task<bool> IsFreeAsync(CarWash wash, WashService service, DateTime startsAt, DateTime now, CancellationToken ct = default)
    {
        var day = DateOnly.FromDateTime(startsAt);
        if (!Days(now, wash.DaysAhead).Contains(day))
        {
            return false;
        }
        var time = TimeOnly.FromDateTime(startsAt);
        var slots = await ForDayAsync(wash, service, day, now, ct);
        return slots.Any(s => s.Time == time && s.Free);
    }

    /// <summary>
    /// Свободное место (бокс) на время [start; start + minutes) — CRM, 24.11. preferred — какое место хотели
    /// (0 — любое). Возвращает номер места или 0, если все заняты. Запись exceptId не учитывается (перенос).
    /// </summary>
    public async Task<int> FreeBoxAsync(CarWash wash, DateTime start, int minutes, int preferred = 0, int exceptId = 0, CancellationToken ct = default)
    {
        var end = start.AddMinutes(minutes);
        var taken = await db.WashBookings
            .Where(b => b.WashKey == wash.Key && b.Id != exceptId && b.StartsAt < end && b.StartsAt >= start.AddHours(-12)
                        && (b.Status == WashBookingStatus.New || b.Status == WashBookingStatus.Confirmed || b.Status == WashBookingStatus.Arrived))
            .Select(b => new { b.StartsAt, b.Minutes, b.Box })
            .ToListAsync(ct);
        var overlapping = taken.Where(b => b.StartsAt.AddMinutes(b.Minutes) > start).ToList();
        return PickBox(overlapping.Select(b => b.Box).ToList(), wash.Boxes, preferred);
    }

    /// <summary>Выбор места по занятым на это время: записи без места (0) занимают любое из свободных.</summary>
    public static int PickBox(IReadOnlyList<int> busyBoxes, int boxes, int preferred = 0)
    {
        if (busyBoxes.Count >= boxes)
        {
            return 0;
        }
        var used = busyBoxes.Where(b => b > 0).ToHashSet();
        // Записи без места займут какие-то из оставшихся: оставляем им место.
        var unplaced = busyBoxes.Count(b => b <= 0);
        var free = Enumerable.Range(1, boxes).Where(b => !used.Contains(b)).ToList();
        if (free.Count - unplaced <= 0)
        {
            return 0;
        }
        return preferred > 0 && free.Contains(preferred) ? preferred : free[0];
    }
}

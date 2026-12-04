using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using OnlineShop.Web;
using OnlineShop.Web.Data;
using OnlineShop.Web.Infrastructure;
using OnlineShop.Web.Models;
using OnlineShop.Web.Services;
using static OnlineShop.Tests.TestSite;

namespace OnlineShop.Tests;

/// <summary>
/// «Мойка: услуги и цены» (03.12.2026, план, пункт 46): правка в панели сразу видна на сайте.
/// Каждый тест на своём сайте: тесты меняют общие для сайта услуги.
/// </summary>
public class WashSettingsTests
{
    private const string Password = "панель-управления";

    private static async Task<HttpClient> Manager(TempShopFactory site)
    {
        using (var scope = site.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser { UserName = "менеджер-мойки" };
            Assert.True((await users.CreateAsync(user, Password)).Succeeded);
            await users.AddToRoleAsync(user, RoleNames.Manager);
        }
        var client = site.Browser();
        var token = await TokenFrom(client, "/accounts/login");
        await Post(client, "/accounts/login", token, ("Input.UserName", "менеджер-мойки"), ("Input.Password", Password));
        return client;
    }

    private static T Db<T>(TempShopFactory site, Func<ShopDbContext, T> query)
    {
        using var scope = site.Services.CreateScope();
        return query(scope.ServiceProvider.GetRequiredService<ShopDbContext>());
    }

    private static Task<HttpResponseMessage> SaveService(HttpClient client, string token, int? id, string name, string minutes,
        string price, bool active = true) =>
        Post(client, "/admin/wash-settings/service" + (id is null ? "" : $"/{id}"), token,
            ("Input.Name", name), ("Input.Text", "описание"), ("Input.Minutes", minutes), ("Input.PriceFrom", price),
            ("Input.SortOrder", "1"), ("Input.IsActive", active ? "true" : "false"));

    [Fact]
    public async Task Price_change_new_service_and_hidden_service_show_on_site_at_once()
    {
        using var site = new TempShopFactory();
        var client = await Manager(site);
        var token = await TokenFrom(client, "/admin/wash-settings");
        var complex = Db(site, db => db.WashServices.Single(s => s.Key == "complex").Id);
        var express = Db(site, db => db.WashServices.Single(s => s.Key == "express").Id);

        Assert.Equal(HttpStatusCode.Redirect, (await SaveService(client, token, complex, "Комплекс плюс", "75", "7500")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await SaveService(client, token, null, "Мойка двигателя", "45", "")).StatusCode);
        await SaveService(client, token, express, "Экспресс-мойка", "30", "", active: false);

        var page = await Page(site.Browser(), "/wash");
        Assert.Contains("Комплекс плюс", page);
        Assert.Matches(@"от 7(\s|&#xA0;|&nbsp;)500", page);
        Assert.Contains("Мойка двигателя", page);
        Assert.DoesNotContain("Экспресс-мойка", page);

        // Новая услуга получила свой код и следующий номер (в PostgreSQL счётчик номеров сдвинут миграцией).
        var added = Db(site, db => db.WashServices.Single(s => s.Name == "Мойка двигателя"));
        Assert.StartsWith("s-", added.Key);
        Assert.Equal(5, added.Id);
        Assert.Null(added.PriceFrom);

        // Скрытую услугу не записать и подделанным запросом, у свободного времени её тоже нет.
        var guest = site.Browser();
        var day = DateOnly.FromDateTime(WashSlots.Now()).AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        Assert.Equal(HttpStatusCode.BadRequest, (await guest.GetAsync($"/wash/slots?wash=wash-1&service=express&date={day}")).StatusCode);
        var booked = await Post(guest, "/wash", await TokenFrom(guest, "/wash"), ("Form.Wash", "wash-1"), ("Form.Service", "express"),
            ("Form.Date", day), ("Form.Time", "12:00"), ("Form.Name", "Клиент"), ("Form.Phone", "8 701 555 44 33"),
            ("Form.AcceptPrivacy", "true"));
        Assert.Contains("Выберите услугу", await Text(booked));
        Assert.False(Db(site, db => db.WashBookings.Any()));

        // Длительность из базы: новая запись на «Комплекс плюс» занимает 75 минут.
        var ok = await Post(guest, "/wash", await TokenFrom(guest, "/wash"), ("Form.Wash", "wash-1"), ("Form.Service", "complex"),
            ("Form.Date", day), ("Form.Time", "12:00"), ("Form.Name", "Клиент"), ("Form.Phone", "8 701 555 44 33"),
            ("Form.AcceptPrivacy", "true"));
        Assert.Equal(HttpStatusCode.Redirect, ok.StatusCode);
        var booking = Db(site, db => db.WashBookings.Single());
        Assert.Equal((75, "Комплекс плюс"), (booking.Minutes, booking.ServiceName));
    }

    [Fact]
    public async Task Last_service_cannot_be_hidden_and_bad_values_are_refused()
    {
        using var site = new TempShopFactory();
        var client = await Manager(site);
        var token = await TokenFrom(client, "/admin/wash-settings");
        var ids = Db(site, db => db.WashServices.OrderBy(s => s.Id).Select(s => s.Id).ToList());
        foreach (var id in ids.Skip(1))
        {
            await SaveService(client, token, id, "Скрыта " + id, "60", "", active: false);
        }
        var last = await SaveService(client, token, ids[0], "Последняя", "30", "", active: false);
        Assert.Contains("последняя услуга на сайте", await Text(last));
        Assert.True(Db(site, db => db.WashServices.Single(s => s.Id == ids[0]).IsActive));

        Assert.Contains("От 10 до 600 минут", await Text(await SaveService(client, token, ids[0], "Ноль", "0", "")));
        Assert.Contains("Цена от 0 до 10 000 000", await Text(await SaveService(client, token, ids[0], "Минус", "30", "-5")));
        Assert.Equal("Экспресс-мойка", Db(site, db => db.WashServices.Single(s => s.Id == ids[0]).Name));
    }

    private static Task<HttpResponseMessage> SaveWash(HttpClient client, string token, string opens, string closes, string boxes,
        string days = "5", string lead = "2", string late = "15") =>
        Post(client, "/admin/wash-settings?handler=Wash", token,
            ("Wash.Name", "Автомойка Grass"), ("Wash.Address", "11-й микрорайон, 5"), ("Wash.Opens", opens),
            ("Wash.Closes", closes), ("Wash.Boxes", boxes), ("Wash.Phone", "+7 775 700-08-88"), ("Wash.MapUrl", ""),
            ("Wash.DaysAhead", days), ("Wash.LeadHours", lead), ("Wash.LateMinutes", late));

    [Fact]
    public async Task Booking_rules_from_panel_change_days_lead_time_and_late_text()
    {
        using var site = new TempShopFactory();
        var before = Plain(await Page(site.Browser(), "/wash"));
        Assert.Contains("записаться можно на 5 дней вперёд, не позже чем за 2 часа", before);
        Assert.Contains("При опоздании больше чем на 15 минут", before);

        var client = await Manager(site);
        var token = await TokenFrom(client, "/admin/wash-settings");
        Assert.Equal(HttpStatusCode.Redirect, (await SaveWash(client, token, "9:00", "21:00", "4", days: "3", lead: "1", late: "21")).StatusCode);
        var rules = Db(site, db => db.CarWashes.Single());
        Assert.Equal((3, 1, 21), (rules.DaysAhead, rules.LeadHours, rules.LateMinutes));

        var after = Plain(await Page(site.Browser(), "/wash"));
        Assert.Contains("записаться можно на 3 дня вперёд, не позже чем за 1 час", after);
        Assert.Contains("При опоздании больше чем на 21 минуту", after);

        // Дальше трёх дней записаться нельзя, а за час до начала уже можно.
        using (var scope = site.Services.CreateScope())
        {
            var slots = scope.ServiceProvider.GetRequiredService<WashSlots>();
            var catalog = scope.ServiceProvider.GetRequiredService<WashCatalog>();
            var service = catalog.Services[0];
            var now = new DateTime(2026, 12, 7, 8, 0, 0);
            Assert.Equal(3, WashSlots.Days(now, catalog.Main.DaysAhead).Count);
            Assert.False(await slots.IsFreeAsync(catalog.Main, service, now.Date.AddDays(3).AddHours(12), now));
            Assert.True(await slots.IsFreeAsync(catalog.Main, service, now.Date.AddDays(2).AddHours(12), now));
            var today = await slots.ForDayAsync(catalog.Main, service, DateOnly.FromDateTime(now), now);
            Assert.True(today.Single(x => x.Time == new TimeOnly(9, 0)).Free);
        }

        // 0 часов: подпись без «не позже чем за»; неверное число не сохраняется.
        await SaveWash(client, token, "9:00", "21:00", "4", days: "1", lead: "0", late: "15");
        Assert.Contains("записаться можно на 1 день вперёд", Plain(await Page(site.Browser(), "/wash")));
        Assert.Contains("От 1 до 30", await Text(await SaveWash(client, token, "9:00", "21:00", "4", days: "0")));
        Assert.Equal(1, Db(site, db => db.CarWashes.Single().DaysAhead));
    }

    private static string Plain(string text) => text.Replace(' ', ' ');

    [Fact]
    public async Task Wash_hours_and_places_change_but_not_under_future_bookings()
    {
        using var site = new TempShopFactory();
        var client = await Manager(site);
        var token = await TokenFrom(client, "/admin/wash-settings");

        Assert.Contains("закрываться позже", await Text(await SaveWash(client, token, "21:00", "9:00", "4")));
        Assert.Contains("по получасам", await Text(await SaveWash(client, token, "9:15", "21:00", "4")));

        Assert.Equal(HttpStatusCode.Redirect, (await SaveWash(client, token, "8:00", "22:00", "6")).StatusCode);
        var wash = Db(site, db => db.CarWashes.Single());
        Assert.Equal((new TimeOnly(8, 0), new TimeOnly(22, 0), 6, "77757000888"), (wash.Opens, wash.Closes, wash.Boxes, wash.Phone));
        Assert.Contains("11-й микрорайон, 5", await Page(site.Browser(), "/wash"));
        Assert.Contains("\"time\":\"08:00\"", await site.Browser().GetStringAsync(
            $"/wash/slots?wash=wash-1&service=complex&date={DateOnly.FromDateTime(WashSlots.Now()).AddDays(2):yyyy-MM-dd}"));

        // Завтра в 20:30 на шестом месте есть запись: ни закрыть мойку в 20:00, ни оставить 4 места нельзя.
        Db(site, db =>
        {
            db.WashBookings.Add(new WashBooking
            {
                WashKey = "wash-1", WashName = wash.Name, ServiceKey = "express", ServiceName = "Экспресс-мойка", Minutes = 30,
                StartsAt = WashSlots.Now().Date.AddDays(1).AddHours(20).AddMinutes(30), Box = 6,
                Name = "Поздний", Phone = "77015550101", Status = WashBookingStatus.Confirmed, CreatedAt = DateTime.UtcNow,
            });
            return db.SaveChanges();
        });
        var refused = await Text(await SaveWash(client, token, "8:00", "20:00", "4"));
        Assert.Contains("1 предстоящая запись выходит за новые часы", refused);
        Assert.Contains("1 предстоящая запись стоит на месте", refused);
        var kept = Db(site, db => db.CarWashes.Single());
        Assert.Equal((new TimeOnly(22, 0), 6), (kept.Closes, kept.Boxes));
    }
}

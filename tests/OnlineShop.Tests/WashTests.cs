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

/// <summary>Запись на мойку: без регистрации, занятое время закрывается, администратор получает запись в Telegram.</summary>
public class WashTests(TempShopFactory factory) : IClassFixture<TempShopFactory>
{
    private const long WashAdminChat = 7_700_500;
    private static int _counter;

    // Завтра: сегодня часть времени может быть уже в прошлом.
    private static string Tomorrow => DateOnly.FromDateTime(WashSlots.Now()).AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private T Db<T>(Func<ShopDbContext, T> query)
    {
        using var scope = factory.Services.CreateScope();
        return query(scope.ServiceProvider.GetRequiredService<ShopDbContext>());
    }

    private static Task<HttpResponseMessage> Book(HttpClient client, string token, string wash, string time, string name, string date,
        string service = "complex", bool consent = true) =>
        Post(client, "/wash", token, ("Form.Wash", wash), ("Form.Service", service), ("Form.Date", date), ("Form.Time", time),
            ("Form.Name", name), ("Form.Phone", "8 701 555 44 33"), ("Form.Car", "Camry 123ABC"),
            ("Form.AcceptPrivacy", consent ? "true" : "false"));

    // Новый посетитель: своя кука и свой токен формы.
    private async Task<HttpResponseMessage> BookFresh(string wash, string time, string name, string date)
    {
        var client = factory.Browser();
        return await Book(client, await TokenFrom(client, "/wash"), wash, time, name, date);
    }

    [Fact]
    public async Task Page_shows_washes_services_days_and_time()
    {
        var html = await Page(factory.Browser(), "/wash");
        Assert.Contains("Запись на мойку", html);
        foreach (var wash in new[] { CarWashes.FirstWash() }) Assert.Contains(wash.Name, html);
        foreach (var service in CarWashes.FirstServices()) Assert.Contains(service.Name, html);
        Assert.Contains("Сегодня", html);
        Assert.Contains("name=\"Form.Time\"", html);
        // Кнопка в шапке и приглашение на главной.
        var home = await Page(factory.Browser(), "/");
        Assert.Contains("Запись на мойку", home);
        Assert.Contains("Запишитесь на автомойку онлайн", home);
    }

    [Fact]
    public async Task Booking_without_account_takes_the_time_and_goes_to_telegram()
    {
        Db(db =>
        {
            db.TelegramRecipients.Add(new TelegramRecipient { Name = "Мойка", Phone = "77015550001", ChatId = WashAdminChat, CreatedAt = DateTime.UtcNow, LinkedAt = DateTime.UtcNow });
            return db.SaveChanges();
        });
        var wash = CarWashes.FirstWash();
        var name = $"Клиент-{Interlocked.Increment(ref _counter)}";
        var client = factory.Browser();
        var token = await TokenFrom(client, "/wash");

        // Мест четыре: на одно время записываются четверо, пятому время уже не достаётся.
        var first = await Book(client, token, wash.Key, "10:00", name, Tomorrow);
        Assert.True(first.StatusCode == HttpStatusCode.Redirect, (int)first.StatusCode + " " + await first.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Redirect, first.StatusCode);
        var link = first.Headers.Location!.OriginalString;
        Assert.StartsWith("/wash/booking/", link);
        var page = await Page(client, link);
        Assert.Contains("Вы записаны на мойку", page);
        Assert.DoesNotContain("+7 701 555-44-33", page);   // 01.12.2026: номер клиента на странице записи не показываем
        Assert.Contains("администратор вам перезвонит", page);
        Assert.Contains("Комплексная мойка", page);

        Assert.Equal(HttpStatusCode.Redirect, (await BookFresh(wash.Key, "10:30", name + "-2", Tomorrow)).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await BookFresh(wash.Key, "10:00", name + "-3", Tomorrow)).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await BookFresh(wash.Key, "10:00", name + "-4", Tomorrow)).StatusCode);
        var fifth = await BookFresh(wash.Key, "10:00", name + "-5", Tomorrow);
        Assert.Equal(HttpStatusCode.OK, fifth.StatusCode);
        Assert.Contains("Это время уже занято", await Text(fifth));

        // На сетке 10:00 занято (четыре записи пересекаются с 10:00–11:00), 12:00 — свободно.
        var slots = await factory.Browser().GetStringAsync($"/wash/slots?wash={wash.Key}&service=complex&date={Tomorrow}");
        Assert.Contains("\"time\":\"10:00\",\"free\":false", slots);
        Assert.Contains("\"time\":\"12:00\",\"free\":true", slots);

        var message = await factory.Telegram.WaitForMessage(WashAdminChat, m => m.Text.Contains(name) && m.Text.Contains("Новая запись на мойку"));
        Assert.Contains("10:00-11:00", message.Text);
        Assert.Contains("+7 701 555-44-33", message.Text);
        Assert.Contains("Camry 123ABC", message.Text);
        // Под сообщением — кнопки «Подтвердить / Отменить» (CRM, 24.11).
        var bookingId = Db(db => db.WashBookings.Single(b => b.Name == name).Id);
        Assert.Contains($"wash:ok:{bookingId}", message.Markup);
        Assert.Contains($"wash:ask:{bookingId}", message.Markup);
        Assert.Contains($"/admin/wash/{bookingId}", message.Text);

        // Отмена по ссылке освобождает время и сообщает администратору.
        var cancelToken = await TokenFrom(client, link);
        var cancelled = await Post(client, link + "/cancel", cancelToken);
        Assert.Equal(HttpStatusCode.Redirect, cancelled.StatusCode);
        Assert.Equal(WashBookingStatus.Cancelled, Db(db => db.WashBookings.Single(b => b.Name == name).Status));
        // 01.12.2026: страница сразу говорит, что запись отменена клиентом; при повторном открытии без «Вы отменили».
        var afterCancel = await Page(client, link);
        Assert.Contains("Запись отменена", afterCancel);
        Assert.Contains("Вы отменили запись", afterCancel);
        Assert.DoesNotContain("Вы отменили запись", await Page(client, link));
        Assert.Equal(HttpStatusCode.Redirect, (await BookFresh(wash.Key, "10:00", name + "-6", Tomorrow)).StatusCode);
        await factory.Telegram.WaitForMessage(WashAdminChat, m => m.Text.Contains(name) && m.Text.Contains("отменил"));
    }

    [Fact]
    public async Task People_booking_the_same_time_at_once_do_not_take_more_places_than_there_are()
    {
        // Issue #5: десять человек жмут «Записаться» на одно время одновременно. Мест столько, сколько боксов,
        // остальные видят «Это время уже занято», а не лишнюю запись поверх.
        var wash = CarWashes.FirstWash();
        var date = DateOnly.FromDateTime(WashSlots.Now()).AddDays(3).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var name = $"Разом-{Interlocked.Increment(ref _counter)}";
        var visitors = new List<(HttpClient Client, string Token)>();
        for (var i = 0; i < 10; i++)
        {
            var client = factory.Browser();
            visitors.Add((client, await TokenFrom(client, "/wash")));
        }

        var results = await Task.WhenAll(visitors.Select((v, i) => Book(v.Client, v.Token, wash.Key, "12:00", $"{name}-{i}", date)));

        Assert.Equal(wash.Boxes, results.Count(r => r.StatusCode == HttpStatusCode.Redirect));
        Assert.Equal(wash.Boxes, Db(db => db.WashBookings.Count(b => b.Name.StartsWith(name))));
    }

    [Fact]
    public async Task Wrong_time_and_missing_consent_are_rejected()
    {
        var client = factory.Browser();
        var token = await TokenFrom(client, "/wash");
        var wash = CarWashes.FirstWash().Key;
        var name = $"Ошибка-{Interlocked.Increment(ref _counter)}";

        Assert.Contains("уже занято", await Text(await Book(client, token, wash, "06:00", name, Tomorrow)));       // до открытия
        Assert.Contains("уже занято", await Text(await Book(client, token, wash, "10:15", name, Tomorrow)));       // не на сетке
        var past = DateOnly.FromDateTime(WashSlots.Now()).AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        Assert.Contains("уже занято", await Text(await Book(client, token, wash, "12:00", name, past)));           // вчера
        Assert.Contains("Нужно согласие", await Text(await Book(client, token, wash, "12:00", name, Tomorrow, consent: false)));

        // Неверный или пустой день при выбранном времени: подсказка, а не ошибка 500 (страница печатает итог записи).
        foreach (var badDate in new[] { "2026-13-45", "мусор", "" })
        {
            var bad = await Book(client, token, wash, "12:00", name, badDate);
            Assert.Equal(HttpStatusCode.OK, bad.StatusCode);
            Assert.Contains("Выберите время.", await Text(bad));
        }

        // Пустые имя и телефон: страница с подсказками, а не страница ошибки.
        var empty = await Post(client, "/wash", token, ("Form.Wash", wash), ("Form.Service", "complex"), ("Form.Date", Tomorrow),
            ("Form.Time", "12:00"), ("Form.Name", ""), ("Form.Phone", ""), ("Form.AcceptPrivacy", "true"));
        Assert.Equal(HttpStatusCode.OK, empty.StatusCode);
        Assert.Contains("Запись на мойку", await Text(empty));
        Assert.False(Db(db => db.WashBookings.Any(b => b.Name == name)));
    }

    [Fact]
    public async Task Manager_confirms_and_cancels_bookings_in_panel()
    {
        var name = $"Панель-{Interlocked.Increment(ref _counter)}";
        var client = factory.Browser();
        var token = await TokenFrom(client, "/wash");
        await Book(client, token, CarWashes.FirstWash().Key, "15:00", name, Tomorrow, service: "express");
        var id = Db(db => db.WashBookings.Single(b => b.Name == name).Id);

        var manager = await Manager();
        var list = await Page(manager, $"/admin/wash?date={Tomorrow}");
        Assert.Contains(name, list);
        Assert.Contains("Ждёт подтверждения", list);
        // Календарь недели (редизайн 24.11): запись видна блоком в своём дне.
        var week = await Page(manager, "/admin/wash?view=week");
        Assert.Contains(name, week);
        Assert.Contains("wash-block is-new", week);

        var adminToken = await TokenFrom(manager, $"/admin/wash?date={Tomorrow}");
        await Post(manager, $"/admin/wash?handler=Status&id={id}&status=Confirmed", adminToken);
        Assert.Equal(WashBookingStatus.Confirmed, Db(db => db.WashBookings.Single(b => b.Id == id).Status));

        // Покупатель в панель не попадает.
        var guest = await factory.Browser().GetAsync("/admin/wash");
        Assert.Equal(HttpStatusCode.Redirect, guest.StatusCode);
    }

    [Fact]
    public async Task Wash_admin_sees_only_wash_in_panel()
    {
        // 26.11.2026: роль «Администратор мойки» выдаёт менеджер в «Покупатели и доступ».
        var manager = await Manager();
        var login = $"админ-мойки{Interlocked.Increment(ref _counter)}";
        const string password = "панель-мойки-1";
        int id;
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser { UserName = login };
            Assert.True((await users.CreateAsync(user, password)).Succeeded);
            id = user.Id;
        }
        var token = await TokenFrom(manager, "/admin/users");
        await Post(manager, $"/admin/users?handler=SetRole&id={id}", token, ("role", RoleNames.WashAdmin));
        Assert.Contains("администратор мойки", await Page(manager, "/admin/users"));

        var admin = factory.Browser();
        var loginToken = await TokenFrom(admin, "/accounts/login");
        await Post(admin, "/accounts/login", loginToken, ("Input.UserName", login), ("Input.Password", password));

        var wash = await Page(admin, $"/admin/wash?date={Tomorrow}");
        Assert.Contains("Записи на мойку", wash);
        Assert.DoesNotContain("href=\"/admin/products\"", wash);
        Assert.DoesNotContain("Найти заказ", wash);
        Assert.Contains("администратор мойки", wash);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/admin/wash/clients")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/admin/live")).StatusCode);
        Assert.Equal("/admin/wash", (await admin.GetAsync("/admin")).Headers.Location?.OriginalString);
        foreach (var closed in new[] { "/admin/products", "/admin/orders", "/admin/users", "/admin/reports", "/admin/telegram", "/admin/wash-settings", "/admin/wash-settings/service/1" })
        {
            Assert.NotEqual(HttpStatusCode.OK, (await admin.GetAsync(closed)).StatusCode);
        }
        Assert.Contains("href=\"/admin/wash\"", await Page(admin, "/"));

        // Снова покупатель: в панель не пускает.
        await Post(manager, $"/admin/users?handler=SetRole&id={id}", token, ("role", ""));
        var again = factory.Browser();
        loginToken = await TokenFrom(again, "/accounts/login");
        await Post(again, "/accounts/login", loginToken, ("Input.UserName", login), ("Input.Password", password));
        Assert.NotEqual(HttpStatusCode.OK, (await again.GetAsync("/admin/wash")).StatusCode);
    }

    [Fact]
    public async Task Closed_day_takes_no_bookings_and_shows_the_reason()
    {
        // 26.11.2026: «Закрыть запись на день» (непогода, ремонт). Берём день, на который другие тесты не пишут.
        var manager = await Manager();
        var wash = CarWashes.FirstWash();
        var day = DateOnly.FromDateTime(WashSlots.Now()).AddDays(4).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var token = await TokenFrom(manager, $"/admin/wash?date={day}");
        Assert.Contains("Закрыть запись на этот день", await Page(manager, $"/admin/wash?date={day}"));

        await Post(manager, $"/admin/wash?handler=CloseDay&date={day}", token, ("reason", "other"), ("other", "санитарный день"));
        Assert.Contains("Запись с сайта на этот день закрыта: санитарный день", await Page(manager, $"/admin/wash?date={day}"));

        var slots = await factory.Browser().GetStringAsync($"/wash/slots?wash={wash.Key}&service=complex&date={day}");
        Assert.DoesNotContain("\"free\":true", slots);
        var page = await Page(factory.Browser(), $"/wash?date={day}");
        Assert.Contains("data-closed=\"санитарный день\"", page);
        var refused = await BookFresh(wash.Key, "12:00", $"Закрыто-{Interlocked.Increment(ref _counter)}", day);
        Assert.Equal(HttpStatusCode.OK, refused.StatusCode);
        Assert.Contains("мойка не принимает запись: санитарный день", await Text(refused));

        await Post(manager, $"/admin/wash?handler=OpenDay&date={day}", token);
        Assert.Contains("\"free\":true", await factory.Browser().GetStringAsync($"/wash/slots?wash={wash.Key}&service=complex&date={day}"));
    }

    private async Task<HttpClient> Manager()
    {
        var login = $"мойка-менеджер{Interlocked.Increment(ref _counter)}";
        const string password = "панель-управления";
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser { UserName = login };
            Assert.True((await users.CreateAsync(user, password)).Succeeded);
            await users.AddToRoleAsync(user, RoleNames.Manager);
        }
        var client = factory.Browser();
        var token = await TokenFrom(client, "/accounts/login");
        await Post(client, "/accounts/login", token, ("Input.UserName", login), ("Input.Password", password));
        return client;
    }

    [Fact]
    public async Task Booking_is_confirmed_from_telegram_button_by_a_recipient_only()
    {
        var name = $"Кнопка-{Interlocked.Increment(ref _counter)}";
        var client = factory.Browser();
        var token = await TokenFrom(client, "/wash");
        await Book(client, token, CarWashes.FirstWash().Key, "16:00", name, Tomorrow, service: "express");
        var id = Db(db => db.WashBookings.Single(b => b.Name == name).Id);
        Assert.True(Db(db => db.WashBookings.Single(b => b.Id == id).Box) > 0);

        // Чужой чат нажать не может.
        factory.Telegram.Press(9_999_001, $"wash:ok:{id}");
        await Task.Delay(300);
        Assert.Equal(WashBookingStatus.New, Db(db => db.WashBookings.Single(b => b.Id == id).Status));

        factory.Telegram.Press(WashAdminChat, $"wash:ok:{id}");
        await factory.Telegram.WaitForMessage(WashAdminChat, m => m.Text.Contains("Подтверждена") && m.Text.Contains(name));
        var booking = Db(db => db.WashBookings.Single(b => b.Id == id));
        Assert.Equal(WashBookingStatus.Confirmed, booking.Status);
        Assert.Equal("Мойка", booking.ConfirmedBy);
    }

    [Fact]
    public async Task Manager_adds_booking_by_phone_and_edits_price_and_payment()
    {
        var name = $"Звонок-{Interlocked.Increment(ref _counter)}";
        var manager = await Manager();
        var token = await TokenFrom(manager, $"/admin/wash/add?date={Tomorrow}&time=18:00&box=2");
        var added = await Post(manager, "/admin/wash/add", token,
            ("Input.Date", Tomorrow), ("Input.Time", "18:00"), ("Input.Service", "express"), ("Input.Box", "2"),
            ("Input.Name", name), ("Input.Phone", "+7 701 222-33-44"), ("Input.Source", "phone"), ("Input.Price", "4000"));
        Assert.Equal(HttpStatusCode.Redirect, added.StatusCode);
        var booking = Db(db => db.WashBookings.Single(b => b.Name == name));
        Assert.Equal(WashBookingStatus.Confirmed, booking.Status);
        Assert.Equal(2, booking.Box);
        Assert.Equal(4000m, booking.Price);
        Assert.Equal("phone", booking.Source);

        // Второй клиент на то же место и время не встанет.
        var busy = await Post(manager, "/admin/wash/add", token,
            ("Input.Date", Tomorrow), ("Input.Time", "18:00"), ("Input.Service", "express"), ("Input.Box", "2"),
            ("Input.Name", name + "-2"), ("Input.Phone", "+7 701 222-33-45"), ("Input.Source", "phone"));
        Assert.Equal(HttpStatusCode.OK, busy.StatusCode);
        Assert.Contains("Место 2 в это время занято", await Text(busy));

        // Карточка: календарь дня показывает запись, отметка оплаты и статус «Приехал».
        Assert.Contains(name, await Page(manager, $"/admin/wash?date={Tomorrow}"));
        var card = await Page(manager, $"/admin/wash/{booking.Id}");
        Assert.Contains("Визиты по этому номеру", card);
        token = await TokenFrom(manager, $"/admin/wash/{booking.Id}");
        await Post(manager, $"/admin/wash/{booking.Id}", token,
            ("Input.Date", Tomorrow), ("Input.Time", "18:00"), ("Input.Service", "express"), ("Input.Box", "2"),
            ("Input.Name", name), ("Input.Phone", "+7 701 222-33-44"), ("Input.Source", "phone"), ("Input.Price", "4500"),
            ("Input.IsPaid", "true"), ("Input.PaymentMethod", "kaspi"), ("Input.ManagerNote", "постоянный"));
        await Post(manager, $"/admin/wash/{booking.Id}?handler=Status&status=Arrived", token);
        booking = Db(db => db.WashBookings.Single(b => b.Id == booking.Id));
        Assert.Equal(4500m, booking.Price);
        Assert.True(booking.IsPaid);
        Assert.Equal("kaspi", booking.PaymentMethod);
        Assert.Equal(WashBookingStatus.Arrived, booking.Status);
    }

    [Fact]
    public async Task Clients_page_groups_bookings_by_phone_and_report_counts_money()
    {
        var name = $"Клиент-{Interlocked.Increment(ref _counter)}";
        var phone = $"7701{Random.Shared.Next(1_000_000, 9_999_999)}";
        var past = DateOnly.FromDateTime(WashSlots.Now()).AddDays(-3).ToDateTime(new TimeOnly(11, 0));
        Db(db =>
        {
            WashBooking B(DateTime at, WashBookingStatus status, decimal? price, bool paid, string method = "") => new()
            {
                WashKey = CarWashes.FirstWash().Key, WashName = CarWashes.FirstWash().Name, ServiceKey = "complex", ServiceName = "Комплекс",
                Minutes = 60, StartsAt = at, Name = name, Phone = phone, Car = "Kia Rio", Status = status, CreatedAt = DateTime.UtcNow,
                Price = price, IsPaid = paid, PaymentMethod = method, Source = WashSources.WhatsApp,
            };
            db.WashBookings.AddRange(
                B(past, WashBookingStatus.Done, 5000m, true, "kaspi"),
                B(past.AddDays(1), WashBookingStatus.Done, 5000m, true, "cash"),
                B(past.AddDays(2), WashBookingStatus.Done, 6000m, true, "kaspi"),
                B(past.AddDays(-1), WashBookingStatus.NoShow, null, false));
            return db.SaveChanges();
        });
        var manager = await Manager();

        var list = await Page(manager, "/admin/wash/clients?show=regular&q=" + Uri.EscapeDataString(name));
        Assert.Contains(name, list);
        Assert.Contains("постоянный", list);
        Assert.Contains($"/admin/wash/clients/{phone}", list);
        Assert.Contains(name, await Page(manager, "/admin/wash/clients?q=" + phone[^4..]));

        var card = await Page(manager, $"/admin/wash/clients/{phone}");
        Assert.Contains("Постоянный клиент", card);
        Assert.Contains("Не приехал 1 раз", card);
        Assert.Contains("Kia Rio", card);
        Assert.Contains($"/admin/wash/add?name={Uri.EscapeDataString(name)}&phone={phone}", card);

        var again = await Page(manager, $"/admin/wash/add?name={Uri.EscapeDataString(name)}&phone={phone}&car=Kia");
        Assert.Contains($"value=\"{name}\"", again);

        Assert.Equal(HttpStatusCode.NotFound, (await manager.GetAsync("/admin/wash/clients/70000000000")).StatusCode);

        var report = await Page(manager, "/admin/reports?period=30d");
        Assert.Contains("оплачено за мойку", report);
        Assert.Contains("Как платят", report);
        Assert.Contains("WhatsApp", report);
    }
}

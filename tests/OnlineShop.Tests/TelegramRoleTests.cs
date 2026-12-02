using Microsoft.Extensions.Logging.Abstractions;
using OnlineShop.Web.Data;
using OnlineShop.Web.Infrastructure;
using OnlineShop.Web.Models;
using OnlineShop.Web.Services.Telegram;

namespace OnlineShop.Tests;

/// <summary>
/// Один бот на магазин и мойку, роли у номеров (03.12.2026): «Магазин» получает только заказы,
/// «Мойка» только записи на мойку и её кнопки, «Магазин и мойка» получает всё.
/// </summary>
public class TelegramRoleTests : IDisposable
{
    private const long ShopChat = 8_100_001, WashChat = 8_100_002, AllChat = 8_100_003;

    private readonly TestDb _test = new();
    private readonly FakeTelegramApi _api = new();

    public TelegramRoleTests()
    {
        using var db = _test.Create();
        var now = DateTime.UtcNow;
        db.TelegramRecipients.AddRange(
            new TelegramRecipient { Name = "Магазин", Phone = "77010000001", ChatId = ShopChat, Role = TelegramRole.Shop, CreatedAt = now },
            new TelegramRecipient { Name = "Мойка", Phone = "77010000002", ChatId = WashChat, Role = TelegramRole.Wash, CreatedAt = now },
            new TelegramRecipient { Name = "Хозяйка", Phone = "77010000003", ChatId = AllChat, Role = TelegramRole.All, CreatedAt = now });
        db.SaveChanges();
    }

    public void Dispose() => _test.Dispose();

    private TelegramNotifier Notifier(ShopDbContext db) => new(db, _api, NullLogger<TelegramNotifier>.Instance);

    private int NewBooking()
    {
        using var db = _test.Create();
        var booking = new WashBooking
        {
            WashKey = CarWashes.FirstWash().Key, WashName = CarWashes.FirstWash().Name,
            ServiceKey = CarWashes.FirstServices()[0].Key, ServiceName = CarWashes.FirstServices()[0].Name, Minutes = 60,
            StartsAt = DateTime.Today.AddDays(2).AddHours(10), Name = "Клиент мойки", Phone = "77015550101",
            Status = WashBookingStatus.New, CreatedAt = DateTime.UtcNow,
        };
        db.WashBookings.Add(booking);
        db.SaveChanges();
        return booking.Id;
    }

    [Fact]
    public async Task Orders_go_to_shop_and_wash_bookings_go_to_wash_and_superadmin_gets_both()
    {
        int orderId;
        using (var db = _test.Create())
        {
            var order = new Order { User = TestDb.NewUser(), ContactName = "Покупатель", ContactPhone = "+7", City = "Актау", StreetAndDetails = "14 мкр" };
            db.Orders.Add(order);
            db.SaveChanges();
            orderId = order.Id;
        }
        var bookingId = NewBooking();

        using (var db = _test.Create())
        {
            Assert.Equal(2, (await Notifier(db).SendOrderAsync(new OrderAlert(orderId, "https://site.test"), default)).Sent);
            Assert.Equal(2, (await Notifier(db).SendBookingAsync(new OrderAlert(0, "https://site.test", bookingId), default)).Sent);
            // Пробное сообщение из панели уходит всем подключённым.
            Assert.Equal(3, (await Notifier(db).SendAsync(TelegramRole.All, "проба", default)).Sent);
        }

        string Texts(long chat) => string.Join("\n---\n", _api.SentTo(chat).Select(s => s.Text));
        Assert.Contains("Новый заказ", Texts(ShopChat));
        Assert.DoesNotContain("Клиент мойки", Texts(ShopChat));

        Assert.Contains("Клиент мойки", Texts(WashChat));
        Assert.DoesNotContain("Новый заказ", Texts(WashChat));
        // Администратору мойки не уходят адрес и телефон покупателя магазина.
        Assert.DoesNotContain("Покупатель", Texts(WashChat));

        Assert.Contains("Новый заказ", Texts(AllChat));
        Assert.Contains("Клиент мойки", Texts(AllChat));
        Assert.All([ShopChat, WashChat, AllChat], chat => Assert.Contains("проба", Texts(chat)));
    }

    [Fact]
    public async Task Wash_reminders_skip_shop_role()
    {
        var evening = Format.FromLocal(DateTime.Today.AddHours(18).AddMinutes(30));
        using (var db = _test.Create())
        {
            db.WashBookings.Add(new WashBooking
            {
                WashKey = CarWashes.FirstWash().Key, WashName = CarWashes.FirstWash().Name,
                ServiceKey = CarWashes.FirstServices()[0].Key, ServiceName = CarWashes.FirstServices()[0].Name, Minutes = 60,
                StartsAt = DateTime.Today.AddDays(1).AddHours(10), Name = "Завтрашний", Phone = "77015550102",
                Status = WashBookingStatus.Confirmed, CreatedAt = evening.AddDays(-1),
            });
            db.SaveChanges();
        }
        using (var db = _test.Create())
        {
            await new WashReminders(db, Notifier(db)).RunAsync(evening, null, default);
        }

        Assert.Empty(_api.SentTo(ShopChat));
        Assert.Contains("Завтрашний", Assert.Single(_api.SentTo(WashChat)).Text);
        Assert.Contains("Завтрашний", Assert.Single(_api.SentTo(AllChat)).Text);
    }

    private async Task Press(long chat, string data)
    {
        using var db = _test.Create();
        var query = new TelegramCallbackQuery("q", new TelegramUser(chat, null, "Тест"),
            new TelegramMessage(1, new TelegramChat(chat, "private"), null, null, null), data);
        await new WashTelegramActions(db, _api, Notifier(db)).HandleAsync(query, default);
    }

    private WashBookingStatus StatusOf(int id)
    {
        using var db = _test.Create();
        return db.WashBookings.Single(b => b.Id == id).Status;
    }

    [Fact]
    public async Task Only_wash_and_superadmin_may_press_wash_buttons()
    {
        var first = NewBooking();
        var second = NewBooking();

        // Менеджер магазина записей не получает; нажать кнопку из пересланного сообщения он тоже не может.
        await Press(ShopChat, $"wash:ok:{first}");
        Assert.Equal("Эта кнопка только для администраторов мойки.", _api.Answers[^1]);
        Assert.Equal(WashBookingStatus.New, StatusOf(first));

        await Press(WashChat, $"wash:ok:{first}");
        Assert.Equal(WashBookingStatus.Confirmed, StatusOf(first));

        await Press(AllChat, $"wash:cancel:{second}");
        Assert.Equal(WashBookingStatus.Cancelled, StatusOf(second));

        // Итог нажатия видят оба получателя мойки, магазину он не приходит.
        Assert.Contains(_api.SentTo(AllChat), s => s.Text.Contains("Подтверждена"));
        Assert.Contains(_api.SentTo(WashChat), s => s.Text.Contains("Отменена"));
        Assert.Empty(_api.SentTo(ShopChat));
    }

    [Fact]
    public async Task Bot_tells_each_number_what_it_will_receive()
    {
        using (var db = _test.Create())
        {
            var wash = db.TelegramRecipients.Single(r => r.Role == TelegramRole.Wash);
            wash.ChatId = null;
            db.SaveChanges();
        }
        using (var db = _test.Create())
        {
            var update = new TelegramUpdate(1, new TelegramMessage(1, new TelegramChat(WashChat, "private"),
                new TelegramUser(WashChat, null, "Тест"), null, new TelegramContact("+77010000002", WashChat)));
            await new TelegramLinker(db, _api).HandleAsync(update, default);
        }
        var done = Assert.Single(_api.SentTo(WashChat)).Text;
        Assert.StartsWith("Готово, Мойка. Сюда будут приходить записи на мойку", done);
        Assert.DoesNotContain("заказы", done);
    }
}

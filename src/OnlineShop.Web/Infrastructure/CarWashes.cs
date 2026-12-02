using OnlineShop.Web.Models;

namespace OnlineShop.Web.Infrastructure;

/// <summary>
/// Правила записи на мойку: 5 дней вперёд, не позже чем за 2 часа, 15 минут на опоздание (ответы
/// заказчицы 24.11.2026). Сами мойка и услуги с 03.12.2026 лежат в базе и правятся в панели
/// (<see cref="Services.WashCatalog"/>); здесь только то, с чем база заполнилась в первый раз.
/// </summary>
public static class CarWashes
{
    /// <summary>Шаг сетки времени, минуты.</summary>
    public const int SlotStep = 30;

    /// <summary>На сколько дней вперёд можно записаться.</summary>
    public const int DaysAhead = 5;

    /// <summary>Записаться можно не позже, чем за столько минут до начала: администратор должен успеть увидеть запись.</summary>
    public const int MinLeadMinutes = 120;

    /// <summary>Сколько ждём опоздавшего; потом место может занять другой клиент (пишем на странице записи).</summary>
    public const int LateMinutes = 15;

    /// <summary>
    /// Мойка при первом заполнении базы (миграция WashInDatabase). Адрес, часы и телефон из 2ГИС,
    /// 4 места по ответу заказчицы. Дальше меняется только в панели.
    /// </summary>
    public static CarWash FirstWash() => new()
    {
        Id = 1, Key = "wash-1", Name = "Автомойка Grass", Address = "10-й микрорайон, 3/1",
        Opens = new(9, 0), Closes = new(21, 0), Boxes = 4,
        Phone = "77757000888", MapUrl = "https://2gis.kz/aktau/firm/70000001109684189",
    };

    /// <summary>Услуги при первом заполнении базы. Цены условные: настоящий список заказчица пришлёт позже.</summary>
    public static WashService[] FirstServices() =>
    [
        new() { Id = 1, Key = "express", Name = "Экспресс-мойка", Text = "Кузов с пеной, ополаскивание, сушка", Minutes = 30, SortOrder = 1 },
        new() { Id = 2, Key = "complex", Name = "Комплексная мойка", Text = "Кузов, коврики, пылесос и протирка салона", Minutes = 60, SortOrder = 2 },
        new() { Id = 3, Key = "wax", Name = "Мойка с воском", Text = "Комплексная мойка и защитный воск для блеска", Minutes = 90, SortOrder = 3 },
        new() { Id = 4, Key = "interior", Name = "Химчистка салона", Text = "Сиденья, потолок, ковры и пластик", Minutes = 180, SortOrder = 4 },
    ];
}

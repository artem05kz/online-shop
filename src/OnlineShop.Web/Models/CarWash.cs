using System.ComponentModel.DataAnnotations;

namespace OnlineShop.Web.Models;

/// <summary>
/// Автомойка, на которую записываются с сайта (03.12.2026: из кода в базу, правится в панели,
/// раздел «Мойка: услуги и цены»). Вторая мойка GRASS (самообслуживание, круглосуточно) сюда
/// не входит: на неё не записываются.
/// </summary>
public class CarWash
{
    public int Id { get; set; }

    /// <summary>Короткое имя для адреса и записей. Не меняется: по нему старые записи находят мойку.</summary>
    [Required, StringLength(40)]
    public string Key { get; set; } = "";

    [Required, StringLength(100)]
    public string Name { get; set; } = "";

    [Required, StringLength(200)]
    public string Address { get; set; } = "";

    /// <summary>Первая запись не раньше.</summary>
    public TimeOnly Opens { get; set; }

    /// <summary>Машина должна быть готова к закрытию.</summary>
    public TimeOnly Closes { get; set; }

    /// <summary>Сколько машин моют одновременно: столько записей может быть на одно время.</summary>
    public int Boxes { get; set; }

    /// <summary>На сколько дней вперёд можно записаться (05.12.2026: из кода в панель).</summary>
    public int DaysAhead { get; set; } = 5;

    /// <summary>Записаться можно не позже, чем за столько часов до начала: администратор должен успеть увидеть запись.</summary>
    public int LeadHours { get; set; } = 2;

    /// <summary>Сколько ждём опоздавшего, минут; потом место может занять другой клиент (пишем на странице записи).</summary>
    public int LateMinutes { get; set; } = 15;

    /// <summary>Только цифры с кодом страны.</summary>
    [StringLength(20)]
    public string Phone { get; set; } = "";

    [StringLength(500)]
    public string MapUrl { get; set; } = "";
}

/// <summary>
/// Услуга мойки (03.12.2026: из кода в базу). Запись хранит название, длительность и цену на момент
/// записи, поэтому правка услуги старые записи не меняет. Услугу не удаляют, а скрывают с сайта.
/// </summary>
public class WashService
{
    public int Id { get; set; }

    /// <summary>Код услуги в записях и в адресе страницы. Новым услугам даётся сам и не меняется.</summary>
    [Required, StringLength(40)]
    public string Key { get; set; } = "";

    [Required, StringLength(100)]
    public string Name { get; set; } = "";

    [StringLength(300)]
    public string Text { get; set; } = "";

    /// <summary>Сколько времени занимает: на это время место занято.</summary>
    public int Minutes { get; set; }

    /// <summary>Цена «от»; пусто: цену называет администратор.</summary>
    public decimal? PriceFrom { get; set; }

    public int SortOrder { get; set; }

    /// <summary>Скрытую услугу не выбрать на сайте и в новой записи, старые записи с ней остаются.</summary>
    public bool IsActive { get; set; } = true;
}

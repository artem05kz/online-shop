using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OnlineShop.Web.Models;

/// <summary>
/// Что приходит номеру в Telegram (03.12.2026). Бот один на магазин и мойку, поэтому делим
/// по ролям: менеджеру магазина не нужны записи на мойку, администратору мойки не положены
/// заказы с адресами и телефонами покупателей. В базе хранится число; All = 0, чтобы номера,
/// добавленные до ролей, по-прежнему получали всё.
/// </summary>
public enum TelegramRole
{
    All = 0,
    Shop = 1,
    Wash = 2,
}

public static class TelegramRoleInfo
{
    public static readonly TelegramRole[] InPanelOrder = [TelegramRole.Shop, TelegramRole.Wash, TelegramRole.All];

    public static string Text(this TelegramRole role) => role switch
    {
        TelegramRole.Shop => "Магазин",
        TelegramRole.Wash => "Мойка",
        _ => "Магазин и мойка",
    };

    public static string What(this TelegramRole role) => role switch
    {
        TelegramRole.Shop => "новые заказы магазина",
        TelegramRole.Wash => "записи на мойку, напоминания и кнопки «Подтвердить / Отменить»",
        _ => "новые заказы магазина и записи на мойку с кнопками",
    };

    public static bool GetsOrders(this TelegramRole role) => role != TelegramRole.Wash;

    public static bool GetsWash(this TelegramRole role) => role != TelegramRole.Shop;
}

/// <summary>
/// Номер из списка получателей уведомлений. Telegram не даёт боту писать человеку
/// по номеру телефона, поэтому номер становится чатом только после того, как человек сам
/// написал боту и отправил свой контакт кнопкой: тогда здесь появляется ChatId.
/// </summary>
public class TelegramRecipient
{
    public int Id { get; set; }

    [Display(Name = "Кто это")]
    [StringLength(100)]
    public string Name { get; set; } = "";

    // Только цифры с кодом страны (77011234567): так номер из панели сравнивается
    // с номером из Telegram, как бы его ни написали.
    [Display(Name = "Телефон")]
    [Required, StringLength(20)]
    public string Phone { get; set; } = "";

    public long? ChatId { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? LinkedAt { get; set; }

    [Display(Name = "Что получает")]
    public TelegramRole Role { get; set; }

    [NotMapped]
    public bool IsLinked => ChatId is not null;
}

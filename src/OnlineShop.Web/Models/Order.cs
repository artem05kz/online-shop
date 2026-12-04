using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OnlineShop.Web.Models;

public enum OrderStatus
{
    New,
    Confirmed,
    Delivering,
    Completed,
    Canceled,
}

public static class OrderStatusInfo
{
    // Коды совпадают с Django-версией: они хранятся в базе и попадают в CSS-классы status-new и т. п.
    public static string ToCode(this OrderStatus status) => status switch
    {
        OrderStatus.Confirmed => "confirmed",
        OrderStatus.Delivering => "delivering",
        OrderStatus.Completed => "completed",
        OrderStatus.Canceled => "canceled",
        _ => "new",
    };

    public static OrderStatus FromCode(string code) => code switch
    {
        "confirmed" => OrderStatus.Confirmed,
        "delivering" => OrderStatus.Delivering,
        "completed" => OrderStatus.Completed,
        "canceled" => OrderStatus.Canceled,
        _ => OrderStatus.New,
    };

    public static string Label(this OrderStatus status) => status switch
    {
        OrderStatus.Confirmed => "Подтверждён",
        OrderStatus.Delivering => "Доставляется",
        OrderStatus.Completed => "Выполнен",
        OrderStatus.Canceled => "Отменён",
        _ => "Новый",
    };
}

/// <summary>Шаг полоски статуса заказа в истории заказов покупателя.</summary>
public record OrderProgressStep(string Label, bool IsDone, bool IsCurrent);

public class Order
{
    // Путь заказа для полоски статуса. Отмена в него не входит: у отменённого заказа полоски нет.
    public static readonly IReadOnlyList<OrderStatus> StatusFlow =
        [OrderStatus.New, OrderStatus.Confirmed, OrderStatus.Delivering, OrderStatus.Completed];

    /// <summary>
    /// Первый номер заказа (02.12.2026): «Заказ №3» выдаёт, что магазин только открылся. Счётчик поднимает
    /// миграция OrderNumbersFrom1001, перенос базы в PostgreSQL (DatabaseCopier) его не опускает.
    /// </summary>
    public const int FirstNumber = 1001;

    public int Id { get; set; }

    // Покупатель, если он оформлял заказ, войдя в аккаунт. У заказа без регистрации его нет.
    [Display(Name = "Покупатель")]
    public int? UserId { get; set; }
    public ApplicationUser? User { get; set; }

    /// <summary>
    /// Секретная метка для ссылки на заказ без входа (/orders/view/метка). Её знает только тот, кто
    /// оформил заказ: метку нельзя подобрать, в отличие от номера заказа.
    /// </summary>
    [StringLength(32)]
    public string AccessToken { get; set; } = NewAccessToken();

    public static string NewAccessToken() => Guid.NewGuid().ToString("N");

    [NotMapped]
    public bool IsGuest => UserId is null;

    [Display(Name = "Статус")]
    public OrderStatus Status { get; set; } = OrderStatus.New;

    // Данные доставки копируются в заказ на момент оформления, чтобы последующая правка
    // адресной книги покупателя не переписывала историю.

    [Display(Name = "Имя получателя")]
    [Required, StringLength(200)]
    public string ContactName { get; set; } = "";

    [Display(Name = "Телефон")]
    [Required, StringLength(30)]
    public string ContactPhone { get; set; } = "";

    [Display(Name = "Город")]
    [Required, StringLength(100)]
    public string City { get; set; } = "";

    [Display(Name = "Адрес доставки")]
    [Required, StringLength(300)]
    public string StreetAndDetails { get; set; } = "";

    [Display(Name = "Комментарий")]
    public string Comment { get; set; } = "";

    // Самовывоз: покупатель забирает заказ в магазине. Адрес магазина копируется в City и
    // StreetAndDetails, как адрес доставки, поэтому заказ читается так же, даже если точку потом удалят.
    [Display(Name = "Самовывоз")]
    public bool IsPickup { get; set; }

    public int? PickupStoreId { get; set; }
    public Store? PickupStore { get; set; }

    /// <summary>
    /// Доставка, записанная при оформлении (26.11.2026, issue #3): по Актау 500 ₸ или 0 (от 7 000 ₸),
    /// самовывоз 0. Пусто: доставка по области (сумму называет менеджер) или заказ оформлен до этой правки.
    /// </summary>
    public decimal? DeliveryFee { get; set; }

    /// <summary>Способ оплаты, выбранный при оформлении (28.11.2026). Пусто у заказов, оформленных раньше.</summary>
    [Display(Name = "Оплата")]
    public PaymentMethod? PaymentMethod { get; set; }

    [Display(Name = "Дата создания")]
    public DateTime CreatedAt { get; set; }

    [Display(Name = "Дата изменения")]
    public DateTime UpdatedAt { get; set; }

    public List<OrderItem> Items { get; set; } = [];

    [NotMapped]
    public decimal Total => Items.Sum(i => i.Subtotal);

    [NotMapped]
    public int TotalQuantity => Items.Sum(i => i.Quantity);

    /// <summary>
    /// Сколько стоит доставка этого заказа: самовывоз 0, записанная сумма, а у старых заказов по Актау
    /// по старому правилу (DeliveryPrices.OldCityFee). Пусто: по области, сумму назовёт менеджер.
    /// </summary>
    [NotMapped]
    public decimal? DeliveryCost => IsPickup ? 0m
        : DeliveryFee ?? (Infrastructure.DeliveryPrices.IsCity(City) ? Infrastructure.DeliveryPrices.OldCityFee(Total) : null);

    /// <summary>К оплате: товары и известная доставка. Одна сумма для сайта, панели, Telegram, письма и печати.</summary>
    [NotMapped]
    public decimal ToPay => Total + (DeliveryCost ?? 0m);

    [NotMapped]
    public bool IsCanceled => Status == OrderStatus.Canceled;

    /// <summary>
    /// Статус так, как его понимает покупатель: для самовывоза «Доставляется» значит, что заказ собран
    /// и ждёт в магазине.
    /// </summary>
    public string StatusText(OrderStatus status) =>
        IsPickup && status == OrderStatus.Delivering ? "Готов к выдаче" : status.Label();

    [NotMapped]
    public IReadOnlyList<OrderProgressStep> ProgressSteps
    {
        get
        {
            if (IsCanceled)
            {
                return [];
            }
            var currentIndex = Math.Max(0, StatusFlow.ToList().IndexOf(Status));
            return StatusFlow
                .Select((status, i) => new OrderProgressStep(StatusText(status), i < currentIndex, i == currentIndex))
                .ToList();
        }
    }

    public override string ToString() => $"Заказ №{Id} ({Status.Label()})";
}

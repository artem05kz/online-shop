using System.ComponentModel.DataAnnotations;
using OnlineShop.Web.Models;
using OnlineShop.Web.Services;

namespace OnlineShop.Web.ViewModels;

/// <summary>
/// Поля формы оформления заказа. Сохранённый адрес только подставляет значения в поля скриптом,
/// а в заказ записывается то, что в полях в итоге оказалось: так можно поправить адрес на один раз.
/// </summary>
public class CheckoutForm
{
    private const string Required = "Обязательное поле.";
    private const string TooLong = "Не длиннее {1} символов.";

    [Display(Name = "Выбрать сохранённый адрес")]
    public int? SavedAddressId { get; set; }

    [Display(Name = "Имя получателя")]
    [Required(ErrorMessage = Required), StringLength(200, ErrorMessage = TooLong)]
    public string ContactName { get; set; } = "";

    [Display(Name = "Телефон")]
    [Required(ErrorMessage = Required), StringLength(30, ErrorMessage = TooLong)]
    public string ContactPhone { get; set; } = "";

    // Город и адрес обязательны только для доставки, это проверяет CheckoutController.
    [Display(Name = "Город")]
    [StringLength(100, ErrorMessage = TooLong)]
    public string? City { get; set; }

    [Display(Name = "Адрес доставки")]
    [StringLength(300, ErrorMessage = TooLong)]
    public string? StreetAndDetails { get; set; }

    /// <summary>Забрать в магазине вместо доставки.</summary>
    public bool IsPickup { get; set; }

    [Display(Name = "Магазин")]
    public int? PickupStoreId { get; set; }

    /// <summary>Способ оплаты (28.11.2026): наличными, картой при получении или по счёту Kaspi.</summary>
    [Display(Name = "Оплата")]
    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.Cash;

    [Display(Name = "Комментарий к заказу")]
    public string? Comment { get; set; }

    public bool AcceptPrivacy { get; set; }

    public static string AddressLine(Address address) =>
        string.Join(", ", new[] { address.StreetLine, address.DetailsLine }.Where(p => p.Length > 0));
}

public class CheckoutViewModel
{
    public required CheckoutForm Form { get; init; }
    public required CartContents Cart { get; init; }
    public required IReadOnlyList<Address> Addresses { get; init; }

    /// <summary>Откуда можно забрать заказ: магазины и пункты самовывоза, без складов.</summary>
    public IReadOnlyList<Store> PickupStores { get; init; } = [];

    /// <summary>Покупатель ещё не давал согласия на обработку данных: показать галочку.</summary>
    public bool NeedsConsent { get; init; }
}

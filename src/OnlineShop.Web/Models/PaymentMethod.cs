namespace OnlineShop.Web.Models;

/// <summary>
/// Как покупатель хочет оплатить заказ (28.11.2026, выбирает при оформлении). Сайт деньги не принимает:
/// это пожелание для менеджера. По счёту Kaspi менеджер выставляет счёт сам, поэтому в Telegram это видно сразу.
/// </summary>
public enum PaymentMethod
{
    Cash = 0,
    Card = 1,
    KaspiInvoice = 2,
}

public static class PaymentMethodText
{
    /// <summary>Коротко, для заказа, письма, Telegram и печати.</summary>
    public static string Label(this PaymentMethod method) => method switch
    {
        PaymentMethod.Card => "Картой при получении",
        PaymentMethod.KaspiInvoice => "Переводом по счёту Kaspi",
        _ => "Наличными при получении",
    };

    /// <summary>Пояснение под вариантом на странице оформления.</summary>
    public static string Hint(this PaymentMethod method) => method switch
    {
        PaymentMethod.Card => "Банковской картой курьеру",
        PaymentMethod.KaspiInvoice => "Менеджер выставит счёт в Kaspi",
        _ => "Наличными курьеру",
    };

    /// <summary>Текст для заказов, оформленных до выбора оплаты (поле пустое).</summary>
    public const string Unknown = "Наличными или картой при получении, или по счёту Kaspi";

    public static string LabelOrUnknown(this PaymentMethod? method) => method?.Label() ?? Unknown;
}

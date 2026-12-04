namespace OnlineShop.Web.Infrastructure;

/// <summary>Склонение слов после чисел: 1 товар, 2 товара, 5 товаров.</summary>
public static class Plural
{
    public static string Choose(int n, string one, string few, string many)
    {
        var lastTwo = Math.Abs(n) % 100;
        var last = lastTwo % 10;
        if (lastTwo is >= 11 and <= 14)
        {
            return Texts.Tr(many);
        }
        // На казахском у слова после числа одна форма («5 тауар»): все три русские формы в словаре переводятся одинаково.
        return Texts.Tr(last switch
        {
            1 => one,
            >= 2 and <= 4 => few,
            _ => many,
        });
    }

    public static string Products(int n) => Choose(n, "товар", "товара", "товаров");

    /// <summary>«5 дней», «1 день» (на казахском «5 күн»): правила записи на мойку из панели.</summary>
    public static string Days(int n) => $"{n} {Choose(n, "день", "дня", "дней")}";

    /// <summary>«2 часа», «1 час», «5 часов» (на казахском «2 сағат»).</summary>
    public static string Hours(int n) => $"{n} {Choose(n, "час", "часа", "часов")}";

    /// <summary>«15 минут», «1 минуту», «2 минуты»: после «больше чем на» (на казахском «15 минут»).</summary>
    public static string MinutesAfterOn(int n) => $"{n} {Choose(n, "минуту", "минуты", "минут")}";
}

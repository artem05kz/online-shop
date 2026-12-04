using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.Localization;

namespace OnlineShop.Web.Infrastructure;

/// <summary>
/// Казахский язык витрины (04.12.2026). Тексты сайта пишутся по-русски как раньше и оборачиваются в Tr("…"):
/// русская фраза сама служит ключом, перевод берётся из Resources/kk.json. Нет перевода — остаётся русский текст,
/// поэтому недописанный перевод ничего не ломает. Панель управления всегда на русском (<see cref="AdminRussian"/>).
/// Названия и описания товаров из 1С не переводим (решение дизайнера 04.12).
/// </summary>
public static class Texts
{
    public static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");
    public static readonly CultureInfo Kazakh = CultureInfo.GetCultureInfo("kk-KZ");

    private static readonly FrozenDictionary<string, string> Kk = Load();

    /// <summary>Фразы, которые показывались на казахском без перевода (смотреть на /lang/missing при разработке).</summary>
    internal static readonly ConcurrentDictionary<string, byte> Missing = new();

    public static bool IsKazakh => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "kk";

    /// <summary>Код языка для &lt;html lang&gt;: ru или kk.</summary>
    public static string Code => IsKazakh ? "kk" : "ru";

    public static string Tr(string ru)
    {
        if (!IsKazakh || string.IsNullOrEmpty(ru))
        {
            return ru;
        }
        if (Kk.TryGetValue(ru, out var kk))
        {
            return kk;
        }
        Missing.TryAdd(ru, 0);
        return ru;
    }

    /// <summary>Фраза с подстановками: Tr("Найдено {0}", n). В переводе те же {0}, {1}, порядок может быть другим.</summary>
    public static string Tr(string ru, params object?[] args) => string.Format(Russian, Tr(ru), args);

    /// <summary>
    /// Часы работы из панели («Пн-Пт 9:00-16:00, Сб-Вс выходной») по-казахски: дни недели и слова заменяются,
    /// цифры остаются. Менеджер пишет часы как угодно, поэтому не словарь целых строк, а замена слов.
    /// </summary>
    public static string Hours(string? text)
    {
        if (string.IsNullOrEmpty(text) || !IsKazakh)
        {
            return text ?? "";
        }
        foreach (var (ru, kk) in HoursWords)
        {
            text = System.Text.RegularExpressions.Regex.Replace(text, $@"(?<![\p{{L}}]){ru}(?![\p{{L}}])", m => char.IsUpper(m.Value[0]) ? char.ToUpper(kk[0]) + kk[1..] : kk,
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        }
        return text;
    }

    private static readonly (string Ru, string Kk)[] HoursWords =
    [
        ("без выходных", "демалыссыз"), ("ежедневно", "күн сайын"), ("выходной", "демалыс"), ("выходные", "демалыс"),
        ("обед", "түскі үзіліс"), ("круглосуточно", "тәулік бойы"),
        ("пн", "Дс"), ("вт", "Сс"), ("ср", "Ср"), ("чт", "Бс"), ("пт", "Жм"), ("сб", "Сн"), ("вс", "Жс"),
    ];

    /// <summary>Цена «от»: по-русски «от 5 000 ₸», по-казахски «5 000 ₸ бастап».</summary>
    public static string From(string money) => Tr("от {0}", money);

    /// <summary>Фразы, которые пишут скрипты страницы (favorites.js, search_suggest.js и др.): им нужен перевод в браузере.</summary>
    private static readonly string[] JsKeys =
    [
        "Убрать из избранного", "В избранное", "В избранном", "Да", "Отмена", "Показать пароль", "Скрыть пароль",
        "Включить смену слайдов", "Остановить смену слайдов",
        "Ничего не нашлось. Нажмите Enter, чтобы искать по описанию и артикулу.", ", нет в наличии", "Все результаты по «{0}»",
        "Ссылка скопирована", "Скопируйте адрес страницы", "Скопировать ссылку", "выберите время",
        "В этот день мойка не работает: {0}. Выберите другой день.",
        "Чтобы приблизить карту, зажмите Ctrl и крутите колесо или нажмите +",
        "Точка выбрана. Адрес не определился, впишите улицу вручную.", "Точка выбрана.", "Определяем адрес...",
        "Метка сохранена. Нажмите на другое место, чтобы её передвинуть.", "Нажмите на карту, чтобы поставить метку.",
        "Карта не загрузилась. Заполните адрес вручную, это тоже работает.",
        "Метка сохранена. Можно передвинуть её или нажать на другое место.",
        "бесплатно", "Отметьте согласие на обработку данных, без него мы не можем принять заказ.",
    ];

    /// <summary>Перевод фраз для скриптов (только на казахском): JSON для window.KK в _Layout.</summary>
    public static string JsDictionary() => JsonSerializer.Serialize(
        JsKeys.Where(Kk.ContainsKey).ToDictionary(k => k, k => Kk[k]));

    internal static int Count => Kk.Count;

    private static FrozenDictionary<string, string> Load()
    {
        using var stream = typeof(Texts).Assembly.GetManifestResourceStream("OnlineShop.Web.Resources.kk.json")
            ?? throw new InvalidOperationException("Нет файла перевода Resources/kk.json");
        var map = JsonSerializer.Deserialize<Dictionary<string, string>>(stream) ?? [];
        return map.Where(x => !string.IsNullOrWhiteSpace(x.Value)).ToFrozenDictionary();
    }
}

/// <summary>Панель (/admin) всегда на русском, даже если покупатель-менеджер включил казахский на витрине.</summary>
public sealed class AdminRussian : RequestCultureProvider
{
    public override Task<ProviderCultureResult?> DetermineProviderCultureResult(HttpContext httpContext) =>
        Task.FromResult(httpContext.Request.Path.StartsWithSegments("/admin")
            ? new ProviderCultureResult("ru-RU")
            : null);
}

/// <summary>
/// Тот же словарь для сообщений проверки форм ([Required(ErrorMessage = "…")]): MVC переводит их сам.
/// </summary>
public sealed class TextLocalizer : IStringLocalizer, IStringLocalizerFactory
{
    public static readonly TextLocalizer Instance = new();

    public LocalizedString this[string name] => new(name, Texts.Tr(name));

    public LocalizedString this[string name, params object[] arguments] => new(name, Texts.Tr(name, arguments));

    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];

    public IStringLocalizer Create(Type resourceSource) => this;

    public IStringLocalizer Create(string baseName, string location) => this;
}

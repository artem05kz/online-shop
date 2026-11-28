using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace OnlineShop.Web.Infrastructure;

/// <summary>
/// Ограничение частоты отправки форм с одного адреса.
/// 1) Вход, регистрация и коды из письма: без ограничения пароль менеджера можно подбирать без остановки,
///    а аккаунты регистрировать роботом тысячами. Блокировку самого аккаунта делает Identity (Lockout в Program.cs).
/// 2) Заказ без входа и запись на мойку (26.11.2026, issue #2): мягче, 5 в минуту и 30 в час. Иначе скрипт
///    займёт всё расписание мойки, засыплет администраторов сообщениями в Telegram, а фальшивые заказы
///    зарезервируют остатки, и каталог станет «нет в наличии».
/// Лишняя отправка получает 429 и страницу «Слишком много попыток».
/// </summary>
public static class LoginThrottle
{
    public const string ConfigKey = "Security:AuthAttemptsPerMinute";
    public const int DefaultPerMinute = 10;

    public const string OrdersPerMinuteKey = "Security:OrdersPerMinute";
    public const string OrdersPerHourKey = "Security:OrdersPerHour";
    public const int DefaultOrdersPerMinute = 5;
    public const int DefaultOrdersPerHour = 30;

    // Вход, регистрация и всё, где вводят или запрашивают код из письма.
    private static readonly string[] GuardedPaths =
        ["/accounts/login", "/accounts/register", "/accounts/email", "/accounts/forgot-password", "/accounts/reset-password"];

    // Оформление заказа и запись на мойку. Только сами адреса форм: отмена записи по ссылке и другие страницы не считаются.
    private static readonly string[] OrderPaths = ["/orders/checkout", "/wash"];

    public static IServiceCollection AddLoginThrottle(this IServiceCollection services, IConfiguration configuration)
    {
        var perMinute = configuration.GetValue(ConfigKey, DefaultPerMinute);
        var ordersPerMinute = configuration.GetValue(OrdersPerMinuteKey, DefaultOrdersPerMinute);
        var ordersPerHour = configuration.GetValue(OrdersPerHourKey, DefaultOrdersPerHour);

        // За Caddy адрес покупателя приходит в заголовке, его подставляет ForwardedHeaders.
        static string Ip(HttpContext context) => context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        static bool Posted(HttpContext context, string[] paths, bool exact) =>
            HttpMethods.IsPost(context.Request.Method)
            && paths.Any(p => exact
                ? string.Equals(context.Request.Path.Value?.TrimEnd('/'), p, StringComparison.OrdinalIgnoreCase)
                : context.Request.Path.StartsWithSegments(p, StringComparison.OrdinalIgnoreCase));

        PartitionedRateLimiter<HttpContext> Window(string name, string[] paths, bool exact, int limit, TimeSpan window) =>
            PartitionedRateLimiter.Create<HttpContext, string>(context =>
                // Считаем только отправку форм: открывать страницы можно сколько угодно.
                !Posted(context, paths, exact)
                    ? RateLimitPartition.GetNoLimiter("free")
                    : RateLimitPartition.GetFixedWindowLimiter($"{name}:{Ip(context)}", _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = limit,
                        Window = window,
                        QueueLimit = 0,
                    }));

        return services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.CreateChained(
                Window("auth", GuardedPaths, exact: false, perMinute, TimeSpan.FromMinutes(1)),
                Window("orders-minute", OrderPaths, exact: true, ordersPerMinute, TimeSpan.FromMinutes(1)),
                Window("orders-hour", OrderPaths, exact: true, ordersPerHour, TimeSpan.FromHours(1)));
        });
    }
}

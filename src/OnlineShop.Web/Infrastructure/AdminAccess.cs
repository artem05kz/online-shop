using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using OnlineShop.Web.Models;

namespace OnlineShop.Web.Infrastructure;

/// <summary>
/// Кто что видит в панели (26.11.2026). Менеджер видит всё. Администратор мойки видит только раздел
/// «Записи на мойку» (/admin/wash, клиенты, записи) и автообновление панели. Главная панели
/// пускает его, чтобы сразу перевести на мойку; остальные разделы отвечают «Нет доступа».
/// </summary>
public static class AdminAccess
{
    private static readonly string[] WashPaths = ["/admin/wash", "/admin/live"];

    public static bool IsManager(ClaimsPrincipal user) => user.IsInRole(RoleNames.Manager);

    public static bool IsWashAdmin(ClaimsPrincipal user) => !IsManager(user) && user.IsInRole(RoleNames.WashAdmin);

    /// <summary>Есть ли у человека вход в панель вообще (ссылка «Панель» на сайте).</summary>
    public static bool HasPanel(ClaimsPrincipal user) => IsManager(user) || user.IsInRole(RoleNames.WashAdmin);

    /// <summary>Адрес, куда человек попадает, нажав «Панель».</summary>
    public static string Home(ClaimsPrincipal user) => IsManager(user) ? "/admin" : "/admin/wash";

    public static bool WashAdminMayOpen(PathString path)
    {
        var value = path.Value?.TrimEnd('/') ?? "";
        return string.Equals(value, "/admin", StringComparison.OrdinalIgnoreCase)
            || WashPaths.Any(p => path.StartsWithSegments(p, StringComparison.OrdinalIgnoreCase));
    }

    public static void AddAdminPolicy(this AuthorizationOptions options) =>
        options.AddPolicy(RoleNames.AdminPolicy, policy => policy.RequireAssertion(context =>
            IsManager(context.User)
            || (context.User.IsInRole(RoleNames.WashAdmin)
                && context.Resource is HttpContext http && WashAdminMayOpen(http.Request.Path))));
}

using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using OnlineShop.Web.Infrastructure;

namespace OnlineShop.Web.Controllers;

/// <summary>
/// Переключатель «РУС / ҚАЗ» в шапке витрины: запоминает язык в куке на год и возвращает на ту же страницу.
/// Язык помнит браузер, адреса страниц одинаковые на обоих языках.
/// </summary>
public class LangController(IWebHostEnvironment env) : Controller
{
    [HttpGet("/lang/{code:regex(^(ru|kk)$)}")]
    public IActionResult Set(string code, string? back)
    {
        var culture = code == "kk" ? Texts.Kazakh : Texts.Russian;
        Response.Cookies.Append(
            CookieRequestCultureProvider.DefaultCookieName,
            CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(culture)),
            new CookieOptions
            {
                MaxAge = TimeSpan.FromDays(365),
                IsEssential = true,
                SameSite = SameSiteMode.Lax,
                Secure = Request.IsHttps,
                HttpOnly = true,
            });
        // Только адреса этого сайта: ссылка /lang/kk?back=https://чужой-сайт никуда не уведёт.
        return LocalRedirect(Url.IsLocalUrl(back) ? back : "/");
    }

    /// <summary>При разработке: какие фразы показывались на казахском без перевода.</summary>
    [HttpGet("/lang/missing")]
    public IActionResult Missing() => env.IsDevelopment()
        ? Content(string.Join("\n", Texts.Missing.Keys.Order()), "text/plain; charset=utf-8")
        : NotFound();
}

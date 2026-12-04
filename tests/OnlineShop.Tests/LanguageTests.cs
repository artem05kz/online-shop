using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using OnlineShop.Web.Infrastructure;
using OnlineShop.Web.Models;
using static OnlineShop.Tests.TestSite;

namespace OnlineShop.Tests;

/// <summary>Казахский язык витрины (04.12.2026): переключатель РУС / ҚАЗ, словарь Resources/kk.json.</summary>
public class LanguageTests(TempShopFactory factory) : IClassFixture<TempShopFactory>
{
    private const string KazakhCookie = ".AspNetCore.Culture=c%3Dkk-KZ%7Cuic%3Dkk-KZ";

    private HttpClient Kazakh()
    {
        var client = factory.Browser();
        client.DefaultRequestHeaders.Add("Cookie", KazakhCookie);
        return client;
    }

    [Fact]
    public async Task Storefront_is_russian_until_visitor_picks_kazakh()
    {
        var russian = await Page(factory.Browser(), "/");
        Assert.Contains("<html lang=\"ru\">", russian);
        Assert.Contains("Корзина", russian);
        Assert.Contains("href=\"/lang/kk?back=%2F\"", russian);

        var kazakh = await Page(Kazakh(), "/");
        Assert.Contains("<html lang=\"kk\">", kazakh);
        Assert.Contains("Себет", kazakh);
        Assert.Contains("Тұрмыстық және автохимия", kazakh);
        Assert.DoesNotContain(">Корзина<", kazakh);
    }

    [Fact]
    public async Task Switch_remembers_language_and_returns_to_the_same_page()
    {
        var response = await factory.Browser().GetAsync("/lang/kk?back=%2Faddresses%3Fx%3D1");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/addresses?x=1", response.Headers.Location?.OriginalString);
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith(KazakhCookie, cookie);
        Assert.Contains("max-age=31536000", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("https://example.com/")]
    [InlineData("//example.com/")]
    [InlineData(null)]
    public async Task Switch_never_leads_to_another_site(string? back)
    {
        var url = "/lang/ru" + (back is null ? "" : "?back=" + Uri.EscapeDataString(back));
        var response = await factory.Browser().GetAsync(url);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Panel_stays_russian_for_manager_with_kazakh_storefront()
    {
        const string password = "панель-управления";
        var login = "менеджер-язык";
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser { UserName = login };
            Assert.True((await users.CreateAsync(user, password)).Succeeded);
            await users.AddToRoleAsync(user, RoleNames.Manager);
        }
        var client = Kazakh();
        var token = await TokenFrom(client, "/accounts/login");
        var signIn = await Post(client, "/accounts/login", token, ("Input.UserName", login), ("Input.Password", password));
        Assert.Equal(HttpStatusCode.Redirect, signIn.StatusCode);

        var panel = await Page(client, "/admin/orders");
        Assert.DoesNotContain("Себет", panel);
        Assert.DoesNotContain("<html lang=\"kk\">", panel);
    }

    [Fact]
    public void Dictionary_has_no_duplicates_and_keeps_placeholders()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "../../../../../src/OnlineShop.Web/Resources/kk.json");
        var keys = new HashSet<string>();
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        foreach (var item in doc.RootElement.EnumerateObject())
        {
            Assert.True(keys.Add(item.Name), $"Фраза два раза: {item.Name}");
            var kk = item.Value.GetString() ?? "";
            if (kk.Length == 0)
            {
                continue;
            }
            // {0}, {1} в переводе те же, что в русской фразе: иначе подстановка упадёт или потеряет число.
            Assert.Equal(Holes(item.Name), Holes(kk));
            // Правило текстов сайта: без длинных тире и многоточия.
            Assert.DoesNotMatch("[—–…]", kk);
        }
        Assert.True(keys.Count > 100);
    }

    [Fact]
    public void Missing_translation_falls_back_to_russian()
    {
        var saved = System.Globalization.CultureInfo.CurrentUICulture;
        try
        {
            System.Globalization.CultureInfo.CurrentUICulture = Texts.Kazakh;
            Assert.Equal("Себет", Texts.Tr("Корзина"));
            Assert.Equal("Фразы нет в словаре {0}", Texts.Tr("Фразы нет в словаре {0}"));
            Assert.Equal("Фразы нет в словаре 5", Texts.Tr("Фразы нет в словаре {0}", 5));
            Assert.Equal("Күн сайын 11:00-18:00", Texts.Hours("Ежедневно 11:00-18:00"));
            Assert.Equal("Дс-Жм 9:00-16:00, Сн-Жс демалыс", Texts.Hours("Пн-Пт 9:00-16:00, Сб-Вс выходной"));
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentUICulture = saved;
        }
    }

    private static string Holes(string text) =>
        string.Join(",", Regex.Matches(text, @"\{\d+\}").Select(m => m.Value).Order());
}

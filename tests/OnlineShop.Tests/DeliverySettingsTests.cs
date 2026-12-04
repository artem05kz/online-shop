using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using OnlineShop.Web.Data;
using OnlineShop.Web.Infrastructure;
using OnlineShop.Web.Models;
using OnlineShop.Web.Services;
using static OnlineShop.Tests.TestSite;

namespace OnlineShop.Tests;

/// <summary>
/// «Доставка» в панели (05.12.2026, план, пункт 55): суммы из базы, правка сразу видна на сайте.
/// Каждый тест на своём сайте: тесты меняют общие для сайта суммы.
/// </summary>
public class DeliverySettingsTests
{
    private const string Password = "панель-управления";

    private static async Task<HttpClient> SignIn(TempShopFactory site, string role)
    {
        var login = "доставка-" + role;
        using (var scope = site.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser { UserName = login };
            Assert.True((await users.CreateAsync(user, Password)).Succeeded);
            await users.AddToRoleAsync(user, role);
        }
        var client = site.Browser();
        var token = await TokenFrom(client, "/accounts/login");
        await Post(client, "/accounts/login", token, ("Input.UserName", login), ("Input.Password", Password));
        return client;
    }

    private static Task<HttpResponseMessage> Save(HttpClient client, string token, string fee, string free, string region) =>
        Post(client, "/admin/delivery", token, ("Input.CityFee", fee), ("Input.FreeFrom", free), ("Input.RegionFrom", region));

    /// <summary>Сайт ставит неразрывные пробелы («По Актау», «7 000 ₸»): сравниваем текст без них.</summary>
    private static string Plain(string text) => text.Replace(' ', ' ');

    /// <summary>Товар в наличии: на его странице написано условие доставки.</summary>
    private static string ProductUrl(TempShopFactory site)
    {
        using var scope = site.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopDbContext>();
        var product = new Product
        {
            Name = "Шампунь Доставка",
            Category = new Category { Brand = new Brand { Name = "Бренд доставки" }, Name = "Разное" },
            Variants = [new ProductVariant { Article = "DLV-1", PackLabel = "1 л", Price = 1000m, StockQty = 5 }],
        };
        db.Products.Add(product);
        db.SaveChanges();
        return "/product/" + product.Slug;
    }

    private static DeliveryRules Rules(IServiceScope scope) => scope.ServiceProvider.GetRequiredService<DeliveryRules>();

    [Fact]
    public async Task New_sums_show_on_site_and_apply_to_new_orders_only()
    {
        using var site = new TempShopFactory();
        var url = ProductUrl(site);

        // До правки: правило заказчицы от 28.11.2026 из миграции.
        var before = Plain(await Page(site.Browser(), url));
        Assert.Contains(Plain($"Доставка по Актау бесплатно от {Format.Money(7000)}"), before);
        Assert.Contains(Plain($"доставка {Format.Money(500)}"), before);
        Assert.Contains(Plain($"По области от {Format.Money(10000)}"), before);

        var client = await SignIn(site, RoleNames.Manager);
        var token = await TokenFrom(client, "/admin/delivery");
        Assert.Equal(HttpStatusCode.Redirect, (await Save(client, token, "800", "10000", "15000")).StatusCode);

        var after = Plain(await Page(site.Browser(), url));
        Assert.Contains(Plain($"Доставка по Актау бесплатно от {Format.Money(10000)}"), after);
        Assert.Contains(Plain($"доставка {Format.Money(800)}"), after);
        Assert.Contains(Plain($"По области от {Format.Money(15000)}"), after);
        Assert.Contains("Доставка сохранена", await Page(client, "/admin/delivery"));

        using var scope = site.Services.CreateScope();
        var rules = Rules(scope);
        Assert.Equal(800m, rules.FeeFor(pickup: false, city: "Актау", goods: 9999m));
        Assert.Equal(0m, rules.FeeFor(pickup: false, city: "Актау", goods: 10000m));
        Assert.Null(rules.FeeFor(pickup: false, city: "Жанаозен", goods: 50000m));
        Assert.Equal(0m, rules.FeeFor(pickup: true, city: "", goods: 100m));

        // Оформленный заказ хранит свою доставку: новая сумма его не меняет.
        var old = new Order { DeliveryFee = 500m, City = "Актау" };
        Assert.Equal(500m, old.DeliveryCost);
        Assert.Equal(Format.Money(500), DeliveryPrices.Describe(old));
    }

    [Fact]
    public async Task Free_delivery_wrong_sums_and_access()
    {
        using var site = new TempShopFactory();
        var url = ProductUrl(site);
        var client = await SignIn(site, RoleNames.Manager);
        var token = await TokenFrom(client, "/admin/delivery");

        // Ошибка в сумме: ничего не сохраняется, форма показывает, что не так.
        var wrong = await Text(await Save(client, token, "-5", "", "15000"));
        Assert.Contains("От 0 до 100000", wrong);
        Assert.Contains("Обязательное поле.", wrong);
        using (var scope = site.Services.CreateScope())
        {
            Assert.Equal(500, scope.ServiceProvider.GetRequiredService<ShopDbContext>().DeliverySettings.Single().CityFee);
        }

        // 0 ₸: доставка по Актау всегда бесплатная, и сайт так и пишет.
        await Save(client, token, "0", "7000", "10000");
        Assert.Contains("Доставка по Актау бесплатно", Plain(await Page(site.Browser(), url)));
        Assert.Contains("доставка по Актау бесплатно", Plain(await Page(client, "/admin/delivery")));

        // Гость и администратор мойки раздел не открывают.
        Assert.NotEqual(HttpStatusCode.OK, (await site.Browser().GetAsync("/admin/delivery")).StatusCode);
        var wash = await SignIn(site, RoleNames.WashAdmin);
        Assert.NotEqual(HttpStatusCode.OK, (await wash.GetAsync("/admin/delivery")).StatusCode);
    }
}

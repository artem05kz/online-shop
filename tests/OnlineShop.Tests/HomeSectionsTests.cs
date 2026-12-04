using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OnlineShop.Web.Data;
using OnlineShop.Web.Models;
using static OnlineShop.Tests.TestSite;

namespace OnlineShop.Tests;

/// <summary>
/// «Разделы главной» в панели (05.12.2026, план, пункт 54): категории в раздел выбираются галочками,
/// новая категория без раздела видна в панели. Каждый тест на своём сайте: тесты меняют общие разделы.
/// </summary>
public class HomeSectionsTests
{
    private const string Password = "панель-управления";

    private static async Task<HttpClient> SignIn(TempShopFactory site, string role)
    {
        var login = "разделы-" + role;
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

    /// <summary>Новая категория с товаром, как после загрузки прайса: ни в одном разделе.</summary>
    private static int NewCategory(TempShopFactory site, string name)
    {
        using var scope = site.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ShopDbContext>();
        var category = new Category { Brand = new Brand { Name = "Бренд " + name }, Name = name };
        db.Products.Add(new Product
        {
            Name = "Товар " + name, Category = category,
            Variants = [new ProductVariant { Article = "HS-" + name.GetHashCode(), PackLabel = "1 л", Price = 900m, StockQty = 3 }],
        });
        db.SaveChanges();
        return category.Id;
    }

    private static Task<HttpResponseMessage> Save(HttpClient client, string token, int? id, string title, string color,
        bool active = true, params int[] categories) =>
        Post(client, "/admin/sections/edit" + (id is null ? "" : $"/{id}"), token,
            new[] { ("Input.Title", title), ("Input.Color", color), ("Input.Image", ""), ("Input.SortOrder", "10"),
                    ("Input.IsActive", active ? "true" : "false") }
                .Concat(categories.Select(c => ("Input.CategoryIds", c.ToString()))).ToArray());

    [Fact]
    public async Task Sections_come_from_migration_and_new_category_goes_where_manager_ticks()
    {
        using var site = new TempShopFactory();
        using (var scope = site.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ShopDbContext>();
            Assert.Equal(["laundry", "cleaning", "home", "hygiene", "car", "pro"], db.HomeSections.OrderBy(s => s.SortOrder).Select(s => s.Key).ToArray());
        }
        var cleaners = NewCategory(site, "Средства для офиса");
        var client = await SignIn(site, RoleNames.Manager);

        // Новая категория ни в одном разделе: панель об этом говорит, в меню она в «Другое».
        var list = await Page(client, "/admin/sections");
        Assert.Contains("Категории без раздела: 1", list);
        Assert.Contains("Средства для офиса", list);
        Assert.Contains(">Другое<", await Page(site.Browser(), "/"));

        // Новый раздел с этой категорией: плитка на главной и группа в меню.
        var token = await TokenFrom(client, "/admin/sections/edit");
        Assert.Equal(HttpStatusCode.Redirect, (await Save(client, token, null, "Для офиса", "#2e9be0", categories: cleaners)).StatusCode);
        var home = await Page(site.Browser(), "/");
        Assert.Contains("Для офиса", home);
        Assert.Contains("--hs-bg: #2E9BE0", home);
        Assert.DoesNotContain(">Другое<", home);
        Assert.DoesNotContain("Категории без раздела", await Page(client, "/admin/sections"));

        // Скрытый раздел пропадает с сайта, а его категория снова в «Другое».
        var id = Db(site, db => db.HomeSections.Single(s => s.Title == "Для офиса").Id);
        await Save(client, token, id, "Для офиса", "#2E9BE0", active: false, categories: cleaners);
        var hidden = await Page(site.Browser(), "/");
        Assert.DoesNotContain("Для офиса", hidden);
        Assert.Contains(">Другое<", hidden);

        // Снятая галочка убирает категорию из раздела.
        await Save(client, token, id, "Для офиса", "#2E9BE0");
        Assert.Equal(0, Db(site, db => db.HomeSectionCategories.Count(x => x.HomeSectionId == id)));
    }

    [Fact]
    public async Task Wrong_color_is_refused_and_wash_admin_has_no_access()
    {
        using var site = new TempShopFactory();
        var client = await SignIn(site, RoleNames.Manager);
        var token = await TokenFrom(client, "/admin/sections/edit/1");
        var refused = await Text(await Save(client, token, 1, "", "синий"));
        Assert.Contains("Цвет в виде #RRGGBB", refused);
        Assert.Contains("Обязательное поле.", refused);
        Assert.Equal("Для стирки", Db(site, db => db.HomeSections.Single(s => s.Id == 1).Title));

        Assert.NotEqual(HttpStatusCode.OK, (await site.Browser().GetAsync("/admin/sections")).StatusCode);
        var wash = await SignIn(site, RoleNames.WashAdmin);
        Assert.NotEqual(HttpStatusCode.OK, (await wash.GetAsync("/admin/sections")).StatusCode);
    }

    private static T Db<T>(TempShopFactory site, Func<ShopDbContext, T> query)
    {
        using var scope = site.Services.CreateScope();
        return query(scope.ServiceProvider.GetRequiredService<ShopDbContext>());
    }
}

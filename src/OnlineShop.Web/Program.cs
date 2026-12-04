using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.WebEncoders;
using OnlineShop.Web.Data;
using OnlineShop.Web.Infrastructure;
using OnlineShop.Web.Models;
using OnlineShop.Web;
using OnlineShop.Web.Services;
using OnlineShop.Web.Services.Import;
using OnlineShop.Web.Services.Email;
using OnlineShop.Web.Services.Telegram;

var builder = WebApplication.CreateBuilder(args);

// Токен бота Telegram на машине разработчика хранится в user-secrets, вне репозитория. В режиме
// Development их подключает сам ASP.NET, но конфигурация Claude Code запускает сайт без профиля,
// то есть в Production. На сервере файла секретов нет, там токен задаётся переменной окружения.
if (!builder.Environment.IsDevelopment())
{
    builder.Configuration.AddUserSecrets<Program>(optional: true);
    // Добавленные последними секреты перекрыли бы переменные окружения и параметры запуска.
    // Возвращаем привычный порядок: переменная окружения главнее файла секретов, как в Development.
    builder.Configuration.AddEnvironmentVariables();
    builder.Configuration.AddCommandLine(args);
}

// База: SQLite для разработки и тестов (один файл, ничего не надо ставить), PostgreSQL на сервере.
var usePostgres = string.Equals(builder.Configuration["Database:Provider"], "Postgres", StringComparison.OrdinalIgnoreCase);
var shopConnection = builder.Configuration.GetConnectionString("Shop") ?? "";

// Служебные файлы сайта (временные выгрузки 1С). С SQLite лежат рядом с файлом базы.
var appDataDir = Path.Combine(builder.Environment.ContentRootPath, builder.Configuration["Storage:AppData"] ?? "App_Data");
if (usePostgres)
{
    builder.Services.AddDbContext<ShopDbContext, PostgresShopDbContext>(options => options.UseNpgsql(shopConnection));
}
else
{
    // Относительный путь к файлу базы считаем от папки проекта, а не от текущей папки консоли,
    // иначе при запуске из корня репозитория и из src/ создавались бы две разные базы.
    var connection = new SqliteConnectionStringBuilder(shopConnection);
    if (!Path.IsPathRooted(connection.DataSource))
    {
        connection.DataSource = Path.Combine(builder.Environment.ContentRootPath, connection.DataSource);
    }
    appDataDir = Path.GetDirectoryName(connection.DataSource)!;
    builder.Services.AddDbContext<ShopDbContext>(options => options
        .UseSqlite(connection.ToString())
        .AddInterceptors(new SqliteFunctions.Interceptor()));
}
Directory.CreateDirectory(appDataDir);

// Папка загрузок: фото товаров и баннеров. Лежит вне wwwroot, чтобы не смешивать загруженное с кодом сайта.
var mediaRoot = Path.Combine(builder.Environment.ContentRootPath, builder.Configuration["Media:Root"] ?? "media");
Directory.CreateDirectory(mediaRoot);

builder.Services
    .AddIdentity<ApplicationUser, IdentityRole<int>>(options =>
    {
        // Требования к паролю как в Django-версии: не короче 8 символов, без обязательных
        // заглавных, цифр и спецсимволов. Остальные проверки в PasswordRules.
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireNonAlphanumeric = false;
        options.User.RequireUniqueEmail = false;
        // Логин может быть и кириллицей. Допустимые символы проверяет форма регистрации.
        options.User.AllowedUserNameCharacters = "";
        // После 5 неверных паролей подряд вход в аккаунт закрыт на 15 минут: подбирать пароль
        // менеджера с разных адресов бессмысленно. Вместе с LoginThrottle (попытки с одного адреса).
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        options.Lockout.AllowedForNewUsers = true;
        // Коды подтверждения почты и смены пароля шестизначные, их удобно вводить из письма руками.
        options.Tokens.EmailConfirmationTokenProvider = TokenOptions.DefaultEmailProvider;
        options.Tokens.PasswordResetTokenProvider = TokenOptions.DefaultEmailProvider;
    })
    .AddEntityFrameworkStores<ShopDbContext>()
    .AddErrorDescriber<RussianIdentityErrors>()
    .AddPasswordValidator<PasswordRules>()
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = ShopUrls.Login;
    // Вошёл, но не менеджер: объясняем, что доступа нет, а не просим войти ещё раз.
    options.AccessDeniedPath = "/accounts/denied";
    // Вход живёт две недели, как сессии в Django-версии.
    options.ExpireTimeSpan = TimeSpan.FromDays(14);
});

// Ключи подписи кук в базе: вход переживает перезапуск и обновление сайта.
builder.Services.AddDataProtection()
    .PersistKeysToDbContext<ShopDbContext>()
    .SetApplicationName("online-shop");

// По умолчанию Razor выводит всё, кроме латиницы, кодами вида &#x428;. Браузер это показывает,
// но исходный код страниц нечитаем и тяжелее, поэтому кириллицу и знак тенге выводим как есть.
builder.Services.Configure<WebEncoderOptions>(options =>
    options.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.All));

builder.Services.AddLoginThrottle(builder.Configuration);

// Хеш пароля: PBKDF2 с HMAC-SHA512. По умолчанию в Identity 100 000 повторов, OWASP для SHA-512
// советует от 210 000. Пароли со старым числом повторов пересчитываются сами при следующем входе.
builder.Services.Configure<PasswordHasherOptions>(options =>
    options.IterationCount = builder.Configuration.GetValue("Security:PasswordHashIterations", 210_000));

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(RoleNames.Manager, policy => policy.RequireRole(RoleNames.Manager));
    options.AddAdminPolicy();
});

builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton(new MediaStorage(mediaRoot));
builder.Services.AddSingleton<Thumbnails>();
builder.Services.AddSingleton(new ImportUploads(Path.Combine(appDataDir, "imports")));
builder.Services.AddScoped<ImportApplier>();
builder.Services.AddScoped<Cart>();
builder.Services.AddScoped<WashSlots>();
builder.Services.AddScoped<WashCatalog>();
builder.Services.AddScoped<DeliveryRules>();
builder.Services.AddScoped<HomeSectionCatalog>();
builder.Services.AddScoped<GuestOrders>();
builder.Services.AddScoped<StockReservations>();
builder.Services.AddSingleton<SearchSpelling>();
builder.Services.AddSingleton<SiteAddress>();
builder.Services.AddScoped<RestockNotifier>();
builder.Services.AddHostedService<RestockWatcher>();
builder.Services.AddScoped<Favorites>();
builder.Services.AddHostedService<CartCleanup>();
builder.Services.AddScoped<StorefrontLayout>();

// Уведомления о заказах в Telegram. Без токена бот не запускается, остальной сайт работает как обычно.
builder.Services.AddSingleton(sp => TelegramOptions.From(sp.GetRequiredService<IConfiguration>()));
builder.Services.AddSingleton<ITelegramApi, TelegramApi>();
builder.Services.AddSingleton<OrderAlerts>();
builder.Services.AddSingleton<TelegramBot>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<TelegramBot>());

// Почта: коды подтверждения и смены пароля, письма о заказах. Без настроек SMTP письма складываются
// файлами в App_Data/mail, чтобы при разработке их можно было открыть и посмотреть.
var emailOptions = EmailOptions.Load(builder.Configuration);
builder.Services.AddSingleton(emailOptions);
if (emailOptions.IsConfigured)
{
    builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();
}
else
{
    builder.Services.AddSingleton<IEmailSender>(sp => new PickupFolderEmailSender(
        Path.Combine(appDataDir, "mail"), emailOptions, sp.GetRequiredService<ILogger<PickupFolderEmailSender>>()));
}
builder.Services.AddSingleton<EmailQueue>();
builder.Services.AddHostedService<EmailWorker>();
builder.Services.AddScoped<AccountMail>();
builder.Services.AddScoped<TelegramLinker>();
builder.Services.AddScoped<TelegramNotifier>();
builder.Services.AddScoped<WashTelegramActions>();
builder.Services.AddScoped<WashReminders>();
builder.Services.AddHostedService<WashReminderWorker>();

builder.Services.AddControllersWithViews(options =>
        options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()))
    // В ответах JSON (подсказки поиска) кириллица как есть, а не кодами Ш: вдвое короче.
    .AddJsonOptions(options => options.JsonSerializerOptions.Encoder = JavaScriptEncoder.Create(UnicodeRanges.All))
    // Сообщения проверки форм тоже переводятся на казахский тем же словарём (Infrastructure/Texts.cs).
    .AddDataAnnotationsLocalization(options => options.DataAnnotationLocalizerProvider = (_, _) => TextLocalizer.Instance);
// Скрытое поле «false» у галочки ставим рядом с ней, а не в конец формы: строки таблиц в панели
// копируются скриптом, и без этого у новой строки снятая галочка читалась бы как включённая.
builder.Services.Configure<MvcViewOptions>(options =>
    options.HtmlHelperOptions.CheckBoxHiddenInputRenderMode = CheckBoxHiddenInputRenderMode.Inline);
builder.Services.AddRazorPages(options =>
{
    // Панель: менеджеру всё, администратору мойки только мойка (Infrastructure/AdminAccess.cs).
    options.Conventions.AuthorizeFolder("/Admin", RoleNames.AdminPolicy);

    // У форм два адреса: новая запись (/add) и правка существующей по номеру. Адрес /add не участвует
    // в построении ссылок, иначе ссылка «Изменить» превращалась бы в /add?id=5.
    void AddCreateRoute(string page, string template) =>
        options.Conventions.AddPageRouteModelConvention(page, model => model.Selectors.Add(new SelectorModel
        {
            AttributeRouteModel = new AttributeRouteModel { Template = template, SuppressLinkGeneration = true },
        }));
    AddCreateRoute("/Accounts/AddressEdit", "/accounts/profile/addresses/add");
    foreach (var section in new[] { "Brands", "Categories", "Products", "Variants", "Banners", "Slides", "Stores", "Contacts" })
    {
        AddCreateRoute($"/Admin/{section}/Edit", $"/admin/{section.ToLowerInvariant()}/add");
    }
});

var app = builder.Build();

// Схему базы обновляем при старте, чтобы после git pull не нужно было вручную запускать миграции.
using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<ShopDbContext>().Database.Migrate();
    // Резерв по незакрытым заказам пересчитываем при каждом запуске: он верен и после переноса базы,
    // и для заказов, оформленных до появления резерва. Это один запрос, даже на тысячах фасовок.
    await scope.ServiceProvider.GetRequiredService<StockReservations>().RecalculateAllAsync();
}

// Консольные команды (демо-данные, выдача доступа, импорт из 1С) вместо запуска сайта, см. Cli.cs.
if (await Cli.RunAsync(args, app.Services))
{
    return;
}

// Язык витрины: русский по умолчанию, казахский по переключателю в шапке (кука, Controllers/LangController.cs).
// Панель всегда на русском. Язык браузера не учитываем: у большинства покупателей в Актау он русский.
var russian = new CultureInfo("ru-RU");
var kazakh = new CultureInfo("kk-KZ");
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(russian),
    SupportedCultures = [russian, kazakh],
    SupportedUICultures = [russian, kazakh],
    RequestCultureProviders = [new AdminRussian(), new CookieRequestCultureProvider()],
});

// Покупатель видит страницу сайта, а не пустой ответ или технический текст ошибки.
// Подробности ошибки остаются в журнале сервера.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error/500");
}
app.UseStatusCodePagesWithReExecute("/error/{0}");
app.UseSecurityHeaders();
app.UseSiteAddress();
app.UseStaticFiles();
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(mediaRoot),
    RequestPath = Media.RequestPath,
});

app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapRazorPages();

// Проверка «сайт жив и видит базу» для Docker и мониторинга.
app.MapGet("/health", async (ShopDbContext db) =>
    await db.Database.CanConnectAsync() ? Results.Text("ok") : Results.Text("database unavailable", statusCode: 503));

app.Run();

// Нужен интеграционным тестам: WebApplicationFactory<Program> поднимает приложение целиком.
public partial class Program;

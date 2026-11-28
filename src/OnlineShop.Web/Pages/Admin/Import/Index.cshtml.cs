using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OnlineShop.Web.Infrastructure;
using OnlineShop.Web.Services.Import;

namespace OnlineShop.Web.Pages.Admin.Import;

/// <summary>
/// Загрузка из 1С в браузере, то же, что консольная команда --import-1c.
/// Шаги: выбрать файлы, на предпросмотре снять галочки с лишних строк и поправить названия,
/// подтвердить (страница Confirm). До подтверждения в базу ничего не пишется.
/// 28.11.2026: прайсов можно выбрать сразу несколько (у заказчицы их 3-4: розница, HoReCa, клининг),
/// на предпросмотре они идут одной таблицей.
/// </summary>
[RequestSizeLimit(100 * 1024 * 1024)]
public class IndexModel(ImportUploads uploads, ILogger<IndexModel> logger) : PageModel
{
    [BindProperty] public List<IFormFile> PriceList { get; set; } = [];
    [BindProperty] public IFormFile? Stock { get; set; }

    public PriceListResult? PriceResult { get; private set; }
    public StockResult? StockResult { get; private set; }
    public List<string> PriceTempNames { get; } = [];
    public string? StockTempName { get; private set; }

    public bool IsPreview => PriceResult is not null || StockResult is not null;

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var priceFiles = PriceList.Where(f => f is { Length: > 0 }).ToList();
        var hasPrice = priceFiles.Count > 0;
        var hasStock = Stock is { Length: > 0 };
        if (!hasPrice && !hasStock)
        {
            TempData.Flash("Выберите хотя бы один файл: прайс-лист и/или остатки.", FlashLevel.Error);
            return RedirectToPage();
        }
        foreach (var file in priceFiles.Append(Stock).Where(f => f is { Length: > 0 }))
        {
            if (!Path.GetExtension(file!.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            {
                TempData.Flash($"«{file.FileName}» не файл Excel (.xlsx). Сохраните отчёт 1С в формате Excel 2007 и новее.", FlashLevel.Error);
                return RedirectToPage();
            }
        }

        try
        {
            foreach (var file in priceFiles)
            {
                var tempName = await uploads.SaveAsync(file);
                PriceTempNames.Add(tempName);
                var result = OneCParser.ParsePriceList(uploads.Find(tempName)!);
                if (priceFiles.Count > 1)
                {
                    // Чтобы было понятно, к какому файлу относится предупреждение.
                    for (var i = 0; i < result.Warnings.Count; i++)
                    {
                        result.Warnings[i] = $"{file.FileName}: {result.Warnings[i]}";
                    }
                }
                PriceResult = PriceResult is null ? result
                    : PriceResult with { Products = [.. PriceResult.Products, .. result.Products], Warnings = [.. PriceResult.Warnings, .. result.Warnings] };
            }
            if (hasStock)
            {
                StockTempName = await uploads.SaveAsync(Stock!);
                StockResult = OneCParser.ParseStock(uploads.Find(StockTempName)!);
            }
        }
        catch (Exception e)
        {
            // Файл пришёл от менеджера, и сломаться при чтении он может как угодно: битый архив, другой
            // формат под расширением .xlsx, пароль. Вместо страницы ошибки объясняем, что не так с файлом.
            PriceTempNames.ForEach(name => uploads.Delete(uploads.Find(name)));
            uploads.Delete(uploads.Find(StockTempName));
            if (e is not ImportFormatException)
            {
                logger.LogWarning(e, "Не удалось прочитать файл выгрузки 1С");
            }
            var reason = e is ImportFormatException ? e.Message : "файл повреждён или это не Excel.";
            TempData.Flash($"Не смог разобрать файл: {reason}", FlashLevel.Error);
            return RedirectToPage();
        }
        return Page();
    }
}

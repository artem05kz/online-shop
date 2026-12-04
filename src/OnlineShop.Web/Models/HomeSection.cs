using System.ComponentModel.DataAnnotations;

namespace OnlineShop.Web.Models;

/// <summary>
/// Раздел главной («Для стирки», «Для авто»): цветная плитка на главной, группа в меню каталога и цветная шапка
/// страницы категории. С 05.12.2026 в базе и правится в панели, раздел «Разделы главной» (план, пункт 54):
/// раньше раздел ловил категории по словам в названии (Infrastructure/HomeSections.cs), и новая категория
/// из прайса могла не попасть никуда. Теперь категории раздела выбираются галочками.
/// </summary>
public class HomeSection
{
    public int Id { get; set; }

    /// <summary>Короткое имя для меню и кода («car»: средства для машины на странице записи на мойку). Не меняется.</summary>
    [Required, StringLength(40)]
    public string Key { get; set; } = "";

    [Required, StringLength(60)]
    public string Title { get; set; } = "";

    /// <summary>Цвет плитки, #RRGGBB. Яркий: на нём белый текст.</summary>
    [Required, StringLength(7)]
    public string Color { get; set; } = "#33332F";

    /// <summary>Картинка из wwwroot/img/sections; пусто — плитка без картинки.</summary>
    [StringLength(100)]
    public string? Image { get; set; }

    public int SortOrder { get; set; }

    public bool IsActive { get; set; } = true;

    public List<HomeSectionCategory> Categories { get; set; } = [];
}

/// <summary>Категория в разделе главной. Одна категория может быть в нескольких разделах («мытьё пола»: уборка и бизнес).</summary>
public class HomeSectionCategory
{
    public int HomeSectionId { get; set; }
    public HomeSection HomeSection { get; set; } = null!;

    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;
}

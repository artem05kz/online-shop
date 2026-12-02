using System.ComponentModel.DataAnnotations;

namespace OnlineShop.Web.Models;

/// <summary>
/// День, когда мойка не принимает запись с сайта (26.11.2026): непогода, ремонт, другая причина.
/// Закрывает и открывает администратор мойки в панели кнопкой «Закрыть запись на день». Записи, которые
/// уже были на этот день, не отменяются сами: администратор видит их и обзванивает клиентов.
/// </summary>
public class WashClosedDay
{
    public int Id { get; set; }

    [MaxLength(40)]
    public string WashKey { get; set; } = "";

    public DateOnly Day { get; set; }

    /// <summary>Причина для клиента: «непогода», «ремонт» или своими словами.</summary>
    [MaxLength(120)]
    public string Reason { get; set; } = "";

    /// <summary>Кто закрыл (логин в панели).</summary>
    [MaxLength(256)]
    public string ClosedBy { get; set; } = "";

    public DateTime CreatedAt { get; set; }
}

/// <summary>Готовые причины закрытия: в панели кнопками, клиенту видна выбранная.</summary>
public static class WashClosedReasons
{
    public static readonly string[] All = ["непогода", "ремонт", "технические работы"];
}

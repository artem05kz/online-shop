using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Identity;

namespace OnlineShop.Web.Models;

/// <summary>
/// Покупатель или сотрудник. Логин, почта и пароль хранятся в полях IdentityUser,
/// доступ в панель управления даёт роль <see cref="RoleNames.Manager"/>.
/// </summary>
public class ApplicationUser : IdentityUser<int>
{
    // Имя необязательно: покупателя не надо заставлять его вводить, чтобы смотреть каталог или повторить заказ.
    [Display(Name = "Имя")]
    [StringLength(150)]
    public string FirstName { get; set; } = "";

    [Display(Name = "Фамилия")]
    [StringLength(150)]
    public string LastName { get; set; } = "";

    // Когда покупатель согласился на обработку персональных данных (галочка при регистрации или при
    // первом заказе). По закону согласие нужно уметь подтвердить.
    public DateTime? PersonalDataConsentAt { get; set; }

    public List<Address> Addresses { get; set; } = [];
    public List<Order> Orders { get; set; } = [];

    [NotMapped]
    public string FullName => $"{FirstName} {LastName}".Trim();
}

public static class RoleNames
{
    public const string Manager = "Manager";

    /// <summary>Администратор мойки (26.11.2026): в панели только «Записи на мойку», без товаров, заказов и настроек.</summary>
    public const string WashAdmin = "WashAdmin";

    /// <summary>Правило доступа к панели: менеджеру всё, администратору мойки только мойка (AdminAccess).</summary>
    public const string AdminPolicy = "AdminArea";
}

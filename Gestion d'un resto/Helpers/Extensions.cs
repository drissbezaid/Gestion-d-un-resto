using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Security.Claims;

namespace Gestion_d_un_resto.Helpers;

public static class Extensions
{
    /// <summary>Retourne le libellé [Display(Name = ...)] d'une valeur d'énumération.</summary>
    public static string ToLabel(this Enum valeur)
    {
        var membre = valeur.GetType().GetMember(valeur.ToString()).FirstOrDefault();
        return membre?.GetCustomAttribute<DisplayAttribute>()?.GetName() ?? valeur.ToString();
    }

    /// <summary>Formate un montant en dirhams : 1 250.00 DH</summary>
    public static string ToDh(this decimal montant) => montant.ToString("N2") + " DH";

    /// <summary>Id de l'employé connecté (null si visiteur).</summary>
    public static int? EmployeId(this ClaimsPrincipal user) =>
        int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    /// <summary>Format attendu par &lt;input type="datetime-local"&gt;.</summary>
    public static string ToInputDateTime(this DateTime d) => d.ToString("yyyy-MM-ddTHH:mm");
}

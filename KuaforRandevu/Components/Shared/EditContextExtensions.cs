using Microsoft.AspNetCore.Components.Forms;

namespace KuaforRandevu.Components.Shared;

/// <summary>
/// DataAnnotationsValidator, form gönderilirken yalnızca ana modeli denetler; modelin içindeki listeyi gezmez.
/// Bu yardımcılar listedeki satırların alanlarını da aynı doğrulayıcıya denetletir. Hata, ilgili alanın
/// ValidationMessage bileşeninde görünür.
/// </summary>
public static class EditContextExtensions
{
    /// <summary>Verilen alanları denetler; hiçbirinde hata yoksa true döner.</summary>
    public static bool ValidateFields(this EditContext form, object model, IEnumerable<string> fields)
    {
        var valid = true;
        foreach (var name in fields)
        {
            var field = new FieldIdentifier(model, name);
            form.NotifyFieldChanged(field);
            valid &= !form.GetValidationMessages(field).Any();
        }

        return valid;
    }

    /// <summary>Birbirine bağlı alanlardan biri değişince, o anda hata gösteren alanları yeniden denetler.</summary>
    public static void RefreshErrors(this EditContext form, object model, IEnumerable<string> fields)
    {
        var shown = fields.Where(name => form.GetValidationMessages(new FieldIdentifier(model, name)).Any()).ToList();
        form.ValidateFields(model, shown);
    }
}

using Android.App;
using Android.Content;
using AndroidX.Core.Content;
using Microsoft.Maui.Handlers;

namespace checkfrota_front.Platforms.Android.Handlers;

/// <summary>
/// No tema do MAUI (Theme.MaterialComponents.DayNight), os botões OK e Cancelar do seletor de data
/// usam o colorPrimary, que no app é o azul-marinho da barra (#0A1330) e some sobre o fundo escuro
/// do diálogo no tema escuro. Em vez de trocar o colorPrimary do app inteiro, pinta só esses botões
/// com o colorAccent (values/colors.xml e values-night/colors.xml), legível nos dois temas.
/// </summary>
public class DatePickerComBotoesVisiveisHandler : DatePickerHandler
{
    protected override DatePickerDialog CreateDatePickerDialog(int year, int month, int day)
    {
        var dialog = base.CreateDatePickerDialog(year, month, day);
        var context = Context;

        // Os botões só existem depois que o diálogo é exibido.
        dialog.ShowEvent += (_, _) =>
        {
            var cor = new global::Android.Graphics.Color(ContextCompat.GetColor(context, Resource.Color.colorAccent));
            dialog.GetButton((int)DialogButtonType.Positive)?.SetTextColor(cor);
            dialog.GetButton((int)DialogButtonType.Negative)?.SetTextColor(cor);
        };

        return dialog;
    }
}

using System.Globalization;
using System.Text;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace AcikDava.HukukMcp;

internal static class YokThesisDetailedForm
{
    private const string FormName = "GForm";
    private const string Title = "TezAd";
    private const string From = "yil1";
    private const string To = "yil2";
    private const string Type = "Tur";
    private const string Language = "Dil";
    private const string Operation = "islem";
    private const string DetailedOperation = "2";
    private const string Any = "0";

    internal static void Validate(byte[] body, YokThesisTitleQuery input)
    {
        using var document = new HtmlParser().ParseDocument(Encoding.UTF8.GetString(body));
        var forms = document.QuerySelectorAll($"form[name='{FormName}']").Take(2).ToArray();
        if (forms is not [var form] || form.GetAttribute("action") != YokThesisSearchClient.FormAction ||
            !string.Equals(form.GetAttribute("method"), "post", StringComparison.OrdinalIgnoreCase) ||
            form.QuerySelector($"input[name='{Operation}'][value='{DetailedOperation}']") is null ||
            form.QuerySelector($"input[name='{Title}']") is null ||
            form.QuerySelector($"input[type='number'][name='{From}']") is null ||
            form.QuerySelector($"input[type='number'][name='{To}']") is null ||
            !Supports(form, Type, input.Type) || !Supports(form, Language, input.Language))
            throw YokThesisMarkup.Changed();
    }

    internal static FormUrlEncodedContent Content(YokThesisTitleQuery input) => new([
        new("source", "TR"), new("uniad", ""), new("Universite", ""), new("uni_yoksis_id", ""),
        new("ensad", ""), new("Enstitu", Any), new("abdad", ""), new("ABD", Any), new("Konu", ""),
        new(Type, input.Type?.Code ?? Any), new(From, Year(input.From)), new(To, Year(input.To)),
        new("izin", Any), new("Durum", "3"), new(Title, input.Phrase), new(Language, input.Language?.Code ?? Any),
        new("AdSoyad", ""), new("DanismanAdSoyad", ""), new("Dizin", ""), new("TezNo", ""), new("Metin", ""),
        new(Operation, DetailedOperation), new("Bolum", Any), new("-find", "  Bul")
    ]);

    private static bool Supports(IElement form, string field, YokThesisOption? selection)
    {
        var code = selection?.Code ?? Any;
        var option = form.QuerySelector($"select[name='{field}'] option[value='{code}']");
        return option is not null && (selection is null || option.TextContent.Trim() == selection.Label);
    }

    private static string Year(int? year) => year?.ToString(CultureInfo.InvariantCulture) ?? Any;
}

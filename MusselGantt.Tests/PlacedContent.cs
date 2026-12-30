namespace MusselGantt;

using System.Text.RegularExpressions;

using AngleSharp.Dom;
using AngleSharp.Html.Parser;

internal static partial class PlacedContent
{
    public static string Of(string markup)
    {
        var body = new HtmlParser().ParseDocument(markup).Body!;
        foreach (var block in body.QuerySelectorAll("[data-block], .mussel-gantt-block"))
        {
            Place(block);
            block.Replace([.. block.ChildNodes]);
        }

        return body.InnerHtml;
    }

    public static int RowOf(IElement element) =>
        (int)(Number(element.Closest("[data-block]")!.GetAttribute("data-block")!) + Number(element.GetAttribute("data-row")!));

    public static string PathOf(IElement line) =>
        line.Closest("[data-block]") is { } block ? Moved(line.GetAttribute("d")!, TopOf(block)) : line.GetAttribute("d")!;

    private static double TopOf(IElement block)
    {
        var place = block.GetAttribute("style") ?? block.GetAttribute("transform")!;
        return Number(Digits().Match(place[(place.IndexOf(',', StringComparison.Ordinal) + 1)..]).Value);
    }

    private static string Moved(string path, double top) =>
        Vertical().Replace(path, x => $"{x.Groups[1].Value}{Text(top + Number(x.Groups[2].Value))}");

    private static void Place(IElement block)
    {
        var first = (int)Number(block.GetAttribute("data-block") ?? block.FirstElementChild!.GetAttribute("aria-rowindex")!) - (block.HasAttribute("data-block") ? 0 : 2);
        var top = TopOf(block);
        foreach (var element in block.QuerySelectorAll("[data-row]"))
        {
            element.SetAttribute("data-row", Text(first + Number(element.GetAttribute("data-row")!)));
        }

        foreach (var element in block.Children)
        {
            if (element.GetAttribute("aria-rowindex") is { } row)
            {
                Assert.Equal(Text(first + 2), row);
                var style = element.GetAttribute("style");
                element.SetAttribute("style", $"top:{Text(top)}px{(style is null ? string.Empty : ";" + style)}");
                first++;
                top += style is not null && Height().Match(style) is { Success: true } tall ? Number(tall.Groups[1].Value) : RowHeight(block);
            }
            else if (element.GetAttribute("transform") is { } transform)
            {
                Assert.StartsWith("translate(0,", transform, StringComparison.Ordinal);
                element.SetAttribute("transform", $"translate(0,{Text(top + Number(transform[12..^1]))})");
            }
            else if (element.GetAttribute("d") is { } path)
            {
                element.SetAttribute("d", Moved(path, top));
            }
            else if (element.GetAttribute("y") is { } y)
            {
                element.SetAttribute("y", Text(top + Number(y)));
            }
            else if (element.ClassList.Contains("mussel-gantt-link-label"))
            {
                foreach (var part in element.Children)
                {
                    part.SetAttribute("y", Text(top + Number(part.GetAttribute("y")!)));
                }
            }
            else
            {
                Assert.True(element.ClassList.Contains("mussel-gantt-indicator"), element.OuterHtml);
                var style = element.GetAttribute("style")!;
                element.SetAttribute("style", $"top:{Text(top + Number(Digits().Match(style).Value))}px");
            }
        }
    }

    private static double RowHeight(IElement block) => Number(block.Closest(".mussel-gantt")!.GetAttribute("data-row-height")!);

    private static double Number(string text) => Double.Parse(text, CultureInfo.InvariantCulture);

    private static string Text(double value) => value.ToString(CultureInfo.InvariantCulture);

    [GeneratedRegex(@"-?\d+(\.\d+)?")]
    private static partial Regex Digits();

    [GeneratedRegex(@"height:(\d+)px")]
    private static partial Regex Height();

    [GeneratedRegex(@"(M\S+ |V)(-?\d+(?:\.\d+)?)")]
    private static partial Regex Vertical();
}

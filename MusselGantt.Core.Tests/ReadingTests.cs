namespace MusselGantt;

using MusselGantt.Internal;

public sealed class ReadingTests
{
    private static readonly DateOnly Reference = new(2026, 11, 2);

    private static readonly GanttLanguage Japanese = Language("ja-JP");

    private static readonly GanttLanguage English = Language("en-US");

    [Theory]
    [InlineData("５ｄ", "5d")]
    [InlineData("\u3000２ＦＳ＋３\u3000", "2FS+3")]
    [InlineData("１－２", "1-2")]
    [InlineData("1\u22122", "1-2")]
    [InlineData("２ー３", "2-3")]
    [InlineData("\u200F\u0663", "3")]
    public void TextIsReadAfterTheWidthStepAndTheReadingsOfTheLanguage(string text, string expected)
    {
        Assert.Equal(expected, TextReading.Normalize(text, Japanese));
    }

    [Fact]
    public void ReadingsComeFromTheLanguage()
    {
        Assert.Equal("2ー3", TextReading.Normalize("２ー３", English));
    }

    [Theory]
    [InlineData("ja-JP", "2025/11/5", "2025-11-05")]
    [InlineData("ja-JP", "2025-11-05", "2025-11-05")]
    [InlineData("ja-JP", "2025.11.5", "2025-11-05")]
    [InlineData("ja-JP", "25/11/5", "2025-11-05")]
    [InlineData("ja-JP", "29-1-1", "2029-01-01")]
    [InlineData("ja-JP", "30.1.1", "1930-01-01")]
    [InlineData("ja-JP", "1105", "2026-11-05")]
    [InlineData("ja-JP", "251105", "2025-11-05")]
    [InlineData("ja-JP", "20251105", "2025-11-05")]
    [InlineData("ja-JP", "11/5", "2026-11-05")]
    [InlineData("ja-JP", "１１／５", "2026-11-05")]
    [InlineData("ja-JP", "2025・11・5", "2025-11-05")]
    [InlineData("ja-JP", "2025年11月5日", "2025-11-05")]
    [InlineData("ja-JP", "25年1月15日", "2025-01-15")]
    [InlineData("ja-JP", "11月5日", "2026-11-05")]
    [InlineData("ja-JP", "令和7年11月5日", "2025-11-05")]
    [InlineData("ja-JP", "令和元年5月1日", "2019-05-01")]
    [InlineData("ja-JP", "令7年11月5日", "2025-11-05")]
    [InlineData("ja-JP", "令和7/11/5", "2025-11-05")]
    [InlineData("ja-JP", "R7.11.5", "2025-11-05")]
    [InlineData("ja-JP", "r7/11/5", "2025-11-05")]
    [InlineData("ja-JP", "R元.5.1", "2019-05-01")]
    [InlineData("ja-JP", "H31.4.30", "2019-04-30")]
    [InlineData("ja-JP", "H32.1.1", "2020-01-01")]
    [InlineData("ja-JP", "Ｒ７．１１．５", "2025-11-05")]
    [InlineData("ja-JP", "2026/11/28(土)", "2026-11-28")]
    [InlineData("ja-JP", "2026/11/28（土）", "2026-11-28")]
    [InlineData("en-US", "11/5/2025", "2025-11-05")]
    [InlineData("en-US", "11/5", "2026-11-05")]
    [InlineData("en-US", "Sat 11/28/2026", "2026-11-28")]
    [InlineData("en-GB", "5/11/2025", "2025-11-05")]
    [InlineData("en-GB", "5/11", "2026-11-05")]
    [InlineData("de-DE", "5.11.2025", "2025-11-05")]
    [InlineData("de-DE", "5. 11. 2025.", "2025-11-05")]
    [InlineData("de-DE", "0511", "2026-11-05")]
    public void DatesAreReadAsInMusselSheet(string culture, string text, string expected)
    {
        Assert.Null(TextFormats.ReadDate(text, Language(culture), Reference, out var date));
        Assert.Equal(DateOnly.Parse(expected, CultureInfo.InvariantCulture), date);
    }

    [Theory]
    [InlineData("en-US", "11/5/2025 10:30", "2025-11-05", "10:30")]
    [InlineData("en-US", "Thu 11/5/2026 8:05", "2026-11-05", "08:05")]
    [InlineData("ja-JP", "２０２６/１１/５\u3000１３：１５", "2026-11-05", "13:15")]
    [InlineData("de-DE", "5.11.2025 24:00", "2025-11-05", "1.00:00")]
    [InlineData("en-US", "11/5/2025", "2025-11-05", null)]
    [InlineData("en-US", " 9:45 ", "2026-11-02", "09:45")]
    public void DateTimesAreReadWithAnOptionalTimeAndATimeAloneTakesTheReferenceDay(string culture, string text, string expectedDate, string? expectedTime)
    {
        Assert.Null(TextFormats.ReadDateTime(text, Language(culture), Reference, out var date, out var time));
        Assert.Equal((DateOnly.Parse(expectedDate, CultureInfo.InvariantCulture), expectedTime is null ? null : TimeSpan.Parse(expectedTime, CultureInfo.InvariantCulture)), (date, time));
    }

    [Theory]
    [InlineData("11/5/2025 24:30")]
    [InlineData("11/5/2025 10:60")]
    [InlineData("11/5/2025 25:00")]
    [InlineData("11/5/2025 123:00")]
    [InlineData("11/45/2025 10:00")]
    [InlineData("10:00 11/5/2025")]
    [InlineData("11/5/2025 10:5")]
    public void OtherTextIsNotADateTime(string text)
    {
        Assert.Equal(GanttReasonKind.Unreadable, TextFormats.ReadDateTime(text, English, Reference, out _, out _)?.Kind);
    }

    [Theory]
    [InlineData("1/5")]
    [InlineData("0105")]
    [InlineData("1月5日")]
    public void EveryFormWithoutAYearTakesTheNearestYear(string text)
    {
        Assert.Null(TextFormats.ReadDate(text, Japanese, Reference, out var date));
        Assert.Equal(new DateOnly(2027, 1, 5), date);
    }

    [Theory]
    [InlineData("ja-JP", "")]
    [InlineData("ja-JP", "5")]
    [InlineData("ja-JP", "115")]
    [InlineData("ja-JP", "1/2/3")]
    [InlineData("ja-JP", "1305")]
    [InlineData("ja-JP", "2/29")]
    [InlineData("ja-JP", "2025/2/30")]
    [InlineData("ja-JP", "2025/11")]
    [InlineData("ja-JP", "11月")]
    [InlineData("ja-JP", "2026年11月")]
    [InlineData("ja-JP", "11月5")]
    [InlineData("ja-JP", "令和1年4月30日")]
    [InlineData("ja-JP", "明治元年10月22日")]
    [InlineData("ja-JP", "R0.1.1")]
    [InlineData("ja-JP", "X7.1.1")]
    [InlineData("ja-JP", "R071105")]
    [InlineData("en-US", "11月5日")]
    [InlineData("en-US", "2025・11・5")]
    [InlineData("en-US", "R7.11.5")]
    [InlineData("en-GB", "Nov 5")]
    public void OtherTextIsNotADate(string culture, string text)
    {
        Assert.Equal(GanttReasonKind.Unreadable, TextFormats.ReadDate(text, Language(culture), Reference, out _)?.Kind);
    }

    [Theory]
    [InlineData("ja-JP", "2026/11/05")]
    [InlineData("en-US", "11/5/2026")]
    [InlineData("de-DE", "05.11.2026")]
    [InlineData("ko-KR", "2026/11/05")]
    public void EditDatesHaveAFourDigitYear(string culture, string expected)
    {
        Assert.Equal(expected, TextFormats.EditDate(new DateOnly(2026, 11, 5), Language(culture)));
    }

    [Theory]
    [InlineData("ja-JP")]
    [InlineData("en-US")]
    [InlineData("en-GB")]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    [InlineData("zh-CN")]
    [InlineData("ko-KR")]
    [InlineData("th-TH")]
    [InlineData("ar-SA")]
    [InlineData("bg-BG")]
    [InlineData("")]
    public void EditDatesAreReadBack(string culture)
    {
        var language = Language(culture);
        foreach (var date in new DateOnly[] { new(2026, 11, 5), new(2035, 1, 31), new(1, 1, 1), new(9999, 12, 31) })
        {
            Assert.Null(TextFormats.ReadDate(TextFormats.EditDate(date, language), language, Reference, out var read));
            Assert.Equal(date, read);
        }
    }

    [Fact]
    public void AppLanguagesAddDateForms()
    {
        var options = new MusselGanttOptions { Cultures = { ["en"] = GanttTexts.English with { DateForms = ["yyyy年M月d日"] } } };

        Assert.Null(TextFormats.ReadDate("2025年11月5日", options.LanguageFor(CultureInfo.GetCultureInfo("en-US")), Reference, out var date));
        Assert.Equal(new DateOnly(2025, 11, 5), date);
        Assert.NotNull(TextFormats.ReadDate("2025年11月5日", English, Reference, out _));
    }

    [Fact]
    public void LagsDurationsAndProgressAreReadAfterTheWidthStep()
    {
        Assert.Null(TextFormats.ReadLag("＋３日", Japanese, out var lag));
        Assert.Null(TextFormats.ReadLag("ー２暦日", Japanese, out var lead));
        Assert.Null(TextFormats.ReadDuration("１２日", Japanese, GanttDurationUnit.WorkingDays, out var days, out _));
        Assert.Null(TextFormats.ReadProgress("５０％", Japanese, out var progress));

        Assert.Equal((new GanttLag(3), new GanttLag(-2, GanttLagUnit.CalendarDays), 12.0, 50), (lag, lead, days, progress));
    }

    [Fact]
    public void UnitsAreWholePercentsOfZeroOrMore()
    {
        Assert.Null(TextFormats.ReadUnits("５０％", Japanese, out var half));
        Assert.Null(TextFormats.ReadUnits(" 300 ", English, out var team));
        Assert.Null(TextFormats.ReadUnits("0%", English, out var none));

        Assert.Equal((50, 300, 0), (half, team, none));
        Assert.Equal(GanttReasonKind.Unreadable, TextFormats.ReadUnits("12.5%", English, out _)?.Kind);
        Assert.Equal(GanttReasonKind.Unreadable, TextFormats.ReadUnits("-10%", English, out _)?.Kind);
        Assert.Equal(GanttReasonKind.Unreadable, TextFormats.ReadUnits("%", English, out _)?.Kind);
    }

    [Fact]
    public void CharacterMapsPairByPositionOrMapAllToOne()
    {
        Assert.Equal("ABCd", new GanttCharacterMap("a-c", "A-C").Convert("abcd"));
        Assert.Equal("xxxd", new GanttCharacterMap("a-c", "x").Convert("abcd"));
        Assert.Equal("a+b", new GanttCharacterMap("-", "+").Convert("a-b"));
    }

    [Fact]
    public void CharacterMapsThatDoNotPairAreRefused()
    {
        Assert.Throws<ArgumentException>(static () => new GanttCharacterMap("abc", "xy"));
        Assert.Throws<ArgumentException>(static () => new GanttCharacterMap("c-a", "x"));
    }

    private static GanttLanguage Language(string culture) => MusselGanttOptions.Default.LanguageFor(CultureInfo.GetCultureInfo(culture));
}

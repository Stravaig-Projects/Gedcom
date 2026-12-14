using System.Text.Json;
using Stravaig.FamilyTreeGenerator.Services;
using Stravaig.Gedcom.Model;

namespace Stravaig.FamilyTreeGenerator.Requests.Handlers.Services;

/// <summary>
/// Writes a GEDCOM date as the standardised date object used in search-index.json:
/// <c>{ "prose", "type", "calendar", "start": {year,month,day}, "end": {year,month,day} }</c>.
/// "start" is the earliest the date can be and "end" the latest; an open bound is omitted.
/// </summary>
public class SearchIndexDateWriter
{
    private readonly IDateRenderer _dateRenderer;

    public SearchIndexDateWriter(IDateRenderer dateRenderer)
    {
        _dateRenderer = dateRenderer;
    }

    public static bool IsWritable(GedcomDateRecord date) =>
        date != null && date.HasCoherentDate;

    /// <summary>Writes the date as a "date" property, if the date is writable.</summary>
    public void WriteProperty(Utf8JsonWriter writer, GedcomDateRecord date)
    {
        if (!IsWritable(date))
            return;
        writer.WritePropertyName("date");
        WriteValue(writer, date);
    }

    /// <summary>Writes the date object as a value (e.g. an array element). The date must be writable.</summary>
    public void WriteValue(Utf8JsonWriter writer, GedcomDateRecord date)
    {
        bool hasFirst = date.Year1.HasValue || date.Month1.HasValue || date.Day1.HasValue;
        bool hasSecond = date.Year2.HasValue || date.Month2.HasValue || date.Day2.HasValue;

        var (type, startIsFirst, endIsFirst, hasStart, hasEnd) = Classify(date.Type, hasFirst, hasSecond);

        writer.WriteStartObject();
        writer.WriteString("prose", _dateRenderer.RenderAsProse(date));
        writer.WriteString("type", type);
        writer.WriteString("calendar", (hasFirst ? date.Calendar1 : date.Calendar2).ToString().ToLowerInvariant());

        if (hasStart)
            WritePart(writer, "start", date, startIsFirst);
        if (hasEnd)
            WritePart(writer, "end", date, endIsFirst);

        writer.WriteEndObject();
    }

    private static (string type, bool startIsFirst, bool endIsFirst, bool hasStart, bool hasEnd) Classify(
        DateType dateType, bool hasFirst, bool hasSecond)
    {
        switch (dateType)
        {
            case DateType.Range:
                if (hasFirst && hasSecond) return ("between", true, false, true, true);
                if (hasFirst) return ("after", true, false, true, false);
                return ("before", false, false, false, true);
            case DateType.Period:
                if (hasFirst && hasSecond) return ("fromTo", true, false, true, true);
                if (hasFirst) return ("from", true, false, true, false);
                return ("to", false, false, false, true);
            default:
                // Single (point) dates: the start and end are the same.
                return (PointType(dateType), true, true, hasFirst, hasFirst);
        }
    }

    private static string PointType(DateType dateType) => dateType switch
    {
        DateType.Date => "date",
        DateType.Interpreted => "interpreted",
        DateType.ApproximatedAbout => "about",
        DateType.ApproximatedCalculated => "calculated",
        DateType.ApproximatedEstimated => "estimated",
        _ => "unknown",
    };

    private static void WritePart(Utf8JsonWriter writer, string name, GedcomDateRecord date, bool first)
    {
        int? year = first ? date.Year1 : date.Year2;
        int? month = first ? date.Month1 : date.Month2;
        int? day = first ? date.Day1 : date.Day2;

        writer.WritePropertyName(name);
        writer.WriteStartObject();
        if (year.HasValue) writer.WriteNumber("year", year.Value);
        if (month.HasValue) writer.WriteNumber("month", month.Value);
        if (day.HasValue) writer.WriteNumber("day", day.Value);
        writer.WriteEndObject();
    }
}

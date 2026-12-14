using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using Stravaig.Gedcom.Model;

namespace Stravaig.FamilyTreeGenerator.Requests.Handlers.Services;

/// <summary>
/// Writes a GEDCOM place as the place object used in search-index.json:
/// <c>{ "fullPlace": "St. Mary's, Paisley, Scotland", "placeParts": ["st marys", "paisley", "scotland"] }</c>.
/// </summary>
public static class SearchIndexPlaceWriter
{
    // Letters that Unicode normalisation does not decompose into a base letter plus accent.
    private static readonly Dictionary<char, string> SpecialLetters = new()
    {
        ['æ'] = "ae", ['ø'] = "o", ['œ'] = "oe", ['ß'] = "ss", ['þ'] = "th",
        ['ð'] = "d", ['đ'] = "d", ['ł'] = "l", ['ı'] = "i",
    };

    /// <summary>Writes the place as a "place" property, if there is a place.</summary>
    public static void WriteProperty(Utf8JsonWriter writer, GedcomPlaceRecord place)
    {
        if (place == null)
            return;
        writer.WritePropertyName("place");
        WriteValue(writer, place.Name);
    }

    public static void WriteValue(Utf8JsonWriter writer, string placeName)
    {
        writer.WriteStartObject();
        writer.WriteString("fullPlace", FullPlace(placeName));
        writer.WritePropertyName("placeParts");
        writer.WriteStartArray();
        foreach (var part in PlaceParts(placeName))
            writer.WriteStringValue(part);
        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    /// <summary>
    /// The place as recorded (case, accents and punctuation kept), with empty
    /// comma-separated parts removed and each part trimmed.
    /// </summary>
    public static string FullPlace(string placeName) =>
        string.Join(", ", SplitParts(placeName));

    /// <summary>
    /// The comma-separated parts of the place, lower-cased, with accents and
    /// punctuation removed. Parts that end up empty are dropped.
    /// </summary>
    public static string[] PlaceParts(string placeName) =>
        SplitParts(placeName)
            .Select(NormalisePart)
            .Where(p => p.Length > 0)
            .ToArray();

    public static string NormalisePart(string part)
    {
        var decomposed = part.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (char c in decomposed)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(c);
            if (category == UnicodeCategory.NonSpacingMark)
                continue; // accent
            if (SpecialLetters.TryGetValue(c, out var replacement))
                sb.Append(replacement);
            else if (char.IsLetterOrDigit(c))
                sb.Append(c);
            else if (char.IsWhiteSpace(c) || category == UnicodeCategory.DashPunctuation || c == '/')
                sb.Append(' '); // word separators: "Stow-on-the-Wold" -> "stow on the wold"
            // any other punctuation or symbol is dropped: "St. Mary's" -> "st marys"
        }

        return string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Normalize(NormalizationForm.FormC);
    }

    private static IEnumerable<string> SplitParts(string placeName) =>
        (placeName ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

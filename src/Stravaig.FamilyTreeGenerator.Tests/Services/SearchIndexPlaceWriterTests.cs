using System.IO;
using System.Text;
using System.Text.Json;
using NUnit.Framework;
using Stravaig.FamilyTreeGenerator.Requests.Handlers.Services;

namespace Stravaig.FamilyTreeGenerator.Tests.Services;

[TestFixture]
public class SearchIndexPlaceWriterTests
{
    [Test]
    [TestCase("Paisley, Renfrewshire, Scotland", ExpectedResult = "Paisley, Renfrewshire, Scotland")]
    [TestCase("Paisley,, Renfrewshire, , Scotland", ExpectedResult = "Paisley, Renfrewshire, Scotland")]
    [TestCase(" ,St. Mary's,Paisley  , Scotland,", ExpectedResult = "St. Mary's, Paisley, Scotland")]
    [TestCase("Málaga, España", ExpectedResult = "Málaga, España")]
    [TestCase("", ExpectedResult = "")]
    public string FullPlaceKeepsCaseAccentsAndPunctuation(string placeName) =>
        SearchIndexPlaceWriter.FullPlace(placeName);

    [Test]
    [TestCase("Paisley, Renfrewshire, Scotland", ExpectedResult = "paisley|renfrewshire|scotland")]
    [TestCase("Paisley,, Renfrewshire, , Scotland", ExpectedResult = "paisley|renfrewshire|scotland")]
    [TestCase("St. Mary's, Paisley", ExpectedResult = "st marys|paisley")]
    [TestCase("Stow-on-the-Wold, England", ExpectedResult = "stow on the wold|england")]
    [TestCase("Málaga, España", ExpectedResult = "malaga|espana")]
    [TestCase("Müller Straße, Zürich", ExpectedResult = "muller strasse|zurich")]
    [TestCase("Tromsø, Norge", ExpectedResult = "tromso|norge")]
    [TestCase("12 High St., (old parish), ?", ExpectedResult = "12 high st|old parish")]
    [TestCase("", ExpectedResult = "")]
    public string PlacePartsAreLowerCaseWithoutAccentsOrPunctuation(string placeName) =>
        string.Join("|", SearchIndexPlaceWriter.PlaceParts(placeName));

    [Test]
    public void WritesPlaceObject()
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
            SearchIndexPlaceWriter.WriteValue(writer, "St. Mary's,, Paisley");

        var json = JsonDocument.Parse(Encoding.UTF8.GetString(stream.ToArray())).RootElement;
        Assert.That(json.GetProperty("fullPlace").GetString(), Is.EqualTo("St. Mary's, Paisley"));
        var parts = json.GetProperty("placeParts");
        Assert.That(parts.GetArrayLength(), Is.EqualTo(2));
        Assert.That(parts[0].GetString(), Is.EqualTo("st marys"));
        Assert.That(parts[1].GetString(), Is.EqualTo("paisley"));
    }
}

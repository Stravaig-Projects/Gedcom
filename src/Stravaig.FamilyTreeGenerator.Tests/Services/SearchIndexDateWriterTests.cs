using System.IO;
using System.Text;
using System.Text.Json;
using NUnit.Framework;
using Stravaig.FamilyTreeGenerator.Requests.Handlers.Services;
using Stravaig.FamilyTreeGenerator.Services;
using Stravaig.Gedcom;
using Stravaig.Gedcom.Extensions;
using Stravaig.Gedcom.Model;

namespace Stravaig.FamilyTreeGenerator.Tests.Services;

[TestFixture]
public class SearchIndexDateWriterTests
{
    private GedcomDatabase _database;
    private SearchIndexDateWriter _writer;

    [SetUp]
    public void SetUp()
    {
        _database = new GedcomDatabase();
        _writer = new SearchIndexDateWriter(new DateRenderer());
    }

    [Test]
    [TestCase("3 MAR 1850", "date", "1850-3-3", "1850-3-3")]
    [TestCase("MAR 1850", "date", "1850-3-", "1850-3-")]
    [TestCase("1850", "date", "1850--", "1850--")]
    [TestCase("ABT 1850", "about", "1850--", "1850--")]
    [TestCase("CAL 1850", "calculated", "1850--", "1850--")]
    [TestCase("EST 1850", "estimated", "1850--", "1850--")]
    [TestCase("BEF 1855", "before", null, "1855--")]
    [TestCase("AFT 1850", "after", "1850--", null)]
    [TestCase("BET 1850 AND 1855", "between", "1850--", "1855--")]
    [TestCase("BET MAR 1850 AND 4 JUN 1855", "between", "1850-3-", "1855-6-4")]
    [TestCase("FROM 1850 TO 1860", "fromTo", "1850--", "1860--")]
    [TestCase("FROM 1850", "from", "1850--", null)]
    [TestCase("TO 1860", "to", null, "1860--")]
    public void WritesTypeAndBounds(string gedcomDate, string expectedType, string expectedStart, string expectedEnd)
    {
        var json = Write(gedcomDate);

        Assert.That(json.GetProperty("type").GetString(), Is.EqualTo(expectedType));
        Assert.That(json.GetProperty("calendar").GetString(), Is.EqualTo("gregorian"));
        Assert.That(Bound(json, "start"), Is.EqualTo(expectedStart));
        Assert.That(Bound(json, "end"), Is.EqualTo(expectedEnd));
    }

    [Test]
    public void WritesProse()
    {
        var json = Write("BET 1850 AND 1855");
        Assert.That(json.GetProperty("prose").GetString(), Is.EqualTo("between 1850 and 1855"));
        Assert.That(json.TryGetProperty("date", out _), Is.False);
    }

    [Test]
    public void WritesNonGregorianCalendar()
    {
        var json = Write("@#DJULIAN@ 1 FEB 1700");
        Assert.That(json.GetProperty("calendar").GetString(), Is.EqualTo("julian"));
        Assert.That(Bound(json, "start"), Is.EqualTo("1700-2-1"));
    }

    [Test]
    public void PhraseDateIsNotWritable()
    {
        Assert.That(SearchIndexDateWriter.IsWritable(GetDateRecord("(sometime in the spring)")), Is.False);
        Assert.That(SearchIndexDateWriter.IsWritable(null), Is.False);
    }

    private static string Bound(JsonElement json, string name)
    {
        if (!json.TryGetProperty(name, out var bound))
            return null;
        string Part(string p) => bound.TryGetProperty(p, out var v) ? v.GetInt32().ToString() : "";
        return $"{Part("year")}-{Part("month")}-{Part("day")}";
    }

    private JsonElement Write(string gedcomDate)
    {
        var date = GetDateRecord(gedcomDate);
        Assert.That(SearchIndexDateWriter.IsWritable(date), Is.True);

        using var stream = new MemoryStream();
        using (var jsonWriter = new Utf8JsonWriter(stream))
            _writer.WriteValue(jsonWriter, date);

        return JsonDocument.Parse(Encoding.UTF8.GetString(stream.ToArray())).RootElement.Clone();
    }

    private GedcomDateRecord GetDateRecord(string date)
    {
        var line = $"0 DATE {date}".AsGedcomLine();
        var record = new GedcomRecord(line);
        return new GedcomDateRecord(record, _database);
    }
}

using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Json;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Infrastructure;

/// <summary>How members of the panel's JSON objects are read when the panel is loose about their type.</summary>
public sealed class CwpJsonTests
{
    /// <summary>Parses an object for a test.</summary>
    /// <param name="json">The JSON text.</param>
    /// <returns>The root element, a standalone copy that needs no document to stay alive.</returns>
    private static JsonElement Parse(string json)
    {
        return JsonSerializer.Deserialize<JsonElement>(json);
    }

    /// <summary>A text member is read, and a missing or non text member is null.</summary>
    [Fact]
    public void ReadString_ReadsTextOnly()
    {
        var entry = Parse("""{"a":"x","b":1}""");

        CwpJson.ReadString(entry, "a").Should().Be("x");
        CwpJson.ReadString(entry, "b").Should().BeNull();
        CwpJson.ReadString(entry, "c").Should().BeNull();
    }

    /// <summary>A whole number is read from a number or from text, and a negative, fractional or word value is null.</summary>
    [Fact]
    public void ReadWholeNumber_ReadsNumbersAndNumericText()
    {
        var entry = Parse("""{"a":5,"b":"7","c":-1,"d":1.5,"e":"unlimited","f":"-2","g":true}""");

        CwpJson.ReadWholeNumber(entry, "a").Should().Be(5);
        CwpJson.ReadWholeNumber(entry, "b").Should().Be(7);
        foreach (var name in new[] { "c", "d", "e", "f", "g", "missing" })
        {
            CwpJson.ReadWholeNumber(entry, name).Should().BeNull(name);
        }
    }
}

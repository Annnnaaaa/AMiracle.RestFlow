using AMiracle.RestFlow.Gen.Core.Internal;
using FluentAssertions;
using Xunit;

namespace AMiracle.RestFlow.Gen.Tests;

public class NamesTests
{
    [Theory]
    // Ordinary camelCase / snake_case / kebab-case humps.
    [InlineData("listPets", "ListPets")]
    [InlineData("pet_id", "PetId")]
    [InlineData("pet-status", "PetStatus")]
    [InlineData("Pet", "Pet")]
    // Acronym runs: the trailing capital belongs to the following word, not the acronym.
    [InlineData("HTTPServer", "HttpServer")]
    [InlineData("XMLHttpRequest", "XmlHttpRequest")]
    [InlineData("IOSDevice", "IosDevice")]
    // A run with nothing after it stays one word.
    [InlineData("ID", "Id")]
    [InlineData("URL", "Url")]
    // Digits end a word too.
    [InlineData("OAuth2Token", "OAuth2Token")]
    [InlineData("V2API", "V2Api")]
    public void Pascal_splits_words(string input, string expected)
        => Names.Pascal(input).Should().Be(expected);

    [Theory]
    [InlineData("HTTPServer", "httpServer")]
    [InlineData("pet_id", "petId")]
    [InlineData("class", "@class")]
    public void Camel_splits_words_and_escapes_keywords(string input, string expected)
        => Names.Camel(input).Should().Be(expected);
}

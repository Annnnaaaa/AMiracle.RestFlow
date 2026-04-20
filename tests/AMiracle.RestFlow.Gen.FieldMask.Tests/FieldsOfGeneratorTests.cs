using System.Text.Json.Serialization;
using AMiracle.RestFlow.FieldMask;
using FluentAssertions;
using Xunit;

namespace AMiracle.RestFlow.Gen.FieldMask.Tests;

// Fixture records for the source generator to scan.

[GenerateFieldsOf]
public record Pet(long Id, string Name, string? Description = null);

[GenerateFieldsOf]
public record Owner
{
    public required string Id { get; init; }

    [JsonPropertyName("full_name")]
    public required string FullName { get; init; }
}

public class FieldsOfGeneratorTests
{
    [Fact]
    public void Emits_constants_for_annotated_record()
    {
        FieldsOf.Pet.Id.Should().Be("Id");
        FieldsOf.Pet.Name.Should().Be("Name");
        FieldsOf.Pet.Description.Should().Be("Description");
    }

    [Fact]
    public void Honors_JsonPropertyName_for_wire_name()
    {
        FieldsOf.Owner.Id.Should().Be("Id");
        FieldsOf.Owner.FullName.Should().Be("full_name");
    }

    [Fact]
    public void Generated_constants_compose_with_FieldMask()
    {
        var mask = FieldMask<Pet>.Create()
            .Include(FieldsOf.Pet.Name)
            .Include(FieldsOf.Pet.Description);

        mask.Paths.Should().Equal("Name", "Description");
    }
}

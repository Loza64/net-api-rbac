using Module.Application.Common;

namespace Module.Test.Unit;

public class SortOrderTests
{
    public static TheoryData<string[]?> EmptySorts => new()
    {
        null,
        Array.Empty<string>(),
        new[] { "" },
        new[] { "   " }
    };

    [Theory]
    [Trait("Category", "boundary")]
    [MemberData(nameof(EmptySorts))]
    public void Parse_uses_the_default_field_ascending_when_no_sort_is_given(string[]? sort)
    {
        var order = SortOrder.Parse(sort, "createdAt");

        Assert.Equal(new SortOrder("createdAt", false), order);
    }

    [Theory]
    [Trait("Category", "positive")]
    [InlineData("name", "name", false)]
    [InlineData("name,asc", "name", false)]
    [InlineData("name,desc", "name", true)]
    [InlineData("name, DESC", "name", true)]
    [InlineData(" level , desc ", "level", true)]
    public void Parse_reads_the_field_and_direction(string value, string expectedBy, bool expectedDescending)
    {
        var order = SortOrder.Parse([value], "id");

        Assert.Equal(new SortOrder(expectedBy, expectedDescending), order);
    }

    [Fact]
    [Trait("Category", "boundary")]
    public void Parse_only_uses_the_first_sort_value()
    {
        var order = SortOrder.Parse(["email,desc", "name,asc"], "id");

        Assert.Equal(new SortOrder("email", true), order);
    }

    [Fact]
    [Trait("Category", "positive")]
    public void Is_compares_the_field_ignoring_case()
    {
        var order = SortOrder.Parse(["Title,desc"], "name");

        Assert.True(order.Is("title"));
        Assert.False(order.Is("name"));
    }
}

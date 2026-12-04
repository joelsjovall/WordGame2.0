using WordGame.Application.Accounts;

namespace WordGame.Application.Tests;

public sealed class DisplayNamesTests
{
    [Theory]
    [InlineData("Ada")]
    [InlineData("Åsa Öberg")]
    [InlineData("word_smith-2.0")]
    [InlineData("  Trimmed Name  ")]
    public void AcceptsNamesFromThePolicy(string name) => Assert.True(DisplayNames.IsValid(name));

    [Theory]
    [InlineData(null)]
    [InlineData("Al")]
    [InlineData("A name that is far too long")]
    [InlineData("two  spaces")]
    [InlineData("_leading")]
    [InlineData("trailing.")]
    [InlineData("<script>")]
    [InlineData("admin")]
    [InlineData("Ad.Min")]
    [InlineData("Guest_4821")]
    [InlineData("WordGame Support")]
    [InlineData("Moderator1")]
    public void RejectsInvalidOrReservedNames(string? name) => Assert.False(DisplayNames.IsValid(name));

    [Fact]
    public void NormalizationIsCaseAndCompatibilityInsensitive() =>
        Assert.Equal(DisplayNames.Normalize("ＡＤＡ"), DisplayNames.Normalize(" ada "));
}

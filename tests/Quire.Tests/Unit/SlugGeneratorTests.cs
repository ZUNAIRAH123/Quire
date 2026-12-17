using Quire.Web.Services;

namespace Quire.Tests.Unit;

public class SlugGeneratorTests
{
    [Theory]
    [InlineData("Pens and Ink", "pens-and-ink")]
    [InlineData("  Café Notebook, A5!  ", "cafe-notebook-a5")]
    [InlineData("C6 -- Envelopes", "c6-envelopes")]
    [InlineData("!!!", "item")]
    public void Names_become_readable_web_addresses(string name, string slug) =>
        Assert.Equal(slug, SlugGenerator.Create(name));
}

using SmartBar.Domain.Features.Catalog.Entities;

namespace SmartBar.Domain.Tests.Features.Catalog.Entities;

public class CategoryTests
{
    [Fact]
    public void Create_TrimsTheName()
    {
        var category = Category.Create("  Bières  ", "Locales");

        Assert.NotEqual(Guid.Empty, category.Id);
        Assert.Equal("Bières", category.Name);
        Assert.Equal("Locales", category.Description);
    }

    [Fact]
    public void Create_WithoutDescription_IsAllowed()
        => Assert.Null(Category.Create("Bières").Description);

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_BlankName_Throws(string name)
        => Assert.Throws<ArgumentException>(() => Category.Create(name));

    [Fact]
    public void Create_NullName_Throws()
        => Assert.Throws<ArgumentNullException>(() => Category.Create(null!));

    [Fact]
    public void Update_TrimsTheNameAndReplacesTheDescription()
    {
        var category = Category.Create("Bières", "Locales");

        category.Update(" Boissons ", null);

        Assert.Equal("Boissons", category.Name);
        Assert.Null(category.Description);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Update_BlankName_ThrowsAndKeepsTheName(string name)
    {
        var category = Category.Create("Bières");

        Assert.Throws<ArgumentException>(() => category.Update(name, null));
        Assert.Equal("Bières", category.Name);
    }
}

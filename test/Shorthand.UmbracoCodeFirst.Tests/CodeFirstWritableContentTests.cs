using Shorthand.UmbracoCodeFirst.Contracts;
using Shorthand.UmbracoCodeFirst.Editing;

namespace Shorthand.UmbracoCodeFirst.Tests;

public class CodeFirstWritableContentTests {
    private readonly ICodeFirstContentValues _values = A.Fake<ICodeFirstContentValues>();

    [Fact]
    public void Title_InvariantProperty_WritesWithoutCulture() {
        // Arrange
        var writable = CreateWritable("en-US");

        // Act
        writable.Title = "Hello";

        // Assert
        A.CallTo(() => _values.SetValue("title", "Hello", null, null)).MustHaveHappenedOnceExactly();
    }

    [Fact]
    public void Heading_VariantProperty_WritesInWritableCulture() {
        // Arrange
        var writable = CreateWritable("sv-SE");

        // Act
        writable.Heading = "Hej";

        // Assert
        A.CallTo(() => _values.SetValue("heading", "Hej", "sv-SE", null)).MustHaveHappenedOnceExactly();
    }

    [Fact]
    public void Heading_VariantPropertyWithoutCulture_Throws() {
        // Arrange
        var writable = CreateWritable(null);

        // Act & Assert
        Should.Throw<InvalidOperationException>(() => writable.Heading = "Hej")
            .Message.ShouldContain("heading", Case.Sensitive);
        A.CallTo(() => _values.SetValue(A<string>._, A<object?>._, A<string?>._, A<string?>._)).MustNotHaveHappened();
    }

    [Fact]
    public void Name_InvariantContentType_IgnoresCulture() {
        // Arrange
        A.CallTo(() => _values.VariesByCulture).Returns(false);
        var writable = CreateWritable("en-US");

        // Act
        writable.Name = "Page";

        // Assert
        A.CallTo(() => _values.SetName("Page", null)).MustHaveHappenedOnceExactly();
    }

    [Fact]
    public void Name_VariantContentType_UsesWritableCulture() {
        // Arrange
        A.CallTo(() => _values.VariesByCulture).Returns(true);
        A.CallTo(() => _values.GetName("en-US")).Returns("Page");
        var writable = CreateWritable("en-US");

        // Act
        var name = writable.Name;

        // Assert
        name.ShouldBe("Page");
    }

    [Fact]
    public void Name_VariantContentTypeWithoutCulture_Throws() {
        // Arrange
        A.CallTo(() => _values.VariesByCulture).Returns(true);
        var writable = CreateWritable(null);

        // Act & Assert
        Should.Throw<InvalidOperationException>(() => writable.Name);
    }

    [Fact]
    public void GetHeading_ExplicitCulture_ReadsThatCulture() {
        // Arrange
        A.CallTo(() => _values.GetValue<string>("heading", "da-DK", null)).Returns("Hej");
        var writable = CreateWritable(null);

        // Act
        var heading = writable.GetHeading("da-DK");

        // Assert
        heading.ShouldBe("Hej");
    }

    private TestWritable CreateWritable(string? culture) =>
        new(_values, culture);

    // Shaped like a generated Writable model.
    private sealed class TestWritable : CodeFirstWritableContent {
        public TestWritable(ICodeFirstContentValues values, string? culture)
            : base(values, culture) {
        }

        public string? Title {
            get => GetValue<string>("title", false);
            set => SetValue("title", value, false);
        }

        public string? Heading {
            get => GetValue<string>("heading", true);
            set => SetValue("heading", value, true);
        }

        public string? GetHeading(string? culture) =>
            GetValue<string>("heading", culture, null);
    }
}

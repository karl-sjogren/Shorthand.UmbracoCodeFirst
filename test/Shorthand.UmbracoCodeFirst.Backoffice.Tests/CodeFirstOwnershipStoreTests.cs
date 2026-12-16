using System.Text.Json;
using Shorthand.UmbracoCodeFirst.Backoffice.Synchronization;
using Umbraco.Cms.Core.Services;

namespace Shorthand.UmbracoCodeFirst.Backoffice.Tests;

public class CodeFirstOwnershipStoreTests {
    [Fact]
    public void Set_PersistsDocumentTypeOwnershipOutsideTheDocumentTypeDescription() {
        // Arrange
        var keyValueService = A.Fake<IKeyValueService>();
        var store = new CodeFirstOwnershipStore(keyValueService);

        // Act
        store.Set("productPage", Guid.Parse("11111111-1111-1111-1111-111111111111"), ["article"]);

        // Assert
        A.CallTo(() => keyValueService.SetValue(
                "shorthand.umbraco-codefirst:content-type:productPage",
                A<string>._))
            .MustHaveHappenedOnceExactly();
        A.CallTo(() => keyValueService.SetValue(
                "shorthand.umbraco-codefirst:content-type:productPage",
                JsonSerializer.Serialize(new CodeFirstDocumentTypeOwnership(
                    Guid.Parse("11111111-1111-1111-1111-111111111111"),
                    "productPage",
                    new[] { "article" }))))
            .MustHaveHappenedOnceExactly();
    }

    [Fact]
    public void Get_IgnoresOwnershipForAnotherDocumentTypeKey() {
        // Arrange
        var keyValueService = A.Fake<IKeyValueService>();
        A.CallTo(() => keyValueService.GetValue(
                "shorthand.umbraco-codefirst:content-type:productPage"))
            .Returns(JsonSerializer.Serialize(new CodeFirstDocumentTypeOwnership(
                Guid.Parse("11111111-1111-1111-1111-111111111111"),
                "productPage",
                ["article"])));
        var store = new CodeFirstOwnershipStore(keyValueService);

        // Act
        var result = store.Get(
            "productPage",
            Guid.Parse("22222222-2222-2222-2222-222222222222"));

        // Assert
        result.ShouldBeNull();
    }

    [Fact]
    public void FindByKey_RecordWithMatchingKey_ReturnsIt() {
        // Arrange
        var keyValueService = A.Fake<IKeyValueService>();
        A.CallTo(() => keyValueService.FindByKeyPrefix("shorthand.umbraco-codefirst:content-type:"))
            .Returns(new Dictionary<string, string?> {
                ["shorthand.umbraco-codefirst:content-type:oldPage"] = "",
                ["shorthand.umbraco-codefirst:content-type:article"] = Serialize("22222222-2222-2222-2222-222222222222", "article"),
                ["shorthand.umbraco-codefirst:content-type:productPage"] = Serialize("11111111-1111-1111-1111-111111111111", "productPage")
            });
        var store = new CodeFirstOwnershipStore(keyValueService);

        // Act
        var result = store.FindByKey(Guid.Parse("11111111-1111-1111-1111-111111111111"));

        // Assert
        result.ShouldNotBeNull().Alias.ShouldBe("productPage");
    }

    [Fact]
    public void FindByKey_NoRecordWithKey_ReturnsNull() {
        // Arrange
        var keyValueService = A.Fake<IKeyValueService>();
        A.CallTo(() => keyValueService.FindByKeyPrefix(A<string>._))
            .Returns(new Dictionary<string, string?> {
                ["shorthand.umbraco-codefirst:content-type:article"] = Serialize("22222222-2222-2222-2222-222222222222", "article")
            });
        var store = new CodeFirstOwnershipStore(keyValueService);

        // Act
        var result = store.FindByKey(Guid.Parse("11111111-1111-1111-1111-111111111111"));

        // Assert
        result.ShouldBeNull();
    }

    [Fact]
    public void Remove_ClearsTheRecordForTheAlias() {
        // Arrange
        var keyValueService = A.Fake<IKeyValueService>();
        var store = new CodeFirstOwnershipStore(keyValueService);

        // Act
        store.Remove("productPage");

        // Assert
        A.CallTo(() => keyValueService.SetValue("shorthand.umbraco-codefirst:content-type:productPage", string.Empty))
            .MustHaveHappenedOnceExactly();
    }

    private static string Serialize(string key, string alias) =>
        JsonSerializer.Serialize(new CodeFirstDocumentTypeOwnership(Guid.Parse(key), alias, []));
}

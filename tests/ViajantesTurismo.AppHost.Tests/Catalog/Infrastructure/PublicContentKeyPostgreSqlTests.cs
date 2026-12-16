using SharedKernel.Results;
using Microsoft.EntityFrameworkCore;
using SharedKernel.Npgsql.Testing;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Domain.PublicContent;
using ViajantesTurismo.Catalog.Infrastructure;
using ViajantesTurismo.Catalog.Infrastructure.PublicContent;

namespace ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure;

/// <summary>Protects typed content identity against the actual PostgreSQL schema and converter.</summary>
[TestScope(TestScope.Integration)]
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
public sealed class PublicContentKeyPostgreSqlTests(HostedTestFixture shared)
{
    [Theory]
    [InlineData(" Home.Hero ", "HOME.HERO")]
    [InlineData("home.i\u0307", "HOME.I\u0307")]
    public async Task Keys_round_trip_through_the_existing_column_and_match_canonical_lookups(string input, string expected)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var dbContext = new CatalogDbContextDesignTimeFactory().CreateDbContext([]);
        dbContext.Database.SetConnectionString(database.ConnectionString);
        await dbContext.Database.MigrateAsync(ct);
        var enUs = PublicContentVariant.Create(PublicContentCultures.EnglishUnitedStates, "Welcome", "Tour information", null, null, null, false).Value;
        var ptBr = PublicContentVariant.Create(PublicContentCultures.PortugueseBrazil, "Welcome", "Tour information", null, null, null, false).Value;
        var content = EditablePublicContent.Create(Guid.CreateVersion7(), input, PublicContentCultures.EnglishUnitedStates, [enUs, ptBr]).Value;
        var store = new EfPublicContentStore(dbContext);
        await store.AddContent(content, ct);
        dbContext.ChangeTracker.Clear();

        // Act
        var loaded = await store.GetContent(input, ct);
        var storedKey = await dbContext.Database.SqlQueryRaw<string>("SELECT \"Key\" AS \"Value\" FROM \"PublicContent\"").SingleAsync(ct);

        // Assert
        loaded.ShouldNotBeNull();
        loaded.Id.ShouldBe(content.Id);
        loaded.ContentKey.ShouldBe(content.ContentKey);
        loaded.Key.ShouldBe(expected);
        storedKey.ShouldBe(expected);
    }

    [Fact]
    public async Task Of_two_racing_creates_with_one_identifier_one_succeeds_and_the_other_is_already_created()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var firstContext = new CatalogDbContextDesignTimeFactory().CreateDbContext([]);
        await using var secondContext = new CatalogDbContextDesignTimeFactory().CreateDbContext([]);
        firstContext.Database.SetConnectionString(database.ConnectionString);
        secondContext.Database.SetConnectionString(database.ConnectionString);
        await firstContext.Database.MigrateAsync(ct);
        var id = Guid.CreateVersion7();
        var enUs = PublicContentVariant.Create(PublicContentCultures.EnglishUnitedStates, "Welcome", "Tour information", null, null, null, false).Value;
        var ptBr = PublicContentVariant.Create(PublicContentCultures.PortugueseBrazil, "Welcome", "Tour information", null, null, null, false).Value;
        var first = EditablePublicContent.Create(id, "home.hero", PublicContentCultures.EnglishUnitedStates, [enUs, ptBr]).Value;
        var second = EditablePublicContent.Create(id, "home.hero", PublicContentCultures.EnglishUnitedStates, [enUs, ptBr]).Value;
        await using var inserts = await TableInsertLock.Take(database.DataSource, ["PublicContent"], ct);

        // Act
        var saves = new[] { new EfPublicContentStore(firstContext).AddContent(first, ct), new EfPublicContentStore(secondContext).AddContent(second, ct) };
        await inserts.WaitForWaiters(2, ct);
        await inserts.Commit(ct);
        var results = await Task.WhenAll(saves);

        // Assert
        results.Where(result => result.IsSuccess).ShouldHaveSingleItem();
        results.Where(result => result.IsFailure).ShouldHaveSingleItem().ErrorDetails.ShouldBe(CreationResults.AlreadyCreated().ErrorDetails);
    }

    [Fact]
    public async Task Of_two_first_saves_of_one_key_one_succeeds_and_the_other_learns_that_the_key_is_in_use()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var firstContext = new CatalogDbContextDesignTimeFactory().CreateDbContext([]);
        await using var secondContext = new CatalogDbContextDesignTimeFactory().CreateDbContext([]);
        firstContext.Database.SetConnectionString(database.ConnectionString);
        secondContext.Database.SetConnectionString(database.ConnectionString);
        await firstContext.Database.MigrateAsync(ct);
        var enUs = PublicContentVariant.Create(PublicContentCultures.EnglishUnitedStates, "Welcome", "Tour information", null, null, null, false).Value;
        var ptBr = PublicContentVariant.Create(PublicContentCultures.PortugueseBrazil, "Welcome", "Tour information", null, null, null, false).Value;
        var first = EditablePublicContent.Create(Guid.CreateVersion7(), "home.hero", PublicContentCultures.EnglishUnitedStates, [enUs, ptBr]).Value;
        var second = EditablePublicContent.Create(Guid.CreateVersion7(), "Home.Hero", PublicContentCultures.EnglishUnitedStates, [enUs, ptBr]).Value;
        await using var inserts = await TableInsertLock.Take(database.DataSource, ["PublicContent"], ct);

        // Act
        var saves = new[] { new EfPublicContentStore(firstContext).AddContent(first, ct), new EfPublicContentStore(secondContext).AddContent(second, ct) };
        await inserts.WaitForWaiters(2, ct);
        await inserts.Commit(ct);
        var results = await Task.WhenAll(saves);
        var stored = await firstContext.PublicContent.AsNoTracking().Select(content => content.Id).ToArrayAsync(ct);

        // Assert
        results.Where(result => result.IsSuccess).ShouldHaveSingleItem();
        results.Where(result => result.IsFailure).ShouldHaveSingleItem().ErrorDetails.ShouldBe(PublicContentErrors.KeyAlreadyUsed().ErrorDetails);
        stored.ShouldHaveSingleItem().ShouldBe(results[0].IsSuccess ? first.Id : second.Id);
    }
}

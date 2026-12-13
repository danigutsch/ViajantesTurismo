using SharedKernel.BuildingBlocks;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Tours.Settings;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Tours;

/// <summary>Protects the company-wide choices for new tours.</summary>
[TestScope(TestScope.Unit)]
public sealed class UpdateTourSettingsCommandHandlerTests
{
    private readonly InMemoryTourSettingsStore _store = new();
    private readonly FakeUnitOfWork _unitOfWork = new();

    [Fact]
    public async Task The_first_choice_creates_the_settings_and_later_choices_change_them()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var handler = new UpdateTourSettingsCommandHandler(_store, _unitOfWork);

        // Act
        var first = await handler.Handle(new UpdateTourSettingsCommand("BRL"), ct);
        var created = _store.Stored.ShouldNotBeNull();
        var second = await handler.Handle(new UpdateTourSettingsCommand("USD"), ct);

        // Assert
        first.IsSuccess.ShouldBeTrue();
        second.IsSuccess.ShouldBeTrue();
        _store.Stored.ShouldBeSameAs(created);
        created.DefaultCurrency.ShouldBe(Currency.Usd);
        _unitOfWork.SaveEntitiesCallCount.ShouldBe(2);
    }

    [Theory]
    [InlineData("JPY")]
    [InlineData("Euro")]
    [InlineData("")]
    public async Task A_currency_no_tour_can_be_priced_in_is_refused(string code)
    {
        // Arrange
        var handler = new UpdateTourSettingsCommandHandler(_store, _unitOfWork);

        // Act
        var result = await handler.Handle(new UpdateTourSettingsCommand(code), TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["defaultCurrency"]);
        _unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }
}

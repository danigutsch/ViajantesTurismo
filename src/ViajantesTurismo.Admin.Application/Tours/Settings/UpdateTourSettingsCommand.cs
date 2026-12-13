using SharedKernel.Mediator;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Application.Tours.Settings;

/// <summary>Changes the company-wide choices for new tours.</summary>
/// <param name="DefaultCurrency">The ISO 4217 code of the currency a new tour starts with.</param>
public sealed record UpdateTourSettingsCommand(string DefaultCurrency) : ICommand<Result>;

using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain;

namespace ViajantesTurismo.Admin.Application.Staff;

/// <summary>Creates the initial staff member on the first Admin sign-in and saves it with its audit entry.</summary>
public sealed class EnsureInitialStaffMemberCommandHandler(StaffingReader reader, IUnitOfWork unitOfWork)
    : ICommandHandler<EnsureInitialStaffMemberCommand, Result>
{
    /// <inheritdoc />
    public async ValueTask<Result> Handle(EnsureInitialStaffMemberCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        var displayName = NormalizeDisplayName(command.DisplayName);
        _ = await reader.Read(command.ActorId, displayName, ct);
        await unitOfWork.SaveEntities(ct);
        return Result.Ok();
    }

    private static string NormalizeDisplayName(string? displayName)
    {
        var trimmed = displayName?.Trim();
        return string.IsNullOrEmpty(trimmed) || trimmed.Length > AdminDomainLimits.MaxNameLength || trimmed.Any(char.IsControl)
            ? StaffingReader.InitialDisplayName
            : trimmed;
    }
}

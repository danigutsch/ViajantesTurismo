using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using SharedKernel.AspNetCore.Authentication;
using SharedKernel.Mediator;
using SharedKernel.Results;
using SharedKernel.Results.AspNet;
using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Application.Staff;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Api.Staff;

/// <summary>Maps the Admin-managed staff directory that decides whether two-person controls need a second person; only active Admins count.</summary>
internal static class StaffDirectoryEndpoints
{
    private const string NameClaim = "name";
    private const string PreferredUsernameClaim = "preferred_username";

    /// <summary>Registers the staff directory routes; every route requires <see cref="AdminAuthorization.StaffManage" />.</summary>
    /// <param name="app">The Admin API under configuration.</param>
    public static void MapStaffDirectoryEndpoints(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var staff = app.MapStaffGroup();
        staff.MapGet("/", Read)
            .WithAdminMetadata("GetStaffDirectory",
                "Reads every staff member with its role, active members first, and the count of active Admins that two-person controls use.",
                "Gets the staff directory.");
        staff.MapPost("/initial-member", EnsureInitialMember)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .Produces(StatusCodes.Status429TooManyRequests)
            .WithAdminMetadata("EnsureInitialStaffMember",
                "Registers the signed-in Admin as the initial active member when the directory is empty; otherwise changes nothing.",
                "Ensures the initial staff member.");
        staff.MapPost("/", Register)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .Produces(StatusCodes.Status429TooManyRequests)
            .WithAdminMetadata("RegisterStaffMember",
                "Registers a new active staff member by authenticated subject, display name and role. Only an Admin counts toward two-person controls. The change is audited without the name or subject.",
                "Registers a staff member.");
        staff.MapPost("/{id:guid}/role", ChangeRole)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .Produces(StatusCodes.Status429TooManyRequests)
            .WithAdminMetadata("ChangeStaffMemberRole",
                "Changes the role of an active staff member. Giving the Admin role needs the confirmation that the person holds it at the identity provider. The last active Admin cannot lose the role. The change is audited without the name or subject.",
                "Changes a staff member's role.");
        staff.MapPost("/{id:guid}/deactivate", Deactivate)
            .RequireRateLimiting(AdminSecurityBaseline.MutationRateLimitPolicy)
            .Produces(StatusCodes.Status429TooManyRequests)
            .WithAdminMetadata("DeactivateStaffMember",
                "Deactivates a staff member, who then no longer counts as an active approver or satisfies a second-person control. The last active Admin cannot be deactivated. The request names why as a code, which the audit keeps instead of any free text.",
                "Deactivates a staff member.");
    }

    private static async Task<Ok<GetStaffDirectoryDto>> Read([FromServices] IStaffDirectoryQuery query, CancellationToken ct) =>
        TypedResults.Ok(await query.Read(ct));

    private static async Task<Results<NoContent, UnauthorizedHttpResult, Conflict<ProblemDetails>>> EnsureInitialMember(
        [FromServices] ISender sender, HttpContext context, CancellationToken ct)
    {
        var actorId = context.User.GetSubjectId();
        if (string.IsNullOrWhiteSpace(actorId))
        {
            return TypedResults.Unauthorized();
        }

        var displayName = context.User.FindFirst(NameClaim)?.Value ?? context.User.FindFirst(PreferredUsernameClaim)?.Value ?? string.Empty;
        var result = await sender.Send(new EnsureInitialStaffMemberCommand(actorId, displayName), ct);
        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.NoContent(),
            ResultStatus.Conflict => result.ToConflict(),
            _ => throw new InvalidOperationException("Unexpected initial staff member result."),
        };
    }

    private static async Task<Results<Created, UnauthorizedHttpResult, ValidationProblem, Conflict<ProblemDetails>>> Register(
        [FromBody] CreateStaffMemberDto input, [FromServices] ISender sender, HttpContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var actorId = context.User.GetSubjectId();
        if (string.IsNullOrWhiteSpace(actorId))
        {
            return TypedResults.Unauthorized();
        }

        // WHY: A role outside the contract becomes StaffRole.None, which registration rejects as a validation failure.
        var role = Enum.IsDefined(input.Role) ? StaffRoleMappings.Map(input.Role) : default;
        var result = await sender.Send(new RegisterStaffMemberCommand(input.Id, input.SubjectId ?? string.Empty, input.DisplayName ?? string.Empty, role, input.RoleConfirmed, actorId), ct);
        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Created(new Uri($"/api/v1/staff/{result.Value}", UriKind.Relative)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            ResultStatus.Conflict => result.ToConflict(),
            _ => throw new InvalidOperationException("Unexpected staff registration result."),
        };
    }

    private static async Task<Results<NoContent, UnauthorizedHttpResult, ValidationProblem, NotFound<ProblemDetails>, Conflict<ProblemDetails>>> ChangeRole(
        [FromRoute] Guid id, [FromBody] ChangeStaffMemberRoleDto input, [FromServices] ISender sender, HttpContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var actorId = context.User.GetSubjectId();
        if (string.IsNullOrWhiteSpace(actorId))
        {
            return TypedResults.Unauthorized();
        }

        // WHY: A role outside the contract becomes StaffRole.None, which the change rejects as a validation failure.
        var role = Enum.IsDefined(input.Role) ? StaffRoleMappings.Map(input.Role) : default;
        var result = await sender.Send(new ChangeStaffMemberRoleCommand(id, role, input.RoleConfirmed, actorId), ct);
        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.NoContent(),
            ResultStatus.Invalid => result.ToValidationProblem(),
            ResultStatus.NotFound => result.ToNotFound(),
            ResultStatus.Conflict => result.ToConflict(),
            _ => throw new InvalidOperationException("Unexpected staff role change result."),
        };
    }

    private static async Task<Results<NoContent, UnauthorizedHttpResult, ValidationProblem, NotFound<ProblemDetails>, Conflict<ProblemDetails>>> Deactivate(
        [FromRoute] Guid id, [FromBody] DeactivateStaffMemberDto input, [FromServices] ISender sender, HttpContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var actorId = context.User.GetSubjectId();
        if (string.IsNullOrWhiteSpace(actorId))
        {
            return TypedResults.Unauthorized();
        }

        // WHY: A reason outside the contract becomes StaffDeactivationReason.None, which the deactivation rejects as a validation failure.
        var reason = Enum.IsDefined(input.Reason) ? StaffDeactivationReasonMappings.Map(input.Reason) : default;
        var result = await sender.Send(new DeactivateStaffMemberCommand(id, actorId, reason), ct);
        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.NoContent(),
            ResultStatus.Invalid => result.ToValidationProblem(),
            ResultStatus.NotFound => result.ToNotFound(),
            ResultStatus.Conflict => result.ToConflict(),
            _ => throw new InvalidOperationException("Unexpected staff deactivation result."),
        };
    }
}

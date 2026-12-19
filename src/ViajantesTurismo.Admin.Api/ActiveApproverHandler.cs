using Microsoft.AspNetCore.Authorization;
using SharedKernel.AspNetCore.Authentication;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Api;

/// <summary>Succeeds when the directory is empty or lists the caller as an active Admin.</summary>
/// <param name="store">The staff directory.</param>
internal sealed class ActiveApproverHandler(IStaffDirectoryStore store) : AuthorizationHandler<ActiveApproverRequirement>
{
    /// <inheritdoc />
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, ActiveApproverRequirement requirement)
    {
        ArgumentNullException.ThrowIfNull(context);

        var ct = (context.Resource as HttpContext)?.RequestAborted ?? CancellationToken.None;
        var subjectId = context.User.GetSubjectId();
        if (string.IsNullOrWhiteSpace(subjectId))
        {
            // WHY: A token without a subject is not a caller to look up; each endpoint answers it as unauthorized.
            context.Succeed(requirement);
            return;
        }

        if (await store.GetDirectory(ct) is null)
        {
            context.Succeed(requirement);
            return;
        }

        var approvers = await store.GetActiveApproverSubjects(ct);
        if (approvers.Contains(subjectId, StringComparer.Ordinal))
        {
            context.Succeed(requirement);
        }
    }
}

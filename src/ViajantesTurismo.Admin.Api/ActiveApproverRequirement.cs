using Microsoft.AspNetCore.Authorization;

namespace ViajantesTurismo.Admin.Api;

/// <summary>
/// Requires the caller to be an active Admin in the staff directory, besides holding the permission. A provider Admin who was never
/// listed, or was deactivated, cannot make a decision that the directory's approver count governs. An empty directory passes, so
/// the first Admin can register as the initial member.
/// </summary>
internal sealed class ActiveApproverRequirement : IAuthorizationRequirement
{
}

using Microsoft.AspNetCore.Authorization;
using SharedKernel.AspNetCore.Authentication;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Api;

/// <summary>
/// Defines Admin API permission policies and provider-role mappings.
/// </summary>
internal static class AdminAuthorization
{
    /// <summary>The configuration section that replaces <see cref="PermissionsByRole" /> in a deployment.</summary>
    public const string RolePermissionsSectionName = "Admin:Authorization:RolePermissions";
    /// <summary>Permission to read bookings.</summary>
    public const string BookingRead = "booking.read";
    /// <summary>Permission to create and modify bookings.</summary>
    public const string BookingWrite = "booking.write";
    /// <summary>Permission to delete bookings.</summary>
    public const string BookingDelete = "booking.delete";
    /// <summary>Permission to read Branding projection recovery state, begin recovery and authorize its reseed; granted to Admin only by default.</summary>
    public const string BrandingRecovery = "operations.branding.recovery";
    /// <summary>Permission to import customers from CSV.</summary>
    public const string CustomerImport = "customer.import";
    /// <summary>Permission to read customers with sensitive fields masked.</summary>
    public const string CustomerRead = "customer.read";
    /// <summary>Permission to read sensitive customer fields.</summary>
    public const string CustomerSensitiveRead = "customer.sensitive.read";
    /// <summary>Permission to create and modify customers.</summary>
    public const string CustomerWrite = "customer.write";
    /// <summary>Permission to manage generated documents.</summary>
    public const string DocumentManage = "document.manage";
    /// <summary>Permission to record the completeness watermark of the document disposition history, export the history and replay an export into a restored database; granted to Admin only by default.</summary>
    public const string DispositionHistory = "operations.disposition-history";
    /// <summary>Permission to place, release and list disposition holds on document lineages, and to approve or withdraw a release request; granted to Admin only by default.</summary>
    public const string DocumentHold = "document.hold";
    /// <summary>Permission to read generated error documentation.</summary>
    public const string DocumentationRead = "documentation.read";
    /// <summary>Permission to read Admin messaging and delivery state.</summary>
    public const string OperationsRead = "operations.read";
    /// <summary>Permission to load message bodies and apply confirmed, audited messaging controls; granted to Admin only by default.</summary>
    public const string OperationsMessagingControl = "operations.messaging.control";
    /// <summary>Permission to read document maintenance schedules and their execution history.</summary>
    public const string OperationsScheduleRead = "operations.schedule.read";
    /// <summary>Permission to perform confirmed and audited maintenance controls.</summary>
    public const string OperationsScheduleControl = "operations.schedule.control";
    /// <summary>Permission to manage payment accounts, schedules and instructions, including sensitive payment data.</summary>
    public const string PaymentManage = "payment.manage";
    /// <summary>Permission to open, verify, export and decide data-subject request cases; granted to Admin only by default.</summary>
    public const string PrivacySubjectRequest = "privacy.subject-request";
    /// <summary>Permission to read masked payment data.</summary>
    public const string PaymentRead = "payment.read";
    /// <summary>Permission to record payment-related changes.</summary>
    public const string PaymentWrite = "payment.write";
    /// <summary>Permission to read and change the staff directory that decides two-person controls; granted to Admin only by default.</summary>
    public const string StaffManage = "staff.manage";
    /// <summary>Permission to read tours.</summary>
    public const string TourRead = "tour.read";
    /// <summary>Permission to retire tours and read their retirement status.</summary>
    public const string TourDelete = "tour.delete";
    /// <summary>Permission to change the company-wide choices for new tours; granted to Admin only by default.</summary>
    public const string TourSettingsWrite = "tour.settings.write";
    /// <summary>Permission to create and modify tours.</summary>
    public const string TourWrite = "tour.write";

    /// <summary>
    /// Maps each provider role name to the permissions it grants by default. The names of the staff roles come from <see cref="StaffRole" />, so the
    /// staff directory and these policies share one list.
    /// </summary>
    public static IReadOnlyDictionary<string, IReadOnlyCollection<string>> PermissionsByRole
    {
        get;
    } =
        new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.Ordinal)
        {
            [nameof(StaffRole.Admin)] =
            [
                BookingRead,
                BookingWrite,
                BookingDelete,
                BrandingRecovery,
                CustomerImport,
                CustomerRead,
                CustomerSensitiveRead,
                CustomerWrite,
                DocumentManage,
                DocumentHold,
                DispositionHistory,
                DocumentationRead,
                OperationsRead,
                OperationsMessagingControl,
                OperationsScheduleRead,
                OperationsScheduleControl,
                PaymentManage,
                PaymentRead,
                PaymentWrite,
                PrivacySubjectRequest,
                StaffManage,
                TourRead,
                TourDelete,
                TourSettingsWrite,
                TourWrite
            ],
            [nameof(StaffRole.Operator)] =
            [
                BookingRead,
                BookingWrite,
                CustomerRead,
                DocumentationRead,
                PaymentRead,
                PaymentWrite,
                TourRead,
                TourWrite
            ],
            [nameof(StaffRole.Reader)] =
            [
                BookingRead,
                CustomerRead,
                CustomerSensitiveRead,
                PaymentRead,
                TourRead
            ],
            ["OperationsScheduleController"] =
            [
                OperationsScheduleRead,
                OperationsScheduleControl
            ]
        };

    /// <summary>
    /// Gets the permissions that decide two-person controls or manage them. Their policies also require the caller to be an active Admin
    /// in the staff directory, so a provider Admin who was never listed or was deactivated cannot decide alone.
    /// </summary>
    public static IReadOnlyCollection<string> ApproverPermissions
    {
        get;
    } = [PaymentManage, DocumentHold, PrivacySubjectRequest, StaffManage];

    /// <summary>
    /// Replaces the policies of <see cref="ApproverPermissions" /> with ones that also require an active Admin in the staff directory.
    /// </summary>
    /// <param name="builder">The authorization builder that already holds the permission policies.</param>
    /// <returns>The authorization builder.</returns>
    public static AuthorizationBuilder AddActiveApproverPolicies(this AuthorizationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        foreach (var permission in ApproverPermissions)
        {
            builder.AddPolicy(permission, policy => policy.RequirePermission(permission).AddRequirements(new ActiveApproverRequirement()));
        }

        return builder;
    }

    /// <summary>Gets every permission the default map grants; each one is also the name of its authorization policy.</summary>
    public static IReadOnlyCollection<string> AllPermissions
    {
        get;
    } = [.. PermissionsByRole.Values.SelectMany(static permissions => permissions).Distinct(StringComparer.Ordinal)];
}

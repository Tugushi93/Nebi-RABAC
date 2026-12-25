using Nebi.AccessManagement.MockData.Application;
using Nebi.AccessManagement.MockData.Domain.Entities;
using Nebi.AccessManagement.MockData.Domain.Ports;
using Nebi.AccessManagement.MockData.PublicContracts;
using Nebi.AccessManagement.Platform.Core.Application.Features.Context;

namespace Nebi.AccessManagement.Platform.Core.Application.Features.Context.GetAccessManagementContext;

/// <param name="AssertedOrganizationIds">
/// The organizations the authenticated identity asserts. Presentation reads them from the token;
/// this use case treats them as a claim to be checked, never as authority. Membership and
/// administrative right are verified against the configuration regardless.
/// </param>
/// <param name="RequestedOrganizationId">
/// The organization the client selected, when it selected one. Untrusted input: it is validated
/// against the claims and against current membership before anything is read for it.
/// </param>
public sealed record AccessManagementContextQuery(
    string ActorId,
    IReadOnlyList<string> AssertedOrganizationIds,
    string? RequestedOrganizationId,
    string? CorrelationId);

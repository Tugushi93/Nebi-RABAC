using Nebi.AccessManagement.CRM.Core.Application.Features.Permissions.AddRolePermission;
using Nebi.AccessManagement.CRM.Core.Application.Features.Permissions.RemoveRolePermission;
using Nebi.AccessManagement.CRM.UnitTests.Fixtures;
using Nebi.Authorization.Common.Errors;
using static Nebi.AccessManagement.CRM.Core.Domain.Catalog.CrmPermissionCatalog;

namespace Nebi.AccessManagement.CRM.UnitTests.Application.Features.Permissions;

/// <summary>
/// <c>crm.customer.create</c> through the real engine over the shipped seed: carried by the CRM
/// Administrator Default role and not by the Operator, held and revoked like any other Standard
/// RBAC key, and never answered under another product.
/// </summary>
public class CustomerCreateAuthorizationTests
{
    [Fact]
    public void The_administrator_creates_customers_and_the_operator_does_not()
    {
        using var host = new CrmTestHost();

        var dato = host.Decide("user-dato", CustomerCreate);
        Assert.True(dato.Allowed);
        Assert.Equal(["assignment-a-crm-admin"], dato.Via);

        var nino = host.Decide("user-nino", CustomerCreate);
        Assert.False(nino.Allowed);
        Assert.Equal(DecisionReasonCodes.NoGrant, nino.Reason);

        Assert.Equal(DecisionReasonCodes.NoGrant, host.Decide("user-bidzina", CustomerCreate).Reason);
        Assert.Equal(DecisionReasonCodes.PermissionProductMismatch, host.Decide("user-dato", CustomerCreate, productId: "hr").Reason);
    }

    [Fact]
    public void Attaching_create_to_the_operator_role_grants_it_on_the_next_decision_and_removing_it_revokes_it()
    {
        using var host = new CrmTestHost();
        var context = CrmTestHost.Context();

        Assert.True(host.Handler<AddRolePermissionHandler>().Handle(context, "role-a-crm-operator", CustomerCreate).Succeeded);
        Assert.True(host.Decide("user-nino", CustomerCreate).Allowed);
        Assert.Equal(["assignment-a-crm-operator"], host.Decide("user-nino", CustomerCreate).Via);

        Assert.True(host.Handler<RemoveRolePermissionHandler>().Handle(context, "role-a-crm-operator", CustomerCreate).Succeeded);
        Assert.Equal(DecisionReasonCodes.NoGrant, host.Decide("user-nino", CustomerCreate).Reason);
        // The administrator's own grant is untouched.
        Assert.True(host.Decide("user-dato", CustomerCreate).Allowed);
    }
}

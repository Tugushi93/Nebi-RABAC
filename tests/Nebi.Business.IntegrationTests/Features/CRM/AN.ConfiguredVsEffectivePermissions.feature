Feature: Configured and effective permissions
  Two different questions, answered separately.

  Configured is what the configuration grants, reached through OrganizationMembership,
  GroupMembership, Group, Assignment, Role and RolePermission. Switching an account, a membership,
  an organization or a product off deletes none of it, so it is still there, and it is what comes
  back when the switch goes back on.

  Effective is what is usable right now: configured, past every context gate, still offered by the
  catalog, and — for a key that declares a scope dimension — backed by a reach on an assignment
  that carries it.

  Effective is always a subset of configured, because it is built by filtering configured.

  A scope-bearing key in the effective list says a reach is configured for it, never that every
  employee or brand is inside that reach. Only a decision answers that, and only per target. The
  assignments in the response carry each reach so the difference is visible rather than assumed.

  # ---- the context holds -----------------------------------------------------------------------

  Scenario: An active user has the same permissions configured and effective
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-dato" in "crm" of "org-a" is read
    Then the request succeeds
    And the effective access reason is "allowed"
    And the configured permissions are "crm.customer.list, crm.customer.read, crm.customer.create, crm.customer.update"
    And the effective permissions are "crm.customer.list, crm.customer.read, crm.customer.create, crm.customer.update"
    And the effective permissions are a subset of the configured permissions
    And the reported user status is "Active"
    And the reported membership status is "Active"
    And the reported organization status is "Active"
    And the reported product status is "Active"
    And the product is reported as enabled

  Scenario: A user with nothing configured has nothing either way
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the request succeeds
    # An active member, so the context is fine. There is simply nothing configured.
    And the effective access reason is "allowed"
    And no permissions are held
    And the effective access reports 0 assignments

  # ---- the account -------------------------------------------------------------------------------

  Scenario: A disabled account keeps everything configured and can use none of it
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-ana" in "hr" of "org-a" is read
    Then the request succeeds
    And the reported user status is "Disabled"
    # Her membership is untouched, which is why the reason names the account and not the membership.
    And the reported membership status is "Active"
    And the effective access reason is "user_disabled"
    And the configured permissions are "hr.profile.read, hr.employee.list, hr.employee.read, hr.employee.update, hr.vacation.approve, hr.report.read"
    And no effective permissions are held
    And permission "hr.employee.update" is configured but not effective because "user_disabled"
    And the effective permissions are a subset of the configured permissions
    # And the configuration beneath is genuinely intact, not merely reported.
    And the effective access reports 1 assignment

  # ---- the membership ----------------------------------------------------------------------------

  Scenario: A disabled membership keeps everything configured and can use none of it
    Given the organization administrator of "org-a" is signed in
    And a custom role "Desk" exists in "crm" of "org-a" with permissions "crm.customer.read, crm.customer.update" as "$role"
    And a group "Desk" exists in "crm" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "crm" of "org-a"

    When the membership of "user-bidzina" in "org-a" is disabled
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the request succeeds
    And the reported membership status is "Disabled"
    And the reported user status is "Active"
    And the effective access reason is "organization_not_a_member"
    And the configured permissions are "crm.customer.read, crm.customer.update"
    And no effective permissions are held
    And permission "crm.customer.read" is configured but not effective because "organization_not_a_member"

  Scenario: Reactivating a membership makes the configuration effective again
    Given the organization administrator of "org-a" is signed in
    And a custom role "Desk" exists in "crm" of "org-a" with permissions "crm.customer.read, crm.customer.update" as "$role"
    And a group "Desk" exists in "crm" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "crm" of "org-a"

    When the membership of "user-bidzina" in "org-a" is disabled
    And the membership of "user-bidzina" in "org-a" is reactivated
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the effective access reason is "allowed"
    And the configured permissions are "crm.customer.read, crm.customer.update"
    And the effective permissions are "crm.customer.read, crm.customer.update"

  Scenario: A permission removed while the membership was off returns to neither list
    Given the organization administrator of "org-a" is signed in
    And a custom role "Desk" exists in "crm" of "org-a" with permissions "crm.customer.read, crm.customer.update" as "$role"
    And a group "Desk" exists in "crm" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "crm" of "org-a"

    When the membership of "user-bidzina" in "org-a" is disabled
    Given the organization administrator of "org-a" is signed in
    When permission "crm.customer.update" is removed from role "$role" in "crm" of "org-a"
    Then the request answers HTTP 204
    # While the membership is off the removal is already visible in the configured list: what was
    # deleted is gone, and what remains is what reactivation will restore.
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the configured permissions are "crm.customer.read"
    And no effective permissions are held

    When the membership of "user-bidzina" in "org-a" is reactivated
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the configured permissions are "crm.customer.read"
    And the effective permissions are "crm.customer.read"

  # ---- the organization and the product ------------------------------------------------------------

  Scenario: A disabled organization leaves the configuration and removes the effectiveness
    # Read as the platform tier: an organization administrator cannot administer a disabled
    # organization at all, which is the existing guard and is not weakened here.
    Given the Platform Administrator is signed in
    When organization "org-a" is deactivated
    Then the request succeeds
    When the effective access of "user-dato" in "crm" of "org-a" is read
    Then the request succeeds
    And the reported organization status is "Disabled"
    And the effective access reason is "organization_disabled"
    And the configured permissions are "crm.customer.list, crm.customer.read, crm.customer.create, crm.customer.update"
    And no effective permissions are held
    And permission "crm.customer.list" is configured but not effective because "organization_disabled"

  Scenario: A disabled organization product leaves the configuration and removes the effectiveness
    Given the Platform Administrator is signed in
    When product "crm" is disabled for organization "org-a"
    Then the request succeeds
    When the effective access of "user-dato" in "crm" of "org-a" is read
    Then the request succeeds
    # The product is healthy; the subscription is not, and the two are reported apart.
    And the reported product status is "Active"
    And the product is reported as not enabled
    And the effective access reason is "product_not_enabled_for_organization"
    And the configured permissions are "crm.customer.list, crm.customer.read, crm.customer.create, crm.customer.update"
    And no effective permissions are held

  Scenario: Re-enabling the product makes exactly the current configuration effective again
    Given the Platform Administrator is signed in
    When product "crm" is disabled for organization "org-a"
    And product "crm" is enabled for organization "org-a"
    Then the request succeeds
    When the effective access of "user-dato" in "crm" of "org-a" is read
    Then the effective access reason is "allowed"
    And the product is reported as enabled
    And the configured permissions are "crm.customer.list, crm.customer.read, crm.customer.create, crm.customer.update"
    And the effective permissions are "crm.customer.list, crm.customer.read, crm.customer.create, crm.customer.update"

  # ---- several assignments -------------------------------------------------------------------------

  Scenario: The same permission through two groups is listed once and keeps both assignments
    Given the organization administrator of "org-a" is signed in
    And a custom role "Reader" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$role"
    And a group "Desk A" exists in "crm" of "org-a" as "$deskA"
    And a group "Desk B" exists in "crm" of "org-a" as "$deskB"
    And role "$role" is assigned to group "$deskA" in "crm" of "org-a" as "$assignmentA"
    And role "$role" is assigned to group "$deskB" in "crm" of "org-a" as "$assignmentB"
    And "user-bidzina" is a member of group "$deskA" in "crm" of "org-a"
    And "user-bidzina" is a member of group "$deskB" in "crm" of "org-a"

    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    # Named once in each list, not once per assignment that carries it.
    Then the configured permissions are "crm.customer.read"
    And the effective permissions are "crm.customer.read"
    # while the provenance of both is preserved.
    And the effective access reports 2 assignments

  Scenario: Removing one of two assignments preserves the access the other provides
    Given the organization administrator of "org-a" is signed in
    And a custom role "Reader" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$reader"
    And a custom role "Creator" exists in "crm" of "org-a" with permissions "crm.customer.create" as "$creator"
    And a group "Desk" exists in "crm" of "org-a" as "$group"
    And role "$reader" is assigned to group "$group" in "crm" of "org-a" as "$readAssignment"
    And role "$creator" is assigned to group "$group" in "crm" of "org-a" as "$createAssignment"
    And "user-bidzina" is a member of group "$group" in "crm" of "org-a"

    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the configured permissions are "crm.customer.create, crm.customer.read"
    And the effective permissions are "crm.customer.create, crm.customer.read"

    When role "$reader" is unassigned from group "$group" in "crm" of "org-a"
    Then the request answers HTTP 204
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the configured permissions are "crm.customer.create"
    And the effective permissions are "crm.customer.create"

    When role "$creator" is unassigned from group "$group" in "crm" of "org-a"
    Then the request answers HTTP 204
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    # The last assignment went, so there is no configuration left to be ineffective.
    Then no permissions are held

  Scenario: Removing the group membership empties both lists
    Given the organization administrator of "org-a" is signed in
    And a custom role "Desk" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$role"
    And a group "Desk" exists in "crm" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "crm" of "org-a"

    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the configured permissions are "crm.customer.read"
    And the effective permissions are "crm.customer.read"

    When "user-bidzina" is removed from group "$group" in "crm" of "org-a"
    Then the request answers HTTP 204
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then no permissions are held
    And the effective access reports 0 assignments

  Scenario: Changing what a role carries moves both lists together
    Given the organization administrator of "org-a" is signed in
    And a custom role "Desk" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$role"
    And a group "Desk" exists in "crm" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "crm" of "org-a"

    When permission "crm.customer.update" is attached to role "$role" in "crm" of "org-a"
    Then the request answers HTTP 204
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the configured permissions are "crm.customer.read, crm.customer.update"
    And the effective permissions are "crm.customer.read, crm.customer.update"

    When permission "crm.customer.read" is removed from role "$role" in "crm" of "org-a"
    Then the request answers HTTP 204
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the configured permissions are "crm.customer.update"
    And the effective permissions are "crm.customer.update"

  # ---- the boundaries --------------------------------------------------------------------------------

  Scenario: Each organization reports only its own configuration
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-dato" in "crm" of "org-a" is read
    Then the configured permissions are "crm.customer.list, crm.customer.read, crm.customer.create, crm.customer.update"
    And the effective access reports 2 assignments
    Given the organization administrator of "org-b" is signed in
    When the effective access of "user-dato" in "crm" of "org-b" is read
    Then the configured permissions are "crm.customer.list, crm.customer.read, crm.customer.create, crm.customer.update"
    # The same keys, through a different organization's assignment entirely.
    And the effective access reports 1 assignment

  Scenario: Each product reports only its own configuration
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-nino" in "hr" of "org-a" is read
    Then the configured permissions include "hr.employee.update"
    And the effective permissions include "hr.employee.update"
    When the effective access of "user-nino" in "crm" of "org-a" is read
    Then the configured permissions are "crm.customer.list, crm.customer.read"
    And the effective permissions are "crm.customer.list, crm.customer.read"

  # ---- scope ------------------------------------------------------------------------------------------

  Scenario: A scoped permission with a reach on its own assignment is effective
    Given the organization administrator of "org-a" is signed in
    And a custom role "Scoped" exists in "hr" of "org-a" with permissions "hr.employee.update" as "$role"
    And a group "Scoped" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "hr" of "org-a"
    And the scope of assignment "$assignment" is "DirectoryGroup" "dg-a-finance" in "org-a"

    When the effective access of "user-bidzina" in "hr" of "org-a" is read
    Then the configured permissions are "hr.employee.update"
    And the effective permissions are "hr.employee.update"
    # Effective means a reach is configured, not that everybody is inside it. The decision is
    # still the only thing that answers that, and it answers it per target.
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: A scoped permission with no reach at all is configured and not effective
    Given the organization administrator of "org-a" is signed in
    And a custom role "Scoped" exists in "hr" of "org-a" with permissions "hr.employee.update" as "$role"
    And a group "Scoped" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "hr" of "org-a"

    When the effective access of "user-bidzina" in "hr" of "org-a" is read
    Then the configured permissions are "hr.employee.update"
    And no effective permissions are held
    And permission "hr.employee.update" is configured but not effective because "no_scope_row"
    # and the engine agrees, with the same reason code.
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"

  Scenario: A reach of the wrong dimension is not a reach
    Given the organization administrator of "org-a" is signed in
    And a custom role "Mixed" exists in "hr" of "org-a" with permissions "hr.employee.update, hr.brand-report.read" as "$role"
    And a group "Mixed" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "hr" of "org-a"
    # A Person-dimension row only.
    And the scope of assignment "$assignment" is "DirectoryGroup" "dg-a-finance" in "org-a"

    When the effective access of "user-bidzina" in "hr" of "org-a" is read
    Then the configured permissions are "hr.brand-report.read, hr.employee.update"
    And the effective permissions are "hr.employee.update"
    And permission "hr.brand-report.read" is configured but not effective because "no_scope_row"

  Scenario: A permission that declares no dimension needs no reach, and a collection permission does
    Given the organization administrator of "org-a" is signed in
    And a custom role "Unscoped" exists in "hr" of "org-a" with permissions "hr.employee.list, hr.profile.read" as "$role"
    And a group "Unscoped" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "hr" of "org-a"

    When the effective access of "user-bidzina" in "hr" of "org-a" is read
    # No scope row anywhere. The profile key declares no dimension and is effective; the listing
    # is a collection permission over people and, with nothing to list, is not.
    Then the configured permissions are "hr.employee.list, hr.profile.read"
    And the effective permissions are "hr.profile.read"
    And permission "hr.employee.list" is configured but not effective because "no_scope_row"

  Scenario: One permission reached through two assignments with different reaches is effective once
    Given the organization administrator of "org-a" is signed in
    And a custom role "Scoped" exists in "hr" of "org-a" with permissions "hr.employee.update" as "$role"
    And a group "Finance desk" exists in "hr" of "org-a" as "$finance"
    And a group "IT desk" exists in "hr" of "org-a" as "$it"
    And role "$role" is assigned to group "$finance" in "hr" of "org-a" as "$financeAssignment"
    And role "$role" is assigned to group "$it" in "hr" of "org-a" as "$itAssignment"
    And the scope of assignment "$financeAssignment" is "DirectoryGroup" "dg-a-finance" in "org-a"
    And the scope of assignment "$itAssignment" is "DirectoryGroup" "dg-a-it" in "org-a"
    And "user-bidzina" is a member of group "$finance" in "hr" of "org-a"
    And "user-bidzina" is a member of group "$it" in "hr" of "org-a"

    When the effective access of "user-bidzina" in "hr" of "org-a" is read
    Then the configured permissions are "hr.employee.update"
    And the effective permissions are "hr.employee.update"
    And the effective access reports 2 assignments
    # The union of the two reaches is what the decisions show, per target.
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is allowed

  Scenario: A reach on another assignment never makes a permission effective
    # The same-assignment invariant, applied to the summary. Zura carries hr.vacation.approve only
    # through the unscoped HR Manager assignment, which has no rows at all. The Viewer assignment
    # has rows, but does not carry that key, so it must not make it look usable.
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-zura" in "hr" of "org-a" is read
    Then the request succeeds
    And the configured permissions include "hr.vacation.approve"
    And permission "hr.vacation.approve" is configured but not effective because "no_scope_row"
    # while the key the Viewer assignment does carry, with a reach of the right dimension, is.
    And the effective permissions include "hr.employee.read"
    And the effective permissions are a subset of the configured permissions
    # and the engine answers the same way, naming only the assignment that carries the key.
    When a gateway asks whether "user-zura" may "hr.vacation.approve" on "Person" "emp-a-finance-2" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"
    And the assignments considered were "assignment-a-hr-manager-unscoped"

  Scenario: Some permissions effective and others not is reported per permission
    # A partially effective configuration is not a globally denied user. The context is fine; two
    # of the four keys simply have no reach of their own dimension.
    Given the organization administrator of "org-a" is signed in
    And a custom role "Partial" exists in "hr" of "org-a" with permissions "hr.employee.list, hr.profile.read, hr.employee.update, hr.brand-report.read" as "$role"
    And a group "Partial" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "hr" of "org-a"
    And the scope of assignment "$assignment" is "DirectoryGroup" "dg-a-finance" in "org-a"

    When the effective access of "user-bidzina" in "hr" of "org-a" is read
    # The context is fine, so the top-level reason does not say the user is denied.
    Then the effective access reason is "allowed"
    And the configured permissions are "hr.brand-report.read, hr.employee.list, hr.employee.update, hr.profile.read"
    And the effective permissions are "hr.employee.list, hr.employee.update, hr.profile.read"
    And permission "hr.brand-report.read" is configured but not effective because "no_scope_row"
    And the effective permissions are a subset of the configured permissions

  # ---- who may look ------------------------------------------------------------------------------------

  Scenario: An ordinary user cannot inspect anybody
    Given "user-bidzina" is signed in
    When the effective access of "user-dato" in "crm" of "org-a" is read
    Then the request is refused with HTTP 403

  Scenario: An administrator of another organization cannot inspect across the boundary
    Given the organization administrator of "org-b" is signed in
    When the effective access of "user-dato" in "crm" of "org-a" is read
    Then the request is refused with HTTP 403

  Scenario: Inspecting somebody does not give the inspector their access
    # The administrator reads a full HR configuration belonging to somebody else and still holds
    # nothing in HR themselves. Reading about a permission is not holding it.
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-nino" in "hr" of "org-a" is read
    Then the request succeeds
    And the effective permissions include "hr.employee.update"
    When a gateway asks whether "user-keti" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    And no assignment is reported

  Scenario: A user who does not exist is not a user who holds nothing
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-nobody" in "crm" of "org-a" is read
    Then the request is refused with HTTP 404

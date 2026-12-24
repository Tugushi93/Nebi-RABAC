Feature: Repeating an administrative operation
  An administrator who clicks twice, or a script that retries, must not end up with a
  configuration that says something different from the one a single call would have produced.

  The API answers a repeated relationship write as a conflict rather than silently succeeding,
  which is a stricter contract than "idempotent" — and either way, what matters for authorization
  is that the second call leaves the effective access exactly where the first one did.

  Background:
    Given the organization administrator of "org-a" is signed in
    And a custom role "Desk" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$role"
    And a group "Desk" exists in "crm" of "org-a" as "$group"

  Scenario: Adding the same member twice is a conflict and leaves one membership
    Given role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    When "user-bidzina" is added to group "$group" in "crm" of "org-a"
    Then the request answers HTTP 204
    When "user-bidzina" is added to group "$group" in "crm" of "org-a"
    Then the request is refused with HTTP 409
    And the error code is "conflict"
    When group "$group" is read in "crm" of "org-a"
    Then the group has members "user-bidzina"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "$assignment"

  Scenario: Removing a member twice reports the second as not found
    Given "user-bidzina" is a member of group "$group" in "crm" of "org-a"
    When "user-bidzina" is removed from group "$group" in "crm" of "org-a"
    Then the request answers HTTP 204
    When "user-bidzina" is removed from group "$group" in "crm" of "org-a"
    Then the request is refused with HTTP 404
    When group "$group" is read in "crm" of "org-a"
    Then the group has no members

  Scenario: Assigning the same role twice is a conflict and leaves one assignment
    When role "$role" is assigned to group "$group" in "crm" of "org-a" as "$first"
    Then the request answers HTTP 201
    When role "$role" is assigned to group "$group" in "crm" of "org-a" as "$second"
    Then the request is refused with HTTP 409
    And the message mentions "already assigned"
    When group "$group" is read in "crm" of "org-a"
    Then the group holds roles "$role"
    Given "user-bidzina" is a member of group "$group" in "crm" of "org-a"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "$first"

  Scenario: Unassigning a role twice reports the second as not found
    Given role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    When role "$role" is unassigned from group "$group" in "crm" of "org-a"
    Then the request answers HTTP 204
    When role "$role" is unassigned from group "$group" in "crm" of "org-a"
    Then the request is refused with HTTP 404
    When group "$group" is read in "crm" of "org-a"
    Then the group holds no roles

  Scenario: Attaching the same permission twice is a conflict and leaves one copy
    When permission "crm.customer.update" is attached to role "$role" in "crm" of "org-a"
    Then the request answers HTTP 204
    When permission "crm.customer.update" is attached to role "$role" in "crm" of "org-a"
    Then the request is refused with HTTP 409
    When role "$role" is read in "crm" of "org-a"
    Then the role carries permissions "crm.customer.read, crm.customer.update"

  Scenario: Removing the same permission twice reports the second as not found
    When permission "crm.customer.read" is removed from role "$role" in "crm" of "org-a"
    Then the request answers HTTP 204
    When permission "crm.customer.read" is removed from role "$role" in "crm" of "org-a"
    Then the request is refused with HTTP 404
    When role "$role" is read in "crm" of "org-a"
    Then the role carries no permissions

  Scenario: Deleting the same group twice reports the second as not found
    When group "$group" is deleted in "crm" of "org-a"
    Then the request answers HTTP 204
    When group "$group" is deleted in "crm" of "org-a"
    Then the request is refused with HTTP 404

  Scenario: Configuring the same scope twice leaves the same rows
    Given a custom role "HR Desk" exists in "hr" of "org-a" with permissions "hr.employee.update" as "$hrRole"
    And a group "HR Desk" exists in "hr" of "org-a" as "$hrGroup"
    And role "$hrRole" is assigned to group "$hrGroup" in "hr" of "org-a" as "$hrAssignment"
    And "user-bidzina" is a member of group "$hrGroup" in "hr" of "org-a"
    When the scope of assignment "$hrAssignment" is set to "DirectoryGroup" "dg-a-finance" in "org-a"
    Then the request succeeds
    When the scope of assignment "$hrAssignment" is set to "DirectoryGroup" "dg-a-finance" in "org-a"
    Then the request succeeds
    When the scope of assignment "$hrAssignment" in "org-a" is read
    Then the assignment has exactly the scopes:
      | Kind           | Value        |
      | DirectoryGroup | dg-a-finance |
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    And the assignments considered were "$hrAssignment"

  Scenario: Removing scope twice answers the same both times
    # This expectation changed: the second removal used to answer 404 (recorded as OPEN-02). The
    # approved business decision is that removing a reach is idempotent — the caller asked for an
    # assignment that reaches nothing and that is what they get. The full rule is covered in
    # AD.ScopeRemovalIdempotency.feature.
    Given a custom role "HR Desk" exists in "hr" of "org-a" with permissions "hr.employee.update" as "$hrRole"
    And a group "HR Desk" exists in "hr" of "org-a" as "$hrGroup"
    And role "$hrRole" is assigned to group "$hrGroup" in "hr" of "org-a" as "$hrAssignment"
    And the scope of assignment "$hrAssignment" is "DirectoryGroup" "dg-a-finance" in "org-a"
    When the scope of assignment "$hrAssignment" in "org-a" is removed
    Then the request answers HTTP 204
    When the scope of assignment "$hrAssignment" in "org-a" is removed
    Then the request answers HTTP 204
    When the scope of assignment "$hrAssignment" in "org-a" is read
    Then the assignment reaches nothing

  Scenario: Enabling an already enabled product changes nothing
    Given the Platform Administrator is signed in
    When product "crm" is enabled for organization "org-a"
    Then the request succeeds
    When product "crm" is enabled for organization "org-a"
    Then the request succeeds
    When the roles of "crm" in "org-a" are listed
    Then exactly 2 Default roles are listed
    When a gateway asks whether "user-nino" may "crm.customer.list" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "assignment-a-crm-operator"

  Scenario: Disabling an already disabled product changes nothing
    Given the Platform Administrator is signed in
    When product "crm" is disabled for organization "org-a"
    Then the request succeeds
    When product "crm" is disabled for organization "org-a"
    Then the request succeeds
    When product "crm" is enabled for organization "org-a"
    And a gateway asks whether "user-nino" may "crm.customer.list" in "crm" of "org-a"
    Then access is allowed

  Scenario: Appointing the same administrator twice is a conflict and leaves one appointment
    Given the Platform Administrator is signed in
    When "user-tamar" is appointed administrator of organization "org-a"
    Then the request answers HTTP 204
    When "user-tamar" is appointed administrator of organization "org-a"
    Then the request is refused with HTTP 409
    When the administrators of organization "org-a" are listed
    Then the administrators of the organization include "user-tamar"
    And the administrators of the organization include "user-keti"
    When a gateway asks whether "user-tamar" may "access.group.manage" in "access" of "org-a"
    Then access is allowed

  Scenario: Revoking an administrator twice reports the second as not found
    Given the Platform Administrator is signed in
    And "user-tamar" is appointed administrator of organization "org-a"
    When the administrator role of "user-tamar" in organization "org-a" is revoked
    Then the request answers HTTP 204
    When the administrator role of "user-tamar" in organization "org-a" is revoked
    Then the request is refused with HTTP 404
    When the administrators of organization "org-a" are listed
    Then the administrators of the organization do not include "user-tamar"
    And the administrators of the organization include "user-keti"

  Scenario: A second group of the same name is refused, and the first is untouched
    # This expectation changed: duplicate group names used to be accepted (recorded as OPEN-01).
    # The approved business decision is that a display name is unique inside one organization and
    # product, as a role name is, so the second creation is now a conflict. The full rule is
    # covered in AC.GroupNameUniqueness.feature.
    Given "user-bidzina" is a member of group "$group" in "crm" of "org-a"
    When a group "Desk" is created in "crm" of "org-a"
    Then the request is refused with HTTP 409
    And the error code is "conflict"
    When group "$group" is read in "crm" of "org-a"
    Then the group is named "Desk"
    And the group has members "user-bidzina"

  Scenario: A role name is unique inside one product and organization
    When a custom role "Desk" is created in "crm" of "org-a"
    Then the request is refused with HTTP 409
    And the message mentions "already exists"
    When the roles of "crm" in "org-a" are listed
    Then the listed roles include "$role"

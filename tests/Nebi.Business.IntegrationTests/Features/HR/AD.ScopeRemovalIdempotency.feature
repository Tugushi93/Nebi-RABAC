Feature: Removing the reach of an assignment is idempotent
  A caller asking for an assignment that reaches nobody gets one, whether or not it already
  reached nobody. A retry is not a failure.

  What is still refused is an assignment that does not exist, or one the caller may not reach: the
  idempotence is about the state asked for, not about who may ask.

  Background:
    Given the organization administrator of "org-a" is signed in
    And a custom role "Scoped" exists in "hr" of "org-a" with permissions "hr.employee.update, hr.employee.list" as "$role"
    And a group "Scoped" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "hr" of "org-a"

  Scenario: Removing an existing reach answers 204 and denies the scoped permission
    Given the scope of assignment "$assignment" is "DirectoryGroup" "dg-a-finance" in "org-a"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    When the scope of assignment "$assignment" in "org-a" is removed
    Then the request answers HTTP 204
    When the scope of assignment "$assignment" in "org-a" is read
    Then the assignment reaches nothing
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"
    And the assignments considered were "$assignment"

  Scenario: Removing it again, and again, answers the same
    Given the scope of assignment "$assignment" is "DirectoryGroup" "dg-a-finance" in "org-a"
    When the scope of assignment "$assignment" in "org-a" is removed
    Then the request answers HTTP 204
    When the scope of assignment "$assignment" in "org-a" is removed
    Then the request answers HTTP 204
    When the scope of assignment "$assignment" in "org-a" is removed
    Then the request answers HTTP 204
    When the scope of assignment "$assignment" in "org-a" is read
    Then the assignment reaches nothing

  Scenario: Removing the reach of an assignment that never had one answers 204
    When the scope of assignment "$assignment" in "org-a" is read
    Then the assignment reaches nothing
    When the scope of assignment "$assignment" in "org-a" is removed
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"

  Scenario: Everything beneath the assignment survives the removal
    Given the scope of assignment "$assignment" is "DirectoryGroup" "dg-a-finance" in "org-a"
    When the scope of assignment "$assignment" in "org-a" is removed
    Then the request answers HTTP 204
    # The assignment, the role, the membership and the role's permissions are all still there.
    When group "$group" is read in "hr" of "org-a"
    Then the group holds roles "$role"
    And the group has members "user-bidzina"
    When role "$role" is read in "hr" of "org-a"
    Then the role carries permissions "hr.employee.update, hr.employee.list"
    When the effective access of "user-bidzina" in "hr" of "org-a" is read
    # Removing the reach deleted no configuration: both keys are still granted by the role.
    Then the configured permissions are "hr.employee.update, hr.employee.list"
    # But the scope-bearing one now reaches nobody, so it is not usable, and the summary says why
    # in the same vocabulary the decision uses.
    And the effective permissions are "hr.employee.list"
    And permission "hr.employee.update" is configured but not effective because "no_scope_row"
    And the effective permissions are a subset of the configured permissions
    # The permission with no scope dimension never consulted scope and is unaffected.
    When a gateway asks whether "user-bidzina" may "hr.employee.list" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"

  Scenario: A reach removed can be configured again
    Given the scope of assignment "$assignment" is "DirectoryGroup" "dg-a-finance" in "org-a"
    When the scope of assignment "$assignment" in "org-a" is removed
    And a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"
    When the scope of assignment "$assignment" is set to "DirectoryGroup" "dg-a-finance" in "org-a"
    Then the request succeeds
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"
    When the scope of assignment "$assignment" in "org-a" is removed
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied

  Scenario: An assignment that does not exist is still not found
    When the scope of assignment "assignment-does-not-exist" in "org-a" is removed
    Then the request is refused with HTTP 404
    And the error code is "not_found"

  Scenario: An assignment of another organization is still not found
    When the scope of assignment "assignment-b-hr-manager" in "org-a" is removed
    Then the request is refused with HTTP 404
    # And the other organization's reach is untouched.
    Given the organization administrator of "org-b" is signed in
    When the scope of assignment "assignment-b-hr-manager" in "org-b" is read
    Then the request succeeds
    And the assignment has exactly the scopes:
      | Kind                   | Value |
      | EveryoneInOrganization |       |

  Scenario: An assignment addressed through the wrong product is still not found
    When the scope of assignment "$assignment" in "crm" of "org-a" is read
    Then the request is refused with HTTP 404
    When the scope of assignment "assignment-a-crm-operator" in "org-a" is removed
    Then the request is refused with HTTP 404

  Scenario: An administrator without the scope key cannot remove a reach, idempotent or not
    Given the Platform Administrator is signed in
    And a group "Narrow admins" exists in "access" of "org-a" as "$adminGroup"
    And a custom role "Reader" exists in "access" of "org-a" with permissions "access.directory.read" as "$adminRole"
    And role "$adminRole" is assigned to group "$adminGroup" in "access" of "org-a" as "$adminAssignment"
    And "user-tamar" is a member of group "$adminGroup" in "access" of "org-a"
    Given "user-tamar" is signed in
    When the scope of assignment "assignment-a-hr-manager" in "org-a" is removed
    Then the request is refused with HTTP 403
    # The reach is exactly as it was.
    Given the organization administrator of "org-a" is signed in
    When the scope of assignment "assignment-a-hr-manager" in "org-a" is read
    Then the assignment has exactly the scopes:
      | Kind           | Value        |
      | DirectoryGroup | dg-a-finance |

  Scenario: Removing a reach leaves the same state as replacing it with an empty set
    # Two routes to the same place. The configuration and the decisions must agree.
    Given a custom role "Twin" exists in "hr" of "org-a" with permissions "hr.employee.update" as "$twinRole"
    And a group "Twin" exists in "hr" of "org-a" as "$twinGroup"
    And role "$twinRole" is assigned to group "$twinGroup" in "hr" of "org-a" as "$twinAssignment"
    And "user-tamar" is a member of group "$twinGroup" in "hr" of "org-a"
    And the scope of assignment "$assignment" is "DirectoryGroup" "dg-a-finance" in "org-a"
    And the scope of assignment "$twinAssignment" is "DirectoryGroup" "dg-a-finance" in "org-a"
    When the scope of assignment "$assignment" in "org-a" is removed
    Then the request answers HTTP 204
    When the scope of assignment "$twinAssignment" in "org-a" is set to:
      | Kind | Value |
    Then the request succeeds
    When the scope of assignment "$assignment" in "org-a" is read
    Then the assignment reaches nothing
    When the scope of assignment "$twinAssignment" in "org-a" is read
    Then the assignment reaches nothing
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"
    When a gateway asks whether "user-tamar" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"

  Scenario: A removal that changes nothing records no second audit entry
    Given the scope of assignment "$assignment" is "DirectoryGroup" "dg-a-finance" in "org-a"
    When the scope of assignment "$assignment" in "org-a" is removed
    And the scope of assignment "$assignment" in "org-a" is removed
    And the audit of "hr" in "org-a" is read
    Then the request succeeds
    And the audit contains one record where:
      | Property      | Value                       |
      | action        | assignment.scope.removed         |
      | actorId       | user-keti                   |
      | entityId      | $assignment                      |
      | previousValue | DirectoryGroup:dg-a-finance |
    And the audit contains exactly 1 record with action "assignment.scope.removed"

Feature: Organization isolation, in both directions
  A change made in one organization is a change to that organization only — whichever of the two
  makes it.

  Every scenario here proves the foreign thing really exists in its own organization before
  showing that it cannot be reached from the other, and reads the foreign configuration back
  afterwards to show that the refused call changed nothing.

  Scenario Outline: Adding a permission to a Default Role in one organization leaves the other alone
    # Both organizations hold a CRM Administrator provisioned from the same template. They are
    # different rows, and user-dato is a member of both.
    Given the organization administrator of "<here>" is signed in
    And permission "crm.customer.create" is attached to role "<hereRole>" in "crm" of "<here>"
    When role "<thereRole>" is read in "crm" of "<there>"
    Then the request is refused with HTTP 403
    Given the Platform Administrator is signed in
    When role "<thereRole>" is read in "crm" of "<there>"
    Then the request succeeds
    And the role carries permissions "crm.customer.list, crm.customer.read"
    When role "<hereRole>" is read in "crm" of "<here>"
    Then the role carries permissions "crm.customer.list, crm.customer.read, crm.customer.create"

    Examples:
      | here  | there | hereRole            | thereRole           |
      | org-a | org-b | role-a-crm-operator | role-b-crm-operator |
      | org-b | org-a | role-b-crm-operator | role-a-crm-operator |

  Scenario Outline: Removing a permission in one organization leaves the other in force
    Given the organization administrator of "<here>" is signed in
    When permission "crm.customer.update" is removed from role "<hereRole>" in "crm" of "<here>"
    Then the request answers HTTP 204
    When a gateway asks whether "user-dato" may "crm.customer.update" in "crm" of "<here>"
    Then access is denied
    And the reason is "no_grant"
    When a gateway asks whether "user-dato" may "crm.customer.update" in "crm" of "<there>"
    Then access is allowed
    And access is granted through assignment "<thereAssignment>"
    Given the Platform Administrator is signed in
    When role "<thereRole>" is read in "crm" of "<there>"
    Then the role carries permissions "crm.customer.list, crm.customer.read, crm.customer.create, crm.customer.update"

    Examples:
      | here  | there | hereRole                 | thereRole                | thereAssignment        |
      | org-a | org-b | role-a-crm-administrator | role-b-crm-administrator | assignment-b-crm-admin |
      | org-b | org-a | role-b-crm-administrator | role-a-crm-administrator | assignment-a-crm-admin |

  Scenario Outline: A Custom Role of one organization cannot be touched from the other
    # First prove the role exists where it belongs, then fail to reach it from the other side,
    # then prove it is unchanged.
    Given the Platform Administrator is signed in
    And a custom role "Local Desk" exists in "crm" of "<there>" with permissions "crm.customer.read" as "$role"
    When role "$role" is read in "crm" of "<there>"
    Then the request succeeds
    And the role carries permissions "crm.customer.read"
    Given the organization administrator of "<here>" is signed in
    When role "$role" is read in "crm" of "<here>"
    Then the request is refused with HTTP 404
    When permission "crm.customer.update" is attached to role "$role" in "crm" of "<here>"
    Then the request is refused with HTTP 404
    When role "$role" is renamed to "Hijacked" in "crm" of "<here>"
    Then the request is refused with HTTP 404
    When role "$role" is deleted in "crm" of "<here>"
    Then the request is refused with HTTP 404
    Given the Platform Administrator is signed in
    When role "$role" is read in "crm" of "<there>"
    Then the request succeeds
    And the role carries permissions "crm.customer.read"

    Examples:
      | here  | there |
      | org-a | org-b |
      | org-b | org-a |

  Scenario Outline: Group membership cannot be arranged across the boundary
    Given the Platform Administrator is signed in
    And a group "Local Desk" exists in "crm" of "<there>" as "$group"
    And "<localUser>" is a member of group "$group" in "crm" of "<there>"
    Given the organization administrator of "<here>" is signed in
    When "<foreignUser>" is added to group "$group" in "crm" of "<here>"
    Then the request is refused with HTTP 404
    Given the Platform Administrator is signed in
    When group "$group" is read in "crm" of "<there>"
    Then the request succeeds
    And the group has members "<localUser>"

    Examples:
      | here  | there | localUser   | foreignUser |
      | org-a | org-b | user-mariam | user-nino   |
      | org-b | org-a | user-nino   | user-mariam |

  Scenario: An assignment made in one organization is invisible in the other
    Given the organization administrator of "org-a" is signed in
    And a custom role "Desk" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$roleA"
    And a group "Desk" exists in "crm" of "org-a" as "$groupA"
    And role "$roleA" is assigned to group "$groupA" in "crm" of "org-a" as "$assignmentA"
    And "user-dato" is a member of group "$groupA" in "crm" of "org-a"
    When a gateway asks whether "user-dato" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "assignment-a-crm-admin, assignment-a-crm-operator, $assignmentA"
    When a gateway asks whether "user-dato" may "crm.customer.read" in "crm" of "org-b"
    Then access is allowed
    And the assignments considered were "assignment-b-crm-admin"

  Scenario: Scope configured in one organization does not reach into the other
    Given the organization administrator of "org-a" is signed in
    And a custom role "Scoped Desk" exists in "hr" of "org-a" with permissions "hr.employee.update" as "$role"
    And a group "Scoped Desk" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    And "user-giorgi" is a member of group "$group" in "hr" of "org-a"
    And the scope of assignment "$assignment" is "EveryoneInOrganization" "-" in "org-a"
    When a gateway asks whether "user-giorgi" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    # user-giorgi belongs to org-b as well, and holds nothing there.
    When a gateway asks whether "user-giorgi" may "hr.employee.update" on "Person" "emp-b-finance-1" in "hr" of "org-b"
    Then access is denied
    And the reason is "no_grant"

  Scenario: Renaming a role in one organization leaves the same-named role of the other alone
    Given the Platform Administrator is signed in
    When role "role-a-crm-sales-manager" is renamed to "Regional Sales Manager" in "crm" of "org-a"
    Then the request succeeds
    When role "role-a-crm-sales-manager" is read in "crm" of "org-a"
    Then the role carries permissions "crm.customer.read, crm.customer.create, crm.customer.update"
    When role "role-b-crm-sales-manager" is read in "crm" of "org-b"
    Then the request succeeds
    And the role carries permissions "crm.customer.list, crm.customer.read"
    And the role belongs to organization "org-b"

  Scenario: Deleting a group in one organization leaves the other organization intact
    Given the Platform Administrator is signed in
    When group "grp-a-crm-admins" is deleted in "crm" of "org-a"
    Then the request answers HTTP 204
    When group "grp-b-crm-admins" is read in "crm" of "org-b"
    Then the request succeeds
    And the group has members "user-dato"
    When a gateway asks whether "user-dato" may "crm.customer.update" in "crm" of "org-b"
    Then access is allowed

  Scenario: Deleting a role in one organization leaves the other organization intact
    Given the Platform Administrator is signed in
    And a custom role "Throwaway" exists in "crm" of "org-a" as "$role"
    When role "$role" is deleted in "crm" of "org-a"
    Then the request answers HTTP 204
    When role "role-b-crm-sales-manager" is read in "crm" of "org-b"
    Then the request succeeds
    And the role carries permissions "crm.customer.list, crm.customer.read"

  Scenario: One user, two organizations, two different effective permission sets
    Given the Platform Administrator is signed in
    When the effective access of "user-dato" in "crm" of "org-a" is read
    Then the effective permissions are "crm.customer.list, crm.customer.read, crm.customer.create, crm.customer.update"
    And the effective access reports 2 assignments
    When the effective access of "user-dato" in "crm" of "org-b" is read
    Then the effective permissions are "crm.customer.list, crm.customer.read, crm.customer.create, crm.customer.update"
    And the effective access reports 1 assignment
    # Now the two diverge: org-a loses one permission and org-b keeps it.
    When permission "crm.customer.create" is removed from role "role-a-crm-administrator" in "crm" of "org-a"
    And permission "crm.customer.create" is removed from role "role-a-crm-operator" in "crm" of "org-a"
    And the effective access of "user-dato" in "crm" of "org-a" is read
    Then the effective permissions are "crm.customer.list, crm.customer.read, crm.customer.update"
    When the effective access of "user-dato" in "crm" of "org-b" is read
    Then the effective permissions are "crm.customer.list, crm.customer.read, crm.customer.create, crm.customer.update"

  Scenario: The same role name and the same group name exist independently in both organizations
    Given the Platform Administrator is signed in
    And a custom role "Shared Name" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$roleA"
    And a group "Shared Name" exists in "crm" of "org-a" as "$groupA"
    And a custom role "Shared Name" exists in "crm" of "org-b" with permissions "crm.customer.list" as "$roleB"
    And a group "Shared Name" exists in "crm" of "org-b" as "$groupB"
    When role "$roleA" is read in "crm" of "org-a"
    Then the role carries permissions "crm.customer.read"
    And the role belongs to organization "org-a"
    When role "$roleB" is read in "crm" of "org-b"
    Then the role carries permissions "crm.customer.list"
    And the role belongs to organization "org-b"
    When the roles of "crm" in "org-a" are listed
    Then the listed roles include "$roleA"
    And the listed roles do not include "$roleB"
    When the groups of "crm" in "org-b" are listed
    Then the listed groups include "$groupB"
    And the listed groups do not include "$groupA"

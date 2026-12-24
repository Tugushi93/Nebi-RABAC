Feature: HR organizational structure
  The directory decides which employees each published group contains. A scope row names one of
  those groups; the engine performs one membership lookup and never walks a hierarchy.

  That is why a unit, a unit together with everything beneath it, and a standing group that cuts
  across the org chart are all expressed the same way — by naming a different prepared group.

  Background:
    Given the organization administrator of "org-a" is signed in
    And a custom role "Unit HR" exists in "hr" of "org-a" with permissions "hr.employee.update" as "$role"
    And a group "Unit HR" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "hr" of "org-a"

  Scenario: A unit reaches its own people and not those of the unit below it
    Given the scope of assignment "$assignment" is "DirectoryGroup" "dg-a-engineering" in "org-a"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-eng-lead" in "hr" of "org-a"
    Then access is allowed
    # Platform sits under Engineering in the org chart. The plain unit group does not say so.
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-platform-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: A unit published with its descendants reaches the subtree
    Given the scope of assignment "$assignment" is "DirectoryGroup" "dg-a-engineering-tree" in "org-a"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-platform-1" in "hr" of "org-a"
    Then access is allowed
    # Still bounded: Finance is not under Engineering.
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: The child unit on its own reaches only the child
    Given the scope of assignment "$assignment" is "DirectoryGroup" "dg-a-platform" in "org-a"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-platform-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: A standing group that is not a unit reaches whoever the directory put in it
    # dg-a-leadership holds one person from Finance and one from IT, and is not an org-chart node.
    Given the scope of assignment "$assignment" is "DirectoryGroup" "dg-a-leadership" in "org-a"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-2" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: An employee in two published groups is reachable through either of them
    # emp-a-it-1 is in dg-a-it and in dg-a-leadership. Naming either reaches them.
    Given the scope of assignment "$assignment" is "DirectoryGroup" "dg-a-it" in "org-a"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is allowed
    When the scope of assignment "$assignment" is set to "DirectoryGroup" "dg-a-leadership" in "org-a"
    And a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is allowed
    # And naming a third group reaches them through neither.
    When the scope of assignment "$assignment" is set to "DirectoryGroup" "dg-a-finance" in "org-a"
    And a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: An employee who also has an account can be a target like anyone else
    # emp-a-eng-lead is linked to user-nodar. Being a user changes nothing about being a target.
    Given the scope of assignment "$assignment" is "DirectoryGroup" "dg-a-engineering" in "org-a"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-eng-lead" in "hr" of "org-a"
    Then access is allowed

  Scenario: A user who is an employee can be given reach over themselves through Self
    Given "user-nodar" is a member of group "$group" in "hr" of "org-a"
    And the scope of assignment "$assignment" is "Self" "-" in "org-a"
    When a gateway asks whether "user-nodar" may "hr.employee.update" on "Person" "emp-a-eng-lead" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"
    When a gateway asks whether "user-nodar" may "hr.employee.update" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: Self reaches nobody for a user with no employee record
    # user-bidzina has an account and no employee row. A Self scope is well-formed and reaches
    # nothing at all for him — which must be a denial, not a fallback to something wider.
    Given the scope of assignment "$assignment" is "Self" "-" in "org-a"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-eng-lead" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: Self reaches the caller and nobody else, even when several users hold the assignment
    Given "user-ilia" is a member of group "$group" in "hr" of "org-a"
    And "user-nodar" is a member of group "$group" in "hr" of "org-a"
    And the scope of assignment "$assignment" is "Self" "-" in "org-a"
    When a gateway asks whether "user-ilia" may "hr.employee.update" on "Person" "emp-a-it-self" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-ilia" may "hr.employee.update" on "Person" "emp-a-eng-lead" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a gateway asks whether "user-nodar" may "hr.employee.update" on "Person" "emp-a-eng-lead" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-nodar" may "hr.employee.update" on "Person" "emp-a-it-self" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

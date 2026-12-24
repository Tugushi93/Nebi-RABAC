Feature: Changing the reach of an assignment
  Configuring scope replaces the whole set of rows. A narrowing change therefore takes effect in
  one commit, instead of leaving the assignment briefly reaching the union of old and new.

  Every scenario checks three things after the change: the stored rows, the targets that should
  now be out of reach, and the targets that should be unaffected. The permission itself is never
  touched by a scope change, so it is read back too.

  Background:
    Given the organization administrator of "org-a" is signed in
    And a custom role "Movable" exists in "hr" of "org-a" with permissions "hr.employee.update" as "$role"
    And a group "Movable" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "hr" of "org-a"

  Scenario: One row becomes two
    Given the scope of assignment "$assignment" is "DirectoryGroup" "dg-a-finance" in "org-a"
    When the scope of assignment "$assignment" in "org-a" is set to:
      | Kind           | Value        |
      | DirectoryGroup | dg-a-finance |
      | DirectoryGroup | dg-a-it      |
    Then the request succeeds
    When the scope of assignment "$assignment" in "org-a" is read
    Then the assignment has exactly the scopes:
      | Kind           | Value        |
      | DirectoryGroup | dg-a-finance |
      | DirectoryGroup | dg-a-it      |
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is allowed
    When role "$role" is read in "hr" of "org-a"
    Then the role carries permissions "hr.employee.update"

  Scenario: Two rows become one
    Given the scope of assignment "$assignment" in "org-a" is:
      | Kind           | Value        |
      | DirectoryGroup | dg-a-finance |
      | DirectoryGroup | dg-a-it      |
    When the scope of assignment "$assignment" is set to "DirectoryGroup" "dg-a-finance" in "org-a"
    Then the request succeeds
    When the scope of assignment "$assignment" in "org-a" is read
    Then the assignment has exactly the scopes:
      | Kind           | Value        |
      | DirectoryGroup | dg-a-finance |
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed

  Scenario: Three rows become a different two
    Given the scope of assignment "$assignment" in "org-a" is:
      | Kind           | Value            |
      | DirectoryGroup | dg-a-finance     |
      | DirectoryGroup | dg-a-it          |
      | DirectoryGroup | dg-a-engineering |
    When the scope of assignment "$assignment" in "org-a" is set to:
      | Kind           | Value            |
      | DirectoryGroup | dg-a-engineering |
      | Person         | emp-a-finance-1  |
    Then the request succeeds
    When the scope of assignment "$assignment" in "org-a" is read
    Then the assignment has exactly the scopes:
      | Kind           | Value            |
      | DirectoryGroup | dg-a-engineering |
      | Person         | emp-a-finance-1  |
    # Dropped: the IT unit entirely, and everyone in Finance except the named person.
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-2" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    # Kept.
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is allowed

  Scenario Outline: A reach can be replaced by one of a different kind
    Given the scope of assignment "$assignment" is "<fromKind>" "<fromValue>" in "org-a"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "<wasAllowed>" in "hr" of "org-a"
    Then access is allowed
    When the scope of assignment "$assignment" is set to "<toKind>" "<toValue>" in "org-a"
    Then the request succeeds
    When the scope of assignment "$assignment" in "org-a" is read
    Then the assignment has exactly 1 scope row
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "<nowAllowed>" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "<nowDenied>" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

    Examples:
      | fromKind               | fromValue       | toKind                 | toValue         | wasAllowed      | nowAllowed      | nowDenied       |
      | DirectoryGroup         | dg-a-finance    | Person                 | emp-a-it-1      | emp-a-finance-1 | emp-a-it-1      | emp-a-finance-1 |
      | Person                 | emp-a-it-1      | DirectoryGroup         | dg-a-finance    | emp-a-it-1      | emp-a-finance-1 | emp-a-it-1      |
      | EveryoneInOrganization | -               | DirectoryGroup         | dg-a-finance    | emp-a-it-1      | emp-a-finance-1 | emp-a-it-1      |

  Scenario: A narrow reach can be widened to the whole organization
    Given the scope of assignment "$assignment" is "DirectoryGroup" "dg-a-finance" in "org-a"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is denied
    When the scope of assignment "$assignment" is set to "EveryoneInOrganization" "-" in "org-a"
    Then the request succeeds
    When the scope of assignment "$assignment" in "org-a" is read
    Then the assignment has exactly the scopes:
      | Kind                   | Value |
      | EveryoneInOrganization |       |
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-b-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: Several rows can be removed in one call, leaving the permission in place
    Given the scope of assignment "$assignment" in "org-a" is:
      | Kind           | Value           |
      | DirectoryGroup | dg-a-finance    |
      | Person         | emp-a-it-1      |
      | Person         | emp-a-eng-1     |
    When the scope of assignment "$assignment" in "org-a" is removed
    Then the request answers HTTP 204
    When the scope of assignment "$assignment" in "org-a" is read
    Then the assignment reaches nothing
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"
    And the assignments considered were "$assignment"
    When role "$role" is read in "hr" of "org-a"
    Then the role carries permissions "hr.employee.update"

  Scenario: An assignment with no rows can be given several at once
    When the scope of assignment "$assignment" in "org-a" is read
    Then the assignment reaches nothing
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"
    When the scope of assignment "$assignment" in "org-a" is set to:
      | Kind           | Value        |
      | DirectoryGroup | dg-a-finance |
      | Person         | emp-a-it-1   |
    Then the request succeeds
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: A target reachable through a second assignment survives a narrowing of the first
    # Removing a reach denies only what nothing else independently allows.
    Given a custom role "Second" exists in "hr" of "org-a" with permissions "hr.employee.update" as "$secondRole"
    And a group "Second" exists in "hr" of "org-a" as "$secondGroup"
    And role "$secondRole" is assigned to group "$secondGroup" in "hr" of "org-a" as "$secondAssignment"
    And "user-bidzina" is a member of group "$secondGroup" in "hr" of "org-a"
    And the scope of assignment "$secondAssignment" is "Person" "emp-a-it-1" in "org-a"
    And the scope of assignment "$assignment" in "org-a" is:
      | Kind           | Value        |
      | DirectoryGroup | dg-a-finance |
      | DirectoryGroup | dg-a-it      |
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is allowed
    When the scope of assignment "$assignment" is set to "DirectoryGroup" "dg-a-finance" in "org-a"
    Then the request succeeds
    # The IT employee is still reachable — through the other assignment, which was not narrowed.
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "$secondAssignment"
    # Somebody only the narrowed assignment ever reached is now out of reach.
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-self" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

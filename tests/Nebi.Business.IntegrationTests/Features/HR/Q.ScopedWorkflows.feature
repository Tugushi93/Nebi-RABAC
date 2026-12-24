Feature: Scoped workflows across several assignments
  What a person may do in HR is decided assignment by assignment: each one pairs the permissions
  of its role with the reach configured on it, and the two halves never cross between them.

  These are the shapes that show it: different permissions in different units, one role handed to
  two groups with two different reaches, and two assignments inside a single group.

  Background:
    Given the organization administrator of "org-a" is signed in

  Scenario: Different permissions in different units
    # Group A: HR Manager — read and update — over Finance and IT.
    # Group B: HR Viewer  — read only       — over Engineering.
    Given a custom role "Scoped Manager" exists in "hr" of "org-a" with permissions "hr.employee.read, hr.employee.update" as "$manager"
    And a group "Manager desk" exists in "hr" of "org-a" as "$groupA"
    And role "$manager" is assigned to group "$groupA" in "hr" of "org-a" as "$assignmentA"
    And "user-bidzina" is a member of group "$groupA" in "hr" of "org-a"
    And the scope of assignment "$assignmentA" in "org-a" is:
      | Kind           | Value        |
      | DirectoryGroup | dg-a-finance |
      | DirectoryGroup | dg-a-it      |
    And a custom role "Scoped Viewer" exists in "hr" of "org-a" with permissions "hr.employee.read" as "$viewer"
    And a group "Viewer desk" exists in "hr" of "org-a" as "$groupB"
    And role "$viewer" is assigned to group "$groupB" in "hr" of "org-a" as "$assignmentB"
    And "user-bidzina" is a member of group "$groupB" in "hr" of "org-a"
    And the scope of assignment "$assignmentB" is "DirectoryGroup" "dg-a-engineering" in "org-a"

    # Read: Finance, IT and Engineering yes; anyone else no.
    When a gateway asks whether "user-bidzina" may "hr.employee.read" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignmentA"
    When a gateway asks whether "user-bidzina" may "hr.employee.read" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignmentA"
    When a gateway asks whether "user-bidzina" may "hr.employee.read" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignmentB"
    When a gateway asks whether "user-bidzina" may "hr.employee.read" on "Person" "emp-a-platform-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

    # Update: Finance and IT yes; Engineering no, because the assignment that reaches Engineering
    # does not carry the update permission.
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    And the assignments considered were "$assignmentA"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-platform-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

    # Narrow Group A to Finance alone. IT falls out of both columns at once.
    When the scope of assignment "$assignmentA" is set to "DirectoryGroup" "dg-a-finance" in "org-a"
    Then the request succeeds
    When a gateway asks whether "user-bidzina" may "hr.employee.read" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is denied
    When a gateway asks whether "user-bidzina" may "hr.employee.read" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.employee.read" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is allowed

    # Drop the Group B membership. Engineering goes with it.
    When "user-bidzina" is removed from group "$groupB" in "hr" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "hr.employee.read" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    And the assignments considered were "$assignmentA"
    When a gateway asks whether "user-bidzina" may "hr.employee.read" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed

    # Restore it, and Engineering comes back exactly as before.
    When "user-bidzina" is added to group "$groupB" in "hr" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "hr.employee.read" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignmentB"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is denied

  Scenario Outline: One role, two groups, two reaches
    # The role is identical in both assignments. What differs is where each assignment reaches,
    # so membership alone decides which employees the user can touch.
    Given a custom role "Scoped Manager" exists in "hr" of "org-a" with permissions "hr.employee.update" as "$role"
    And a group "Finance desk" exists in "hr" of "org-a" as "$finance"
    And a group "IT desk" exists in "hr" of "org-a" as "$it"
    And role "$role" is assigned to group "$finance" in "hr" of "org-a" as "$financeAssignment"
    And role "$role" is assigned to group "$it" in "hr" of "org-a" as "$itAssignment"
    And the scope of assignment "$financeAssignment" is "DirectoryGroup" "dg-a-finance" in "org-a"
    And the scope of assignment "$itAssignment" is "DirectoryGroup" "dg-a-it" in "org-a"
    And "<user>" is a member of the groups "<membership>" in "hr" of "org-a"
    When a gateway asks whether "<user>" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is <financeVerdict>
    When a gateway asks whether "<user>" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is <itVerdict>

    Examples:
      | user         | membership      | financeVerdict | itVerdict |
      | user-bidzina | $finance        | allowed        | denied    |
      | user-bidzina | $it             | denied         | allowed   |
      | user-bidzina | $finance, $it   | allowed        | allowed   |
      | user-bidzina | -               | denied         | denied    |

  Scenario: Changing the reach of one assignment never touches the other
    Given a custom role "Scoped Manager" exists in "hr" of "org-a" with permissions "hr.employee.update" as "$role"
    And a group "Finance desk" exists in "hr" of "org-a" as "$finance"
    And a group "IT desk" exists in "hr" of "org-a" as "$it"
    And role "$role" is assigned to group "$finance" in "hr" of "org-a" as "$financeAssignment"
    And role "$role" is assigned to group "$it" in "hr" of "org-a" as "$itAssignment"
    And the scope of assignment "$financeAssignment" is "DirectoryGroup" "dg-a-finance" in "org-a"
    And the scope of assignment "$itAssignment" is "DirectoryGroup" "dg-a-it" in "org-a"
    When the scope of assignment "$financeAssignment" is set to "DirectoryGroup" "dg-a-engineering" in "org-a"
    Then the request succeeds
    When the scope of assignment "$itAssignment" in "org-a" is read
    Then the assignment has exactly the scopes:
      | Kind           | Value   |
      | DirectoryGroup | dg-a-it |
    When the scope of assignment "$financeAssignment" in "org-a" is read
    Then the assignment has exactly the scopes:
      | Kind           | Value            |
      | DirectoryGroup | dg-a-engineering |

  Scenario: Two assignments in the same group keep their own reaches
    # Mandatory shape: one group, two roles, two different scopes. Read reaches Finance only and
    # update reaches IT only, even though a single membership carries both.
    Given a custom role "Unit Viewer" exists in "hr" of "org-a" with permissions "hr.employee.read" as "$viewer"
    And a custom role "Unit Editor" exists in "hr" of "org-a" with permissions "hr.employee.update" as "$editor"
    And a group "Shared desk" exists in "hr" of "org-a" as "$group"
    And role "$viewer" is assigned to group "$group" in "hr" of "org-a" as "$viewAssignment"
    And role "$editor" is assigned to group "$group" in "hr" of "org-a" as "$editAssignment"
    And "user-bidzina" is a member of group "$group" in "hr" of "org-a"
    And the scope of assignment "$viewAssignment" is "DirectoryGroup" "dg-a-finance" in "org-a"
    And the scope of assignment "$editAssignment" is "DirectoryGroup" "dg-a-it" in "org-a"
    When a gateway asks whether "user-bidzina" may "hr.employee.read" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "$viewAssignment"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    And the assignments considered were "$editAssignment"
    When a gateway asks whether "user-bidzina" may "hr.employee.read" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    And the assignments considered were "$viewAssignment"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "$editAssignment"

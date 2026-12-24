Feature: The same-assignment invariant
  A permission and the reach it is exercised through must come from the same assignment.

  Holding "may update employees" through one assignment and "reaches the IT department" through a
  second is not "may update IT employees". The second assignment describes the reach of a
  different role, and combining the two would invent an assignment nobody ever made. Only assignments
  that carry the permission may contribute scope rows.

  Scenario: A permission from one assignment is not scoped by another
    # user-zura is in two groups. assignment-a-hr-manager-unscoped carries hr.employee.update and has
    # no scope rows at all; assignment-a-hr-viewer reaches dg-a-it but carries no update permission.
    When a gateway asks whether "user-zura" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then the decision endpoint answers HTTP 200
    And access is denied
    And the reason is "no_scope_row"
    And the assignments considered were "assignment-a-hr-manager-unscoped"

  Scenario: The reach that was not borrowed is genuinely his through the other assignment
    # Proof that the denial above is the invariant and not a missing membership: the very same
    # target is reachable for the permission the viewer assignment does carry.
    When a gateway asks whether "user-zura" may "hr.employee.read" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-hr-viewer"
    When a gateway asks whether "user-zura" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is denied

  Scenario: Nor is it scoped by the Person row on the other assignment
    # assignment-a-hr-viewer also names emp-a-finance-2 directly. That row is just as unavailable.
    When a gateway asks whether "user-zura" may "hr.employee.read" on "Person" "emp-a-finance-2" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-zura" may "hr.employee.update" on "Person" "emp-a-finance-2" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"

  Scenario: A permission with no reach is denied even where no second assignment exists
    # user-tamar is only in the unscoped group, so there is nothing to borrow from in the first
    # place. The reason code is the same, which is the point: it describes the assignment, not the user.
    When a gateway asks whether "user-tamar" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"
    And the assignments considered were "assignment-a-hr-manager-unscoped"

  Scenario: Two assignments built in one scenario behave the same way
    # The same shape, constructed from nothing through the public API rather than read from the seed.
    # First the assignment that has a reach and no update permission.
    Given the organization administrator of "org-a" is signed in
    And a custom role "Reader" exists in "hr" of "org-a" with permissions "hr.employee.read"
    And a group "Readers" exists in "hr" of "org-a"
    And role "the role Reader" is assigned to group "the group Readers" in "hr" of "org-a"
    And "user-bidzina" is a member of group "the group Readers" in "hr" of "org-a"
    And the scope of assignment "the assignment" is "DirectoryGroup" "dg-a-finance" in "org-a"

    # Then the assignment that has the update permission and no reach. From here on, "the
    # assignment" is this second one.
    Given a custom role "Updater" exists in "hr" of "org-a" with permissions "hr.employee.update"
    And a group "Updaters" exists in "hr" of "org-a"
    And role "the role Updater" is assigned to group "the group Updaters" in "hr" of "org-a"
    And "user-bidzina" is a member of group "the group Updaters" in "hr" of "org-a"

    # The reader assignment reaches Finance. The updater assignment reaches nobody.
    When a gateway asks whether "user-bidzina" may "hr.employee.read" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"

    # Giving the updater assignment its own reach is what makes the update allowed, and it is
    # reported through that assignment and not the reader one.
    When the scope of assignment "the assignment" is set to "DirectoryGroup" "dg-a-finance" in "org-a"
    Then the request succeeds
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "the assignment"

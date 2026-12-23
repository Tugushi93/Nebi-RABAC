Feature: The same-assignment invariant, assignment by assignment
  A permission and the reach it is exercised through must come from the same assignment. Four
  assignments, each wrong in its own way, and only one of them can produce an allow.

  | Assignment | Carries the permission | Has a reach            |
  | A          | yes                    | none at all            |
  | B          | no                     | reaches the target     |
  | C          | yes                    | reaches somebody else  |
  | D          | yes                    | reaches the target     |

  A and B together are the classic mistake: one of them knows what may be done and the other
  knows to whom, and combining them would invent a grant nobody made.

  Background:
    Given the organization administrator of "org-a" is signed in

    # A — the update permission, no scope rows.
    And a custom role "A Unscoped Editor" exists in "hr" of "org-a" with permissions "hr.employee.update" as "$roleA"
    And a group "A desk" exists in "hr" of "org-a" as "$groupA"
    And role "$roleA" is assigned to group "$groupA" in "hr" of "org-a" as "$grantA"
    And "user-bidzina" is a member of group "$groupA" in "hr" of "org-a"

    # B — reaches the target, carries only a read permission.
    And a custom role "B Reader" exists in "hr" of "org-a" with permissions "hr.employee.read" as "$roleB"
    And a group "B desk" exists in "hr" of "org-a" as "$groupB"
    And role "$roleB" is assigned to group "$groupB" in "hr" of "org-a" as "$grantB"
    And "user-bidzina" is a member of group "$groupB" in "hr" of "org-a"
    And the scope of assignment "$grantB" is "Person" "emp-a-it-1" in "org-a"

  Scenario: A permission with no reach is not scoped by another assignment that has one
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then the decision endpoint answers HTTP 200
    And access is denied
    And the reason is "no_scope_row"
    And the assignments considered were "$grantA"
    # The reach is genuinely his — for the permission the other assignment actually carries.
    When a gateway asks whether "user-bidzina" may "hr.employee.read" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "$grantB"

  Scenario: An assignment carrying the permission with an unrelated reach does not borrow one either
    # C joins the picture: it carries the permission and reaches somebody else entirely. Now two
    # assignments carry the permission, so scope rows exist — none of them reach this target.
    Given a custom role "C Finance Editor" exists in "hr" of "org-a" with permissions "hr.employee.update" as "$roleC"
    And a group "C desk" exists in "hr" of "org-a" as "$groupC"
    And role "$roleC" is assigned to group "$groupC" in "hr" of "org-a" as "$grantC"
    And "user-bidzina" is a member of group "$groupC" in "hr" of "org-a"
    And the scope of assignment "$grantC" is "Person" "emp-a-finance-1" in "org-a"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    And the assignments considered were "$grantA, $grantC"
    # C reaches its own person perfectly well.
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "$grantC"

  Scenario: Only an assignment holding both halves allows, and removing it denies again
    Given a custom role "C Finance Editor" exists in "hr" of "org-a" with permissions "hr.employee.update" as "$roleC"
    And a group "C desk" exists in "hr" of "org-a" as "$groupC"
    And role "$roleC" is assigned to group "$groupC" in "hr" of "org-a" as "$grantC"
    And "user-bidzina" is a member of group "$groupC" in "hr" of "org-a"
    And the scope of assignment "$grantC" is "Person" "emp-a-finance-1" in "org-a"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is denied

    # D — the permission and the reach, on one assignment.
    Given a custom role "D Complete Editor" exists in "hr" of "org-a" with permissions "hr.employee.update" as "$roleD"
    And a group "D desk" exists in "hr" of "org-a" as "$groupD"
    And role "$roleD" is assigned to group "$groupD" in "hr" of "org-a" as "$grantD"
    And "user-bidzina" is a member of group "$groupD" in "hr" of "org-a"
    And the scope of assignment "$grantD" is "Person" "emp-a-it-1" in "org-a"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "$grantD"

    # Take D away and the other three fall back to exactly what they were worth: nothing.
    When role "$roleD" is unassigned from group "$groupD" in "hr" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    And the assignments considered were "$grantA, $grantC"

  Scenario: Widening the reach of the assignment that carries the permission is what allows
    # The same end state reached the other way: instead of adding an assignment, give the one
    # that already carries the permission a reach of its own.
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"
    When the scope of assignment "$grantA" is set to "Person" "emp-a-it-1" in "org-a"
    Then the request succeeds
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "$grantA"
    # And removing the permission from the other assignment changes nothing, because it never
    # contributed anything to this decision.
    When permission "hr.employee.read" is removed from role "$roleB" in "hr" of "org-a"
    And a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is allowed

  Scenario: An assignment that carries no matching permission contributes nothing at all
    # B reaches emp-a-it-1 and carries only hr.employee.read. For hr.vacation.approve — which
    # nothing the user holds carries — the answer is no_grant, not a scope denial, and B is not
    # reported as considered.
    When a gateway asks whether "user-bidzina" may "hr.vacation.approve" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    And no assignment is reported

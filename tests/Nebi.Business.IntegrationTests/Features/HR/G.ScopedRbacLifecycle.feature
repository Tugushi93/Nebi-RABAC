Feature: HR scoped RBAC lifecycle
  In HR a permission is not enough. The permission says what may be done; the scope of the
  assignment that carries it says to whom, and both must come from the same assignment.

  Scope is configured per assignment rather than per role or per user, so the same role handed to
  two groups can reach two different sets of people. Replacing the rows rather than appending them
  is what lets a narrowing change take effect in one commit.

  Scenario: Building, narrowing, moving and removing the reach of an HR assignment
    # 1. An active member of org-a who holds nothing in HR.
    Given the organization administrator of "org-a" is signed in
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_grant"

    # 2 to 5. A role, a permission, a group, an assignment and a member.
    When a custom role "Finance HR" is created in "hr" of "org-a"
    Then the request answers HTTP 201
    When permission "hr.employee.update" is attached to role "the role" in "hr" of "org-a"
    Then the request answers HTTP 204
    When a group "Finance HR" is created in "hr" of "org-a"
    Then the request answers HTTP 201
    When role "the role" is assigned to group "the group" in "hr" of "org-a"
    Then the request answers HTTP 201
    When "user-bidzina" is added to group "the group" in "hr" of "org-a"
    Then the request answers HTTP 204

    # 6. The permission is held and reaches nobody. That is a different mistake from asking about
    # somebody outside a configured reach, and it has its own reason code.
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"
    And the assignments considered were "the assignment"

    # 7 and 8. Finance, named as a directory group the directory publishes already flattened.
    When the scope of assignment "the assignment" is set to "DirectoryGroup" "dg-a-finance" in "org-a"
    Then the request succeeds
    And the assignment reaches "DirectoryGroup" "dg-a-finance"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "the assignment"

    # 9. Somebody in the same organization, in another unit.
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

    # 10 and 11. Moving the reach replaces it: the two sets are never briefly united.
    When the scope of assignment "the assignment" is set to "DirectoryGroup" "dg-a-it" in "org-a"
    Then the request succeeds
    And the assignment has exactly 1 scope row
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

    # 12 and 13. Removing the rows narrows the assignment to nobody, not to everybody.
    When the scope of assignment "the assignment" in "org-a" is removed
    Then the request answers HTTP 204
    When the scope of assignment "the assignment" in "org-a" is read
    Then the assignment reaches nothing
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"

  Scenario Outline: Every supported scope kind reaches exactly what it names
    # One assignment, one scope row, two questions — one inside the reach and one outside it.
    # Person and DirectoryGroup name a value; Self, EveryoneInOrganization and
    # AllBrandsOfOrganization take their meaning from the asker and the assignment itself.
    Given the organization administrator of "org-a" is signed in
    And a custom role "Scoped HR" exists in "hr" of "org-a" with permissions "<permission>"
    And a group "Scoped HR" exists in "hr" of "org-a"
    And role "the role" is assigned to group "the group" in "hr" of "org-a"
    And "<user>" is a member of group "the group" in "hr" of "org-a"
    And the scope of assignment "the assignment" is "<kind>" "<value>" in "org-a"
    When a gateway asks whether "<user>" may "<permission>" on "<dimension>" "<target>" in "hr" of "org-a"
    Then access is <verdict>
    And the reason is "<reason>"

    Examples: Person — one named employee
      | kind   | value           | user         | permission         | dimension | target          | verdict | reason               |
      | Person | emp-a-finance-1 | user-bidzina | hr.employee.update | Person    | emp-a-finance-1 | allowed | allowed              |
      | Person | emp-a-finance-1 | user-bidzina | hr.employee.update | Person    | emp-a-it-1      | denied  | target_outside_scope |

    Examples: DirectoryGroup — a unit, a subtree or a standing group, all by name
      | kind           | value                 | user         | permission         | dimension | target            | verdict | reason               |
      | DirectoryGroup | dg-a-finance          | user-bidzina | hr.employee.update | Person    | emp-a-finance-2   | allowed | allowed              |
      | DirectoryGroup | dg-a-finance          | user-bidzina | hr.employee.update | Person    | emp-a-it-1        | denied  | target_outside_scope |
      | DirectoryGroup | dg-a-engineering      | user-bidzina | hr.employee.update | Person    | emp-a-platform-1  | denied  | target_outside_scope |
      | DirectoryGroup | dg-a-engineering-tree | user-bidzina | hr.employee.update | Person    | emp-a-platform-1  | allowed | allowed              |
      | DirectoryGroup | dg-a-leadership       | user-bidzina | hr.employee.update | Person    | emp-a-it-1        | allowed | allowed              |

    Examples: Self — the caller's own employee record, and nobody else's
      | kind | value | user      | permission         | dimension | target        | verdict | reason               |
      | Self | -     | user-ilia | hr.employee.update | Person    | emp-a-it-self | allowed | allowed              |
      | Self | -     | user-ilia | hr.employee.update | Person    | emp-a-it-1    | denied  | target_outside_scope |

    Examples: EveryoneInOrganization — the whole organization, and no further
      | kind                   | value | user         | permission         | dimension | target          | verdict | reason               |
      | EveryoneInOrganization | -     | user-bidzina | hr.employee.update | Person    | emp-a-it-1      | allowed | allowed              |
      | EveryoneInOrganization | -     | user-bidzina | hr.employee.update | Person    | emp-b-finance-1 | denied  | target_outside_scope |

    Examples: Brand — a different dimension entirely
      | kind  | value      | user         | permission            | dimension | target     | verdict | reason               |
      | Brand | brand-a-1  | user-bidzina | hr.brand-report.read  | Brand     | brand-a-1  | allowed | allowed              |
      | Brand | brand-a-1  | user-bidzina | hr.brand-report.read  | Brand     | brand-a-2  | denied  | target_outside_scope |

    Examples: AllBrandsOfOrganization — every brand of this organization only
      | kind                    | value | user         | permission           | dimension | target    | verdict | reason               |
      | AllBrandsOfOrganization | -     | user-bidzina | hr.brand-report.read | Brand     | brand-a-2 | allowed | allowed              |
      | AllBrandsOfOrganization | -     | user-bidzina | hr.brand-report.read | Brand     | brand-b-1 | denied  | target_outside_scope |

  Scenario: A scope row of the wrong dimension is not consulted
    # The assignment carries a Person permission and a Brand reach. The brand row is of another
    # dimension, so it is never considered and the decision is no_scope_row, not an accidental allow.
    Given the organization administrator of "org-a" is signed in
    And a custom role "Mixed HR" exists in "hr" of "org-a" with permissions "hr.employee.update"
    And a group "Mixed HR" exists in "hr" of "org-a"
    And role "the role" is assigned to group "the group" in "hr" of "org-a"
    And "user-bidzina" is a member of group "the group" in "hr" of "org-a"
    And the scope of assignment "the assignment" is "Brand" "brand-a-1" in "org-a"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"

  Scenario: The same role reaches different people through two assignments
    # grp-a-hr-eng-unit and grp-a-hr-eng-tree both hold role-a-hr-manager. The reach is a property
    # of the assignment, so one sees Engineering and the other sees Engineering and Platform.
    When a gateway asks whether "user-rusudan" may "hr.employee.update" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-hr-eng-unit"
    When a gateway asks whether "user-rusudan" may "hr.employee.update" on "Person" "emp-a-platform-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a gateway asks whether "user-vano" may "hr.employee.update" on "Person" "emp-a-platform-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-hr-eng-tree"

  Scenario: A scope-bearing permission asked without a target is not a decision anybody can act on
    When a gateway asks whether "user-nino" may "hr.employee.update" in "hr" of "org-a"
    Then the decision endpoint answers HTTP 200
    And access is denied
    And the reason is "target_missing"

  Scenario: A permission with no scope dimension needs no target at all
    When a gateway asks whether "user-nino" may "hr.profile.read" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-hr-manager"

  Scenario: A collection permission asked as a decision needs a target, and asked as a collection answers with the reach
    # hr.employee.list is a Person-dimension permission. Per record it is decided like any other;
    # as a collection it is resolved into the reach the listing filters by.
    When a gateway asks whether "user-nino" may "hr.employee.list" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_missing"
    When a gateway asks whether "user-nino" may "hr.employee.list" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    When a product service resolves the scope of "user-nino" for "hr.employee.list" in "hr" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the directory groups "dg-a-finance"

  Scenario: Scope cannot be configured on a product that evaluates none
    Given the organization administrator of "org-a" is signed in
    And a custom role "Chat Lead" exists in "chat" of "org-a"
    And a group "Chat Leads" exists in "chat" of "org-a"
    And role "the role" is assigned to group "the group" in "chat" of "org-a"
    When the scope of assignment "the assignment" is set to "Person" "emp-a-finance-1" in "chat" of "org-a"
    # Chat is Standard RBAC and exposes no scope surface at all: the route does not exist, so the
    # refusal is a 404 from routing rather than a 400 from a handler. Nothing in Chat can be given a reach.
    Then the request is refused with HTTP 404

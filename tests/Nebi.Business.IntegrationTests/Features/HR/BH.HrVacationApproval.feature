Feature: HR vacation approval authorization
  hr.vacation.approve is a Person-scoped key: the engine decides whether the actor holds it over
  the employee whose vacation is in question. Whether the vacation may actually be approved —
  dates, balances, status, self-approval policy — is HR's workflow and is not decided here.

  Seeded org-a: Finance (emp-a-finance-1, emp-a-finance-2), IT (emp-a-it-1, emp-a-it-self ⇄
  user-ilia), Engineering (emp-a-eng-1, emp-a-eng-lead ⇄ user-nodar), Platform under
  Engineering (emp-a-platform-1), and org-b Finance (emp-b-finance-1).
  Manager A: user-nino, HR Manager over dg-a-finance (seeded).
  Manager B: user-rusudan, HR Manager over dg-a-engineering (seeded).
  Manager C, Approver D and User E are built here.

  Scenario: Manager A approves inside Finance and not inside Engineering
    When a gateway asks whether "user-nino" may "hr.vacation.approve" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-hr-manager"
    When a gateway asks whether "user-nino" may "hr.vacation.approve" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    And the assignments considered were "assignment-a-hr-manager"
    When a product service resolves the scope of "user-nino" for "hr.vacation.approve" in "hr" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the directory groups "dg-a-finance"

  Scenario: Manager B approves inside Engineering and not inside Finance
    When a gateway asks whether "user-rusudan" may "hr.vacation.approve" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-hr-eng-unit"
    When a gateway asks whether "user-rusudan" may "hr.vacation.approve" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    # The direct unit does not reach the Platform unit beneath Engineering.
    When a gateway asks whether "user-rusudan" may "hr.vacation.approve" on "Person" "emp-a-platform-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: Manager C approves within both units and not outside them
    Given the organization administrator of "org-a" is signed in
    And a custom role "Finance and Engineering Approver" exists in "hr" of "org-a" with permissions "hr.vacation.approve, hr.profile.read" as "$role"
    And a group "Dual-unit approvers" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "hr" of "org-a"
    When the scope of assignment "$assignment" in "hr" of "org-a" is set to:
      | Kind           | Value                 |
      | DirectoryGroup | dg-a-finance          |
      | DirectoryGroup | dg-a-engineering-tree |
    Then the request succeeds
    When a gateway asks whether "user-bidzina" may "hr.vacation.approve" on "Person" "emp-a-finance-2" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.vacation.approve" on "Person" "emp-a-platform-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.vacation.approve" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a product service resolves the scope of "user-bidzina" for "hr.vacation.approve" in "hr" of "org-a"
    Then the scope lists exactly the directory groups "dg-a-engineering-tree, dg-a-finance"

  Scenario: Approver D reaches exactly the one named employee
    Given the organization administrator of "org-a" is signed in
    And a custom role "Named approver" exists in "hr" of "org-a" with permissions "hr.vacation.approve" as "$role"
    And a group "Named approvers" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "hr" of "org-a"
    And the scope of assignment "$assignment" is "Person" "emp-a-it-1" in "hr" of "org-a"
    When a gateway asks whether "user-bidzina" may "hr.vacation.approve" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.vacation.approve" on "Person" "emp-a-it-self" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a product service resolves the scope of "user-bidzina" for "hr.vacation.approve" in "hr" of "org-a"
    Then the scope lists exactly the persons "emp-a-it-1"
    And the scope lists no directory groups

  Scenario: User E holds no approval permission, and a reach without the key grants nothing
    # Giorgi is an HR Viewer over IT: a reach, but no vacation.approve.
    When a gateway asks whether "user-giorgi" may "hr.vacation.approve" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    And no assignment is reported
    When a gateway asks whether "user-levan" may "hr.vacation.approve" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    # Tamar holds the key with no reach at all.
    When a gateway asks whether "user-tamar" may "hr.vacation.approve" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"
    And the assignments considered were "assignment-a-hr-manager-unscoped"

  Scenario: Missing, unknown and foreign targets
    When a gateway asks whether "user-nino" may "hr.vacation.approve" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_missing"
    When a gateway asks whether "user-nino" may "hr.vacation.approve" on "Person" "emp-nobody" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_missing"
    When a gateway asks whether "user-nino" may "hr.vacation.approve" on "Person" "emp-b-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a gateway asks whether "user-nino" may "hr.vacation.approve" on "Brand" "brand-a-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_missing"

  Scenario: A disabled manager, a disabled membership and a disabled HR product are each refused for their own reason
    When the account of "user-nino" is disabled
    When a gateway asks whether "user-nino" may "hr.vacation.approve" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "user_disabled"
    When the account of "user-nino" is reactivated
    When the membership of "user-nino" in "org-a" is disabled
    When a gateway asks whether "user-nino" may "hr.vacation.approve" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"
    When the membership of "user-nino" in "org-a" is reactivated
    Given the Platform Administrator is signed in
    When product "hr" is disabled for organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-nino" may "hr.vacation.approve" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "product_not_enabled_for_organization"
    When product "hr" is enabled for organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-nino" may "hr.vacation.approve" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed

  Scenario: Removing the permission, the scope or the group membership revokes approval at once
    Given the organization administrator of "org-a" is signed in
    And a custom role "Revocable approver" exists in "hr" of "org-a" with permissions "hr.vacation.approve" as "$role"
    And a group "Revocable approvers" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "hr" of "org-a"
    And the scope of assignment "$assignment" is "DirectoryGroup" "dg-a-finance" in "hr" of "org-a"
    When a gateway asks whether "user-bidzina" may "hr.vacation.approve" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    When permission "hr.vacation.approve" is removed from role "$role" in "hr" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "hr.vacation.approve" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When permission "hr.vacation.approve" is attached to role "$role" in "hr" of "org-a"
    Then the request answers HTTP 204
    When the scope of assignment "$assignment" in "hr" of "org-a" is removed
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "hr.vacation.approve" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"
    When the scope of assignment "$assignment" is set to "DirectoryGroup" "dg-a-finance" in "hr" of "org-a"
    Then the request succeeds
    When "user-bidzina" is removed from group "$group" in "hr" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "hr.vacation.approve" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_grant"

  Scenario: Several assignments keep the same-assignment invariant for approvals
    # Nino approves over Finance. A second assignment gives her profile.read over the Engineering subtree;
    # that reach must not make approvals reach Engineering.
    Given the organization administrator of "org-a" is signed in
    And a custom role "Profile only" exists in "hr" of "org-a" with permissions "hr.profile.read" as "$role"
    And a group "Profile readers" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    And "user-nino" is a member of group "$group" in "hr" of "org-a"
    And the scope of assignment "$assignment" is "DirectoryGroup" "dg-a-engineering-tree" in "hr" of "org-a"
    When a gateway asks whether "user-nino" may "hr.vacation.approve" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    And the assignments considered were "assignment-a-hr-manager"
    When a gateway asks whether "user-nino" may "hr.vacation.approve" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-hr-manager"

  Scenario: Self approval — the observed authorization behaviour, reported and not changed
    # Nodar is emp-a-eng-lead, in Engineering. Given an approver role over the Engineering subtree,
    # his own record is inside his reach, so the engine allows: it answers "does the actor hold the
    # key over this employee" and nothing about who the employee is. Whether an employee may approve
    # their own vacation is an HR business policy, to be enforced by HR (see 09_Remaining_Defects_And_Decisions).
    Given the organization administrator of "org-a" is signed in
    And a custom role "Engineering approver" exists in "hr" of "org-a" with permissions "hr.vacation.approve" as "$role"
    And a group "Engineering approvers" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    And "user-nodar" is a member of group "$group" in "hr" of "org-a"
    And the scope of assignment "$assignment" is "DirectoryGroup" "dg-a-engineering-tree" in "hr" of "org-a"
    When a gateway asks whether "user-nodar" may "hr.vacation.approve" on "Person" "emp-a-eng-lead" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"
    # With a Self reach the same holds, and only for himself.
    When the scope of assignment "$assignment" is set to "Self" "-" in "hr" of "org-a"
    Then the request succeeds
    When a gateway asks whether "user-nodar" may "hr.vacation.approve" on "Person" "emp-a-eng-lead" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-nodar" may "hr.vacation.approve" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    # Outside his own reach, his own record is refused like anybody else's.
    When the scope of assignment "$assignment" is set to "DirectoryGroup" "dg-a-finance" in "hr" of "org-a"
    Then the request succeeds
    When a gateway asks whether "user-nodar" may "hr.vacation.approve" on "Person" "emp-a-eng-lead" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

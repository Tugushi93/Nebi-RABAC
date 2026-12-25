Feature: HR lifecycle with collection scope
  The full HR lifecycle, from an identity that holds nothing to one that holds nothing again, with
  the two questions a product asks at every stage: the per-target decision and the collection
  scope a listing filters by. The two must agree at every step, and both must agree with what the
  administrative read reports as configured and effective.

  Scenario: An HR identity from first grant to last revocation, checked per target and per collection
    # 1. One session for the administrator, kept for the whole scenario. Bidzina is an active
    # member of org-a: he authenticates for HR like anybody else, and holds nothing in it.
    When a development token is requested for "user-bidzina" in "org-a" for product "hr"
    Then the request answers HTTP 200
    And the token identifies "user-bidzina"
    And the token names product "hr"
    And the token carries no roles and no permissions
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-bidzina" in "hr" of "org-a" is read
    Then nothing is held
    When a gateway asks whether "user-bidzina" may "hr.employee.list" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When a product service resolves the scope of "user-bidzina" for "hr.employee.read" in "hr" of "org-a"
    Then the scope is denied
    And the scope reason is "no_grant"
    And the scope was collected from no assignment

    # 2 to 6. A role carrying an unscoped and a scoped key, a group, an assignment, a member.
    When a custom role "Finance desk" is created in "hr" of "org-a" as "$role"
    Then the request answers HTTP 201
    When permission "hr.employee.list" is attached to role "$role" in "hr" of "org-a"
    Then the request answers HTTP 204
    When permission "hr.employee.read" is attached to role "$role" in "hr" of "org-a"
    Then the request answers HTTP 204
    When a group "Finance desk" is created in "hr" of "org-a" as "$group"
    Then the request answers HTTP 201
    When role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    Then the request answers HTTP 201
    When "user-bidzina" is added to group "$group" in "hr" of "org-a"
    Then the request answers HTTP 204

    # 7. Both keys are held and both reach nobody: the listing is a collection permission over
    # people, so without a reach there is nothing to list, and the collection question says so.
    When a gateway asks whether "user-bidzina" may "hr.employee.list" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_missing"
    When a product service resolves the scope of "user-bidzina" for "hr.employee.list" in "hr" of "org-a"
    Then the scope is denied
    And the scope reason is "no_scope_row"
    And the scope was collected from assignments "$assignment"
    When a gateway asks whether "user-bidzina" may "hr.employee.read" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"
    When a product service resolves the scope of "user-bidzina" for "hr.employee.read" in "hr" of "org-a"
    Then the scope is denied
    And the scope reason is "no_scope_row"
    And the scope was collected from assignments "$assignment"
    # Configured says both; effective says neither is usable yet, and why.
    When the effective access of "user-bidzina" in "hr" of "org-a" is read
    Then the configured permissions are "hr.employee.list, hr.employee.read"
    And no effective permissions are held
    And permission "hr.employee.list" is configured but not effective because "no_scope_row"
    And permission "hr.employee.read" is configured but not effective because "no_scope_row"

    # 8. A directory group: the listing filters by the group; the directory expands it. The
    # listing and the read share the reach, because the same assignment carries both.
    When the scope of assignment "$assignment" is set to "DirectoryGroup" "dg-a-finance" in "org-a"
    Then the request succeeds
    When a product service resolves the scope of "user-bidzina" for "hr.employee.list" in "hr" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the directory groups "dg-a-finance"
    When a product service resolves the scope of "user-bidzina" for "hr.employee.read" in "hr" of "org-a"
    Then the scope is restricted
    And the scope dimension is "Person"
    And the scope lists exactly the directory groups "dg-a-finance"
    And the scope lists no persons
    And the scope does not cover everyone in the organization
    When a gateway asks whether "user-bidzina" may "hr.employee.read" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.employee.read" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When the effective access of "user-bidzina" in "hr" of "org-a" is read
    Then the effective permissions are "hr.employee.list, hr.employee.read"

    # 8b. Engineering is added: both units reach. Then Finance is removed: only Engineering remains.
    When the scope of assignment "$assignment" in "org-a" is set to:
      | Kind           | Value            |
      | DirectoryGroup | dg-a-finance     |
      | DirectoryGroup | dg-a-engineering |
    Then the request succeeds
    And the assignment has exactly 2 scope rows
    When a product service resolves the scope of "user-bidzina" for "hr.employee.read" in "hr" of "org-a"
    Then the scope lists exactly the directory groups "dg-a-engineering, dg-a-finance"
    When a gateway asks whether "user-bidzina" may "hr.employee.read" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.employee.read" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is allowed
    When the scope of assignment "$assignment" is set to "DirectoryGroup" "dg-a-engineering" in "org-a"
    Then the request succeeds
    And the assignment has exactly 1 scope row
    When a gateway asks whether "user-bidzina" may "hr.employee.read" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a gateway asks whether "user-bidzina" may "hr.employee.read" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is allowed
    When a product service resolves the scope of "user-bidzina" for "hr.employee.read" in "hr" of "org-a"
    Then the scope lists exactly the directory groups "dg-a-engineering"

    # 9. A group and a named person together.
    When the scope of assignment "$assignment" in "org-a" is set to:
      | Kind           | Value        |
      | DirectoryGroup | dg-a-finance |
      | Person         | emp-a-it-1   |
    Then the request succeeds
    When a product service resolves the scope of "user-bidzina" for "hr.employee.read" in "hr" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the directory groups "dg-a-finance"
    And the scope lists exactly the persons "emp-a-it-1"
    When a gateway asks whether "user-bidzina" may "hr.employee.read" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.employee.read" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

    # 10. Everyone: the explicit wildcard, reported as unrestricted and still listing the rows.
    When the scope of assignment "$assignment" in "org-a" is set to:
      | Kind                   | Value        |
      | EveryoneInOrganization |              |
      | DirectoryGroup         | dg-a-finance |
    Then the request succeeds
    When a product service resolves the scope of "user-bidzina" for "hr.employee.read" in "hr" of "org-a"
    Then the scope is unrestricted
    And the scope covers everyone in the organization
    And the scope lists exactly the directory groups "dg-a-finance"
    When a gateway asks whether "user-bidzina" may "hr.employee.read" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.employee.read" on "Person" "emp-b-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

    # 11. The reach serves the keys this assignment carries, and only those.
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When a product service resolves the scope of "user-bidzina" for "hr.employee.update" in "hr" of "org-a"
    Then the scope is denied
    And the scope reason is "no_grant"

    # 12. Update arrives on a second assignment with its own, narrower reach: never merged.
    When a custom role "Finance editor" is created in "hr" of "org-a" as "$editorRole"
    Then the request answers HTTP 201
    When permission "hr.employee.update" is attached to role "$editorRole" in "hr" of "org-a"
    Then the request answers HTTP 204
    When role "$editorRole" is assigned to group "$group" in "hr" of "org-a" as "$editorAssignment"
    Then the request answers HTTP 201
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"
    And the assignments considered were "$editorAssignment"
    When the scope of assignment "$editorAssignment" is set to "Person" "emp-a-finance-1" in "org-a"
    Then the request succeeds
    When a product service resolves the scope of "user-bidzina" for "hr.employee.update" in "hr" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the persons "emp-a-finance-1"
    And the scope lists no directory groups
    And the scope does not cover everyone in the organization
    And the scope was collected from assignments "$editorAssignment"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "$editorAssignment"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    # Read is still everyone, through the first assignment only.
    When a product service resolves the scope of "user-bidzina" for "hr.employee.read" in "hr" of "org-a"
    Then the scope is unrestricted
    And the scope was collected from assignments "$assignment"

    # 13. Narrowing back to Finance: the listing and the decision change together.
    When the scope of assignment "$assignment" is set to "DirectoryGroup" "dg-a-finance" in "org-a"
    Then the request succeeds
    And the assignment has exactly 1 scope row
    When a product service resolves the scope of "user-bidzina" for "hr.employee.read" in "hr" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the directory groups "dg-a-finance"
    When a gateway asks whether "user-bidzina" may "hr.employee.read" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

    # 14. The membership is switched off: configured survives, nothing is effective, both questions deny.
    When the membership of "user-bidzina" in "org-a" is disabled
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-bidzina" in "hr" of "org-a" is read
    Then the request succeeds
    And the configured permissions include "hr.employee.read"
    And no effective permissions are held
    And the effective access reason is "organization_not_a_member"
    # The membership gate comes before any grant: every question is refused for the same reason.
    When a gateway asks whether "user-bidzina" may "hr.employee.list" in "hr" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"
    When a product service resolves the scope of "user-bidzina" for "hr.employee.list" in "hr" of "org-a"
    Then the scope is denied
    And the scope reason is "organization_not_a_member"
    When a product service resolves the scope of "user-bidzina" for "hr.employee.read" in "hr" of "org-a"
    Then the scope is denied
    And the scope reason is "organization_not_a_member"

    # 15. Switched back on: everything configured is effective again, untouched.
    When the membership of "user-bidzina" in "org-a" is reactivated
    Given the organization administrator of "org-a" is signed in
    When a product service resolves the scope of "user-bidzina" for "hr.employee.read" in "hr" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the directory groups "dg-a-finance"
    When a gateway asks whether "user-bidzina" may "hr.employee.read" on "Person" "emp-a-finance-2" in "hr" of "org-a"
    Then access is allowed

    # 16. Revocations, one by one. The permission first.
    When permission "hr.employee.read" is removed from role "$role" in "hr" of "org-a"
    Then the request answers HTTP 204
    When a product service resolves the scope of "user-bidzina" for "hr.employee.read" in "hr" of "org-a"
    Then the scope is denied
    And the scope reason is "no_grant"
    # The listing is still carried by the first assignment, with its Finance reach.
    When a product service resolves the scope of "user-bidzina" for "hr.employee.list" in "hr" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the directory groups "dg-a-finance"

    # 17. The second assignment: update goes with it.
    When role "$editorRole" is unassigned from group "$group" in "hr" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_grant"

    # 18. The member last: nothing at all.
    When "user-bidzina" is removed from group "$group" in "hr" of "org-a"
    Then the request answers HTTP 204
    When a product service resolves the scope of "user-bidzina" for "hr.employee.list" in "hr" of "org-a"
    Then the scope is denied
    And the scope reason is "no_grant"
    When the effective access of "user-bidzina" in "hr" of "org-a" is read
    Then nothing is held
    # The role and the group survive, assigned to nothing that reaches anybody.
    When role "$role" is read in "hr" of "org-a"
    Then the role carries permissions "hr.employee.list"
    When group "$group" is read in "hr" of "org-a"
    Then the group has no members

  Scenario: The seeded HR reaches resolve to exactly the rows that were configured
    # Nino manages Finance by directory group.
    When a product service resolves the scope of "user-nino" for "hr.employee.update" in "hr" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the directory groups "dg-a-finance"
    And the scope was collected from assignments "assignment-a-hr-manager"
    # Tamar holds the same role with no reach: held, usable for nothing scoped.
    When a product service resolves the scope of "user-tamar" for "hr.employee.update" in "hr" of "org-a"
    Then the scope is denied
    And the scope reason is "no_scope_row"
    And the scope was collected from assignments "assignment-a-hr-manager-unscoped"
    # The listing is a collection permission over people: with no reach Tamar lists nobody, and
    # the only key of the role that needs no reach is the profile key.
    When a product service resolves the scope of "user-tamar" for "hr.employee.list" in "hr" of "org-a"
    Then the scope is denied
    And the scope reason is "no_scope_row"
    When a product service resolves the scope of "user-tamar" for "hr.profile.read" in "hr" of "org-a"
    Then the scope is unscoped
    # Zura holds read through the viewers (IT and one named person) and through the unscoped
    # managers; only the assignment with rows contributes.
    When a product service resolves the scope of "user-zura" for "hr.employee.read" in "hr" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the directory groups "dg-a-it"
    And the scope lists exactly the persons "emp-a-finance-2"
    And the scope was collected from assignments "assignment-a-hr-viewer"
    # Ilia reaches himself: a Self row resolves to his own record.
    When a product service resolves the scope of "user-ilia" for "hr.employee.read" in "hr" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the persons "emp-a-it-self"
    And the scope lists no directory groups
    # Mariam reaches everyone in org-b, and every brand of org-b.
    When a product service resolves the scope of "user-mariam" for "hr.employee.update" in "hr" of "org-b"
    Then the scope is unrestricted
    And the scope covers everyone in the organization
    When a product service resolves the scope of "user-mariam" for "hr.brand-report.read" in "hr" of "org-b"
    Then the scope is unrestricted
    And the scope covers all brands of the organization
    And the scope lists exactly the brands "brand-b-1"
    # Nino's brand report names one brand.
    When a product service resolves the scope of "user-nino" for "hr.brand-report.read" in "hr" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the brands "brand-a-1"

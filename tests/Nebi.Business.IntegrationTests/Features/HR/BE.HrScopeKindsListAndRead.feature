Feature: HR scope kinds, the listing and the read
  Every HR scope kind, applied to the seeded org-a structure (Finance, IT, Engineering with the
  Platform unit beneath it, and the Leadership circle), checked three ways at once: the per-person
  decision, the collection resolution a listing filters by, and the administrative read. The
  listing and the read are independent keys; the collection scope never exceeds the rows of the
  assignment that carries the key; and HR's Brand permission is served by Brand rows only.

  Nodar holds nothing in HR and has an employee record (emp-a-eng-lead, in Engineering), so Self
  resolves for him.

  Background:
    Given the organization administrator of "org-a" is signed in
    And a custom role "Kinds desk" exists in "hr" of "org-a" with permissions "hr.employee.list, hr.employee.read" as "$role"
    And a group "Kinds desk" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    And "user-nodar" is a member of group "$group" in "hr" of "org-a"

  Scenario Outline: A <kind> reach serves the listing and the read over exactly the same people
    When the scope of assignment "$assignment" is set to "<kind>" "<value>" in "hr" of "org-a"
    Then the request succeeds
    When a product service resolves the scope of "user-nodar" for "hr.employee.list" in "hr" of "org-a"
    Then the scope is <outcome>
    And the scope lists exactly the persons "<persons>"
    And the scope lists exactly the directory groups "<groups>"
    When a product service resolves the scope of "user-nodar" for "hr.employee.read" in "hr" of "org-a"
    Then the scope is <outcome>
    And the scope lists exactly the persons "<persons>"
    And the scope lists exactly the directory groups "<groups>"
    When a gateway asks whether "user-nodar" may "hr.employee.read" on "Person" "<inside>" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"
    When a gateway asks whether "user-nodar" may "hr.employee.read" on "Person" "<outside>" in "hr" of "org-a"
    Then access is denied
    And the reason is "<outsideReason>"
    # Another organization's person is out of reach for every kind, and so is the update key nobody granted.
    When a gateway asks whether "user-nodar" may "hr.employee.read" on "Person" "emp-b-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a gateway asks whether "user-nodar" may "hr.employee.update" on "Person" "<inside>" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When the effective access of "user-nodar" in "hr" of "org-a" is read
    Then the effective permissions are "hr.employee.list, hr.employee.read"

    Examples:
      | kind                   | value                 | outcome      | persons         | groups                | inside            | outside           | outsideReason       |
      | Person                 | emp-a-finance-1       | restricted   | emp-a-finance-1 |                       | emp-a-finance-1   | emp-a-finance-2   | target_outside_scope |
      | DirectoryGroup         | dg-a-finance          | restricted   |                 | dg-a-finance          | emp-a-finance-2   | emp-a-it-1        | target_outside_scope |
      | DirectoryGroup         | dg-a-engineering      | restricted   |                 | dg-a-engineering      | emp-a-eng-1       | emp-a-platform-1  | target_outside_scope |
      | DirectoryGroup         | dg-a-engineering-tree | restricted   |                 | dg-a-engineering-tree | emp-a-platform-1  | emp-a-finance-1   | target_outside_scope |
      | DirectoryGroup         | dg-a-leadership       | restricted   |                 | dg-a-leadership       | emp-a-it-1        | emp-a-it-self     | target_outside_scope |
      | Self                   | -                     | restricted   | emp-a-eng-lead  |                       | emp-a-eng-lead    | emp-a-eng-1       | target_outside_scope |
      | EveryoneInOrganization | -                     | unrestricted |                 |                       | emp-a-platform-1  | emp-b-finance-1   | target_outside_scope |

  Scenario: The listing and the read are independent keys carried by independent assignments
    # The listing reaches Finance through this assignment; the read is carried by a second assignment over IT.
    When the scope of assignment "$assignment" is set to "DirectoryGroup" "dg-a-finance" in "hr" of "org-a"
    Then the request succeeds
    When permission "hr.employee.read" is removed from role "$role" in "hr" of "org-a"
    Then the request answers HTTP 204
    Given a custom role "Readers of IT" exists in "hr" of "org-a" with permissions "hr.employee.read" as "$readRole"
    And a group "Readers of IT" exists in "hr" of "org-a" as "$readGroup"
    And role "$readRole" is assigned to group "$readGroup" in "hr" of "org-a" as "$readAssignment"
    And "user-nodar" is a member of group "$readGroup" in "hr" of "org-a"
    And the scope of assignment "$readAssignment" is "DirectoryGroup" "dg-a-it" in "hr" of "org-a"
    When a product service resolves the scope of "user-nodar" for "hr.employee.list" in "hr" of "org-a"
    Then the scope lists exactly the directory groups "dg-a-finance"
    And the scope was collected from assignments "$assignment"
    When a product service resolves the scope of "user-nodar" for "hr.employee.read" in "hr" of "org-a"
    Then the scope lists exactly the directory groups "dg-a-it"
    And the scope was collected from assignments "$readAssignment"
    # Listing Finance does not let him read Finance, and reading IT does not let him list IT.
    When a gateway asks whether "user-nodar" may "hr.employee.read" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    And the assignments considered were "$readAssignment"
    When a gateway asks whether "user-nodar" may "hr.employee.read" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-nodar" may "hr.employee.list" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    And the assignments considered were "$assignment"
    # Revoking the read leaves the listing exactly where it was.
    When role "$readRole" is unassigned from group "$readGroup" in "hr" of "org-a"
    Then the request answers HTTP 204
    When a product service resolves the scope of "user-nodar" for "hr.employee.read" in "hr" of "org-a"
    Then the scope is denied
    And the scope reason is "no_grant"
    When a product service resolves the scope of "user-nodar" for "hr.employee.list" in "hr" of "org-a"
    Then the scope lists exactly the directory groups "dg-a-finance"

  Scenario: Several rows on one assignment list their union, and nothing beyond it, in any order they were written
    When the scope of assignment "$assignment" in "hr" of "org-a" is set to:
      | Kind           | Value            |
      | Person         | emp-a-it-1       |
      | DirectoryGroup | dg-a-engineering |
      | DirectoryGroup | dg-a-finance     |
    Then the request succeeds
    When a product service resolves the scope of "user-nodar" for "hr.employee.list" in "hr" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the persons "emp-a-it-1"
    And the scope lists exactly the directory groups "dg-a-engineering, dg-a-finance"
    And the scope does not cover everyone in the organization
    When a gateway asks whether "user-nodar" may "hr.employee.read" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-nodar" may "hr.employee.read" on "Person" "emp-a-eng-lead" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-nodar" may "hr.employee.read" on "Person" "emp-a-finance-2" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-nodar" may "hr.employee.read" on "Person" "emp-a-it-self" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a gateway asks whether "user-nodar" may "hr.employee.read" on "Person" "emp-a-platform-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    # The same rows in another order are the same reach.
    When the scope of assignment "$assignment" in "hr" of "org-a" is set to:
      | Kind           | Value            |
      | DirectoryGroup | dg-a-finance     |
      | DirectoryGroup | dg-a-engineering |
      | Person         | emp-a-it-1       |
    Then the request succeeds
    When a product service resolves the scope of "user-nodar" for "hr.employee.list" in "hr" of "org-a"
    Then the scope lists exactly the persons "emp-a-it-1"
    And the scope lists exactly the directory groups "dg-a-engineering, dg-a-finance"
    When a gateway asks whether "user-nodar" may "hr.employee.read" on "Person" "emp-a-platform-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: HR's Brand permission is served by Brand rows only, and Person rows do not serve it
    When permission "hr.brand-report.read" is attached to role "$role" in "hr" of "org-a"
    Then the request answers HTTP 204
    When the scope of assignment "$assignment" is set to "EveryoneInOrganization" "-" in "hr" of "org-a"
    Then the request succeeds
    # Everyone reaches every person and no brand.
    When a product service resolves the scope of "user-nodar" for "hr.employee.list" in "hr" of "org-a"
    Then the scope is unrestricted
    When a product service resolves the scope of "user-nodar" for "hr.brand-report.read" in "hr" of "org-a"
    Then the scope is denied
    And the scope reason is "no_scope_row"
    When a gateway asks whether "user-nodar" may "hr.brand-report.read" on "Brand" "brand-a-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"
    When the effective access of "user-nodar" in "hr" of "org-a" is read
    Then the effective permissions are "hr.employee.list, hr.employee.read"
    And permission "hr.brand-report.read" is configured but not effective because "no_scope_row"
    # A Brand row beside the Everyone row serves the brand key and leaves the person keys as they were.
    When the scope of assignment "$assignment" in "hr" of "org-a" is set to:
      | Kind                   | Value     |
      | EveryoneInOrganization |           |
      | Brand                  | brand-a-1 |
    Then the request succeeds
    When a product service resolves the scope of "user-nodar" for "hr.brand-report.read" in "hr" of "org-a"
    Then the scope is restricted
    And the scope dimension is "Brand"
    And the scope lists exactly the brands "brand-a-1"
    When a gateway asks whether "user-nodar" may "hr.brand-report.read" on "Brand" "brand-a-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-nodar" may "hr.brand-report.read" on "Brand" "brand-a-2" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a product service resolves the scope of "user-nodar" for "hr.employee.list" in "hr" of "org-a"
    Then the scope is unrestricted
    When the effective access of "user-nodar" in "hr" of "org-a" is read
    Then the effective permissions are "hr.brand-report.read, hr.employee.list, hr.employee.read"
    # A brand the platform withdraws from HR is unavailable per target, and the row that named it is revoked;
    # the Everyone row beside it is untouched.
    Given the Platform Administrator is signed in
    When brand "brand-a-1" is withdrawn from "hr" in organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-nodar" may "hr.brand-report.read" on "Brand" "brand-a-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_unavailable"
    Given the organization administrator of "org-a" is signed in
    When the scope of assignment "$assignment" in "hr" of "org-a" is read
    Then the assignment has exactly the scopes:
      | Kind                   | Value |
      | EveryoneInOrganization |       |
    When the effective access of "user-nodar" in "hr" of "org-a" is read
    Then the effective permissions are "hr.employee.list, hr.employee.read"
    And permission "hr.brand-report.read" is configured but not effective because "no_scope_row"
    When a product service resolves the scope of "user-nodar" for "hr.employee.list" in "hr" of "org-a"
    Then the scope is unrestricted

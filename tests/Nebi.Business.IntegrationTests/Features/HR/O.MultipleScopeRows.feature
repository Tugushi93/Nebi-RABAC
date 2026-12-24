Feature: Several scope rows on one assignment
  An assignment may carry more than one scope row. Rows of the same dimension add up — the reach
  is their union — and rows of different dimensions are consulted independently, each by the
  permission whose dimension it matches.

  The write replaces the whole set, so a scenario states the reach it wants in one table and the
  stored rows are checked against that table afterwards.

  Background:
    Given the organization administrator of "org-a" is signed in
    And a custom role "Wide HR" exists in "hr" of "org-a" with permissions "hr.employee.update, hr.brand-report.read" as "$role"
    And a group "Wide HR" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "hr" of "org-a"

  Scenario: Two directory groups reach the union of both units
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
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-b-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: A directory group plus one named person reaches the unit and the exception
    When the scope of assignment "$assignment" in "org-a" is set to:
      | Kind           | Value        |
      | DirectoryGroup | dg-a-finance |
      | Person         | emp-a-eng-1  |
    Then the request succeeds
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-2" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-eng-lead" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: Two named people reach exactly those two
    When the scope of assignment "$assignment" in "org-a" is set to:
      | Kind   | Value           |
      | Person | emp-a-finance-1 |
      | Person | emp-a-it-1      |
    Then the request succeeds
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-2" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: Self plus a directory group reaches the caller and the unit
    Given "user-ilia" is a member of group "$group" in "hr" of "org-a"
    When the scope of assignment "$assignment" in "org-a" is set to:
      | Kind           | Value        |
      | Self           |              |
      | DirectoryGroup | dg-a-finance |
    Then the request succeeds
    When the scope of assignment "$assignment" in "org-a" is read
    Then the assignment has exactly the scopes:
      | Kind           | Value        |
      | Self           |              |
      | DirectoryGroup | dg-a-finance |
    # Ilia is emp-a-it-self, so Self reaches him and the unit row reaches Finance.
    When a gateway asks whether "user-ilia" may "hr.employee.update" on "Person" "emp-a-it-self" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-ilia" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-ilia" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    # Bidzina holds the same assignment but has no employee record, so Self reaches nobody for him.
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-self" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: Self plus one named person reaches the caller and that person
    Given "user-ilia" is a member of group "$group" in "hr" of "org-a"
    When the scope of assignment "$assignment" in "org-a" is set to:
      | Kind   | Value           |
      | Self   |                 |
      | Person | emp-a-finance-1 |
    Then the request succeeds
    When a gateway asks whether "user-ilia" may "hr.employee.update" on "Person" "emp-a-it-self" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-ilia" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-ilia" may "hr.employee.update" on "Person" "emp-a-finance-2" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: EveryoneInOrganization plus a person is still bounded by the organization
    When the scope of assignment "$assignment" in "org-a" is set to:
      | Kind                   | Value           |
      | EveryoneInOrganization |                 |
      | Person                 | emp-b-finance-1 |
    # The Person row names somebody of another organization, which the configuration refuses
    # outright — a reach cannot be written across the boundary even alongside a valid row.
    Then the request is refused with HTTP 409
    And the error code is "invariant_violated"
    When the scope of assignment "$assignment" in "org-a" is set to:
      | Kind                   | Value           |
      | EveryoneInOrganization |                 |
      | Person                 | emp-a-finance-1 |
    Then the request succeeds
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-b-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: Two brands reach both and no other
    When the scope of assignment "$assignment" in "org-a" is set to:
      | Kind  | Value     |
      | Brand | brand-a-1 |
      | Brand | brand-a-2 |
    Then the request succeeds
    When a gateway asks whether "user-bidzina" may "hr.brand-report.read" on "Brand" "brand-a-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.brand-report.read" on "Brand" "brand-a-2" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.brand-report.read" on "Brand" "brand-b-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: A named brand alongside all brands of the organization adds nothing the wider row did not already reach
    When the scope of assignment "$assignment" in "org-a" is set to:
      | Kind                    | Value     |
      | Brand                   | brand-a-1 |
      | AllBrandsOfOrganization |           |
    Then the request succeeds
    When a gateway asks whether "user-bidzina" may "hr.brand-report.read" on "Brand" "brand-a-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.brand-report.read" on "Brand" "brand-a-2" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.brand-report.read" on "Brand" "brand-b-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: A person row and a brand row are consulted independently
    When the scope of assignment "$assignment" in "org-a" is set to:
      | Kind   | Value           |
      | Person | emp-a-finance-1 |
      | Brand  | brand-a-1       |
    Then the request succeeds
    # The Person row answers the Person permission.
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    # The Brand row answers the Brand permission, and neither row helps the other.
    When a gateway asks whether "user-bidzina" may "hr.brand-report.read" on "Brand" "brand-a-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.brand-report.read" on "Brand" "brand-a-2" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: A directory group row and a brand row are consulted independently
    When the scope of assignment "$assignment" in "org-a" is set to:
      | Kind           | Value        |
      | DirectoryGroup | dg-a-it      |
      | Brand          | brand-a-2    |
    Then the request succeeds
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.brand-report.read" on "Brand" "brand-a-2" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.brand-report.read" on "Brand" "brand-a-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: Only the dimension of the permission being asked about is consulted
    # Both rows below are Brand rows. A Person permission therefore finds no row of its own
    # dimension at all, which is no_scope_row rather than a target outside a reach.
    When the scope of assignment "$assignment" in "org-a" is set to:
      | Kind                    | Value     |
      | Brand                   | brand-a-1 |
      | AllBrandsOfOrganization |           |
    Then the request succeeds
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"

  Scenario: A duplicated row is stored as written and grants the same access once
    # The validation contract rejects a row that names something unreachable; it does not reject
    # two rows that name the same thing. What matters is that the duplicate changes nothing: the
    # decision is allowed once, through one assignment.
    When the scope of assignment "$assignment" in "org-a" is set to:
      | Kind           | Value        |
      | DirectoryGroup | dg-a-finance |
      | DirectoryGroup | dg-a-finance |
    Then the request succeeds
    When the scope of assignment "$assignment" in "org-a" is read
    Then the assignment has exactly 2 scope rows
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    And the assignments considered were "$assignment"
    When the effective access of "user-bidzina" in "hr" of "org-a" is read
    Then the configured permissions are "hr.employee.update, hr.brand-report.read"
    # Both rows are of the Person dimension. The Brand key is carried by the same assignment and
    # has no row of its own dimension, so it is configured and not usable: a reach of the wrong
    # dimension is not a reach at all.
    And the effective permissions are "hr.employee.update"
    And permission "hr.brand-report.read" is configured but not effective because "no_scope_row"

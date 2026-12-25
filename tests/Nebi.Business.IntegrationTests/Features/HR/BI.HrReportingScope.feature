Feature: HR reporting scope authorization
  hr.report.read is a Person-scoped key in the HR catalogue (dimension Person, status Active), so a
  report is read over exactly the people the carrying assignment reaches. A product asks the
  reporting reach through POST /authz/resolve-scope and, where it needs one person, through
  POST /authz/decide. No report is generated and no data is filtered here.

  Seeded reaches in org-a: user-nino (HR Manager, dg-a-finance), user-rusudan (HR Manager,
  dg-a-engineering), user-vano (HR Manager, dg-a-engineering-tree), user-mindia (HR Manager,
  dg-a-leadership), user-tamar (HR Manager, no reach), user-zura (HR Viewer: no report key).

  Scenario: The catalogue declares the report as Person-scoped
    Given the organization administrator of "org-a" is signed in
    When the permission catalog of "hr" in "org-a" is listed
    Then the request succeeds
    And the permission catalog contains "hr.report.read" with dimension "Person"
    And the permission catalog contains "hr.vacation.approve" with dimension "Person"
    When a gateway asks whether "user-nino" may "hr.report.read" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_missing"

  Scenario: The Finance manager receives the Finance reporting scope and the Engineering manager the Engineering scope
    When a product service resolves the scope of "user-nino" for "hr.report.read" in "hr" of "org-a"
    Then the scope is restricted
    And the scope dimension is "Person"
    And the scope lists exactly the directory groups "dg-a-finance"
    And the scope was collected from assignments "assignment-a-hr-manager"
    When a gateway asks whether "user-nino" may "hr.report.read" on "Person" "emp-a-finance-2" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-nino" may "hr.report.read" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a product service resolves the scope of "user-rusudan" for "hr.report.read" in "hr" of "org-a"
    Then the scope lists exactly the directory groups "dg-a-engineering"
    When a gateway asks whether "user-rusudan" may "hr.report.read" on "Person" "emp-a-eng-lead" in "hr" of "org-a"
    Then access is allowed

  Scenario: A direct unit scope excludes descendants and a subtree scope includes them
    When a gateway asks whether "user-rusudan" may "hr.report.read" on "Person" "emp-a-platform-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a product service resolves the scope of "user-vano" for "hr.report.read" in "hr" of "org-a"
    Then the scope lists exactly the directory groups "dg-a-engineering-tree"
    When a gateway asks whether "user-vano" may "hr.report.read" on "Person" "emp-a-platform-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-vano" may "hr.report.read" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-vano" may "hr.report.read" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: Several unit assignments aggregate, and an explicit employee scope returns the selected employees
    Given the organization administrator of "org-a" is signed in
    And a custom role "Regional reporter" exists in "hr" of "org-a" with permissions "hr.report.read" as "$role"
    And a group "Regional reporters" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    And "user-nino" is a member of group "$group" in "hr" of "org-a"
    And the scope of assignment "$assignment" in "hr" of "org-a" is:
      | Kind           | Value        |
      | DirectoryGroup | dg-a-it      |
      | Person         | emp-a-eng-1  |
    When a product service resolves the scope of "user-nino" for "hr.report.read" in "hr" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the directory groups "dg-a-finance, dg-a-it"
    And the scope lists exactly the persons "emp-a-eng-1"
    And the scope was collected from assignments "assignment-a-hr-manager, $assignment"
    When a gateway asks whether "user-nino" may "hr.report.read" on "Person" "emp-a-it-self" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"
    When a gateway asks whether "user-nino" may "hr.report.read" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-nino" may "hr.report.read" on "Person" "emp-a-eng-lead" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: EveryoneInOrganization must be assigned explicitly, and even then stops at the organization
    # Mariam reports over everyone in org-b; nobody in org-a has Everyone by default.
    When a product service resolves the scope of "user-mariam" for "hr.report.read" in "hr" of "org-b"
    Then the scope is unrestricted
    And the scope covers everyone in the organization
    When a gateway asks whether "user-mariam" may "hr.report.read" on "Person" "emp-b-finance-1" in "hr" of "org-b"
    Then access is allowed
    When a gateway asks whether "user-mariam" may "hr.report.read" on "Person" "emp-a-finance-1" in "hr" of "org-b"
    Then access is denied
    And the reason is "target_outside_scope"
    When a product service resolves the scope of "user-nino" for "hr.report.read" in "hr" of "org-a"
    Then the scope does not cover everyone in the organization

  Scenario: A scope without the report permission and a report permission without a scope both grant nothing
    # Zura: HR Viewer (no report key) over IT and one person; also an unscoped manager row.
    When a product service resolves the scope of "user-zura" for "hr.report.read" in "hr" of "org-a"
    Then the scope is denied
    And the scope reason is "no_scope_row"
    And the scope was collected from assignments "assignment-a-hr-manager-unscoped"
    When a product service resolves the scope of "user-giorgi" for "hr.report.read" in "hr" of "org-a"
    Then the scope is denied
    And the scope reason is "no_grant"
    When a product service resolves the scope of "user-tamar" for "hr.report.read" in "hr" of "org-a"
    Then the scope is denied
    And the scope reason is "no_scope_row"
    When a gateway asks whether "user-tamar" may "hr.report.read" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"

  Scenario: A disabled account follows the existing context policy, and another organization's employees are excluded
    # Ana is disabled and holds HR Manager over Finance through the dormant group.
    When a product service resolves the scope of "user-ana" for "hr.report.read" in "hr" of "org-a"
    Then the scope is denied
    And the scope reason is "user_disabled"
    When a gateway asks whether "user-ana" may "hr.report.read" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "user_disabled"
    When a gateway asks whether "user-nino" may "hr.report.read" on "Person" "emp-b-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a product service resolves the scope of "user-nino" for "hr.report.read" in "hr" of "org-b"
    Then the scope is denied
    And the scope reason is "organization_not_a_member"

  Scenario: Scope removal and permission removal take effect on the very next resolution
    Given the organization administrator of "org-a" is signed in
    And a custom role "Temporary reporter" exists in "hr" of "org-a" with permissions "hr.report.read" as "$role"
    And a group "Temporary reporters" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "hr" of "org-a"
    And the scope of assignment "$assignment" is "DirectoryGroup" "dg-a-engineering-tree" in "hr" of "org-a"
    When a product service resolves the scope of "user-bidzina" for "hr.report.read" in "hr" of "org-a"
    Then the scope lists exactly the directory groups "dg-a-engineering-tree"
    When the scope of assignment "$assignment" in "hr" of "org-a" is removed
    Then the request answers HTTP 204
    When a product service resolves the scope of "user-bidzina" for "hr.report.read" in "hr" of "org-a"
    Then the scope is denied
    And the scope reason is "no_scope_row"
    When the scope of assignment "$assignment" is set to "DirectoryGroup" "dg-a-engineering-tree" in "hr" of "org-a"
    Then the request succeeds
    When permission "hr.report.read" is removed from role "$role" in "hr" of "org-a"
    Then the request answers HTTP 204
    When a product service resolves the scope of "user-bidzina" for "hr.report.read" in "hr" of "org-a"
    Then the scope is denied
    And the scope reason is "no_grant"
    When the effective access of "user-bidzina" in "hr" of "org-a" is read
    Then no configured permissions are held
    And the effective access reports 1 assignment

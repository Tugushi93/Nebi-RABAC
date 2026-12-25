Feature: Collection scope resolution
  POST /authz/decide answers "this one target, yes or no". A listing cannot ask that per row, so
  POST /authz/resolve-scope answers the question it actually has: which rows may this caller see.

  The answer has four shapes a product must be able to tell apart without reading identifiers:
  Denied (list nothing), Unscoped (the permission has no dimension; the whole collection),
  Restricted (exactly the identifiers returned, which may be none) and Unrestricted (an explicit
  EveryoneInOrganization or AllBrandsOfOrganization row). The same gates, the same assignments and
  the same-assignment invariant as a decision: only the rows of assignments that carry the
  permission are collected, and nothing is ever widened.

  # ---- the four shapes -----------------------------------------------------------------------------

  Scenario: A permission without a dimension resolves as Unscoped
    When a product service resolves the scope of "user-nino" for "hr.profile.read" in "hr" of "org-a"
    Then the scope endpoint answers HTTP 200
    And the scope is unscoped
    And the scope dimension is "None"
    And the scope reason is "allowed"
    And the scope lists no persons
    And the scope lists no directory groups
    And the scope lists no brands
    And the scope was collected from assignments "assignment-a-hr-manager"

  Scenario: Named rows resolve as Restricted over exactly those identifiers
    # Zura reads IT by directory group and one named Finance employee, through the viewers.
    When a product service resolves the scope of "user-zura" for "hr.employee.read" in "hr" of "org-a"
    Then the scope is restricted
    And the scope dimension is "Person"
    And the scope lists exactly the directory groups "dg-a-it"
    And the scope lists exactly the persons "emp-a-finance-2"
    And the scope does not cover everyone in the organization
    And the scope was collected from assignments "assignment-a-hr-viewer"

  Scenario: An explicit wildcard resolves as Unrestricted
    When a product service resolves the scope of "user-mariam" for "hr.employee.update" in "hr" of "org-b"
    Then the scope is unrestricted
    And the scope covers everyone in the organization
    And the scope was collected from assignments "assignment-b-hr-manager"
    When a product service resolves the scope of "user-mariam" for "hr.brand-report.read" in "hr" of "org-b"
    Then the scope is unrestricted
    And the scope covers all brands of the organization
    And the scope lists exactly the brands "brand-b-1"

  Scenario: A scoped permission with no reach is Denied, never an empty list and never the whole organization
    # Tamar holds update with no reach. The only safe listing is none, and that is a denial with
    # the same reason the decision gives for every target.
    When a product service resolves the scope of "user-tamar" for "hr.employee.update" in "hr" of "org-a"
    Then the scope is denied
    And the scope reason is "no_scope_row"
    And the scope was collected from assignments "assignment-a-hr-manager-unscoped"
    When a gateway asks whether "user-tamar" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"

  Scenario: No assignment carrying the permission is Denied with no grant
    When a product service resolves the scope of "user-bidzina" for "hr.employee.read" in "hr" of "org-a"
    Then the scope is denied
    And the scope reason is "no_grant"
    And the scope was collected from no assignment

  # ---- the reach and the decision agree ---------------------------------------------------------------

  Scenario: Every person a restricted reach names is allowed, and every other is not
    When a product service resolves the scope of "user-nino" for "hr.employee.update" in "hr" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the directory groups "dg-a-finance"
    When a gateway asks whether "user-nino" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-nino" may "hr.employee.update" on "Person" "emp-a-finance-2" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-nino" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: A Self row resolves to the caller's own record, and to nothing for a caller without one
    When a product service resolves the scope of "user-ilia" for "hr.employee.read" in "hr" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the persons "emp-a-it-self"
    When a gateway asks whether "user-ilia" may "hr.employee.read" on "Person" "emp-a-it-self" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-ilia" may "hr.employee.read" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    # Bidzina has no employee record. A Self row for him is a reach over nobody: an empty
    # Restricted, which lists nothing, exactly as the decision allows nothing.
    Given the organization administrator of "org-a" is signed in
    And a custom role "Own record" exists in "hr" of "org-a" with permissions "hr.employee.read" as "$role"
    And a group "Own record" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "hr" of "org-a"
    And the scope of assignment "$assignment" is "Self" "-" in "org-a"
    When a product service resolves the scope of "user-bidzina" for "hr.employee.read" in "hr" of "org-a"
    Then the scope is restricted
    And the scope lists no persons
    And the scope lists no directory groups
    When a gateway asks whether "user-bidzina" may "hr.employee.read" on "Person" "emp-a-it-self" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  # ---- the same-assignment invariant ----------------------------------------------------------------------

  Scenario: Only the rows of assignments that carry the permission are collected
    # Update reaches Finance on one assignment; read reaches everyone on another. The update
    # listing must not show everyone, however broadly read reaches.
    Given the organization administrator of "org-a" is signed in
    And a custom role "Updater" exists in "hr" of "org-a" with permissions "hr.employee.update" as "$updateRole"
    And a custom role "Reader" exists in "hr" of "org-a" with permissions "hr.employee.read" as "$readRole"
    And a group "Updaters" exists in "hr" of "org-a" as "$updaters"
    And a group "Readers" exists in "hr" of "org-a" as "$readers"
    And role "$updateRole" is assigned to group "$updaters" in "hr" of "org-a" as "$updateAssignment"
    And role "$readRole" is assigned to group "$readers" in "hr" of "org-a" as "$readAssignment"
    And "user-bidzina" is a member of group "$updaters" in "hr" of "org-a"
    And "user-bidzina" is a member of group "$readers" in "hr" of "org-a"
    And the scope of assignment "$updateAssignment" is "DirectoryGroup" "dg-a-finance" in "org-a"
    And the scope of assignment "$readAssignment" is "EveryoneInOrganization" "-" in "org-a"
    When a product service resolves the scope of "user-bidzina" for "hr.employee.update" in "hr" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the directory groups "dg-a-finance"
    And the scope does not cover everyone in the organization
    And the scope was collected from assignments "$updateAssignment"
    When a product service resolves the scope of "user-bidzina" for "hr.employee.read" in "hr" of "org-a"
    Then the scope is unrestricted
    And the scope was collected from assignments "$readAssignment"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: An unscoped assignment cannot borrow the reach of a scoped one for the same caller
    Given the organization administrator of "org-a" is signed in
    And a custom role "Bare updater" exists in "hr" of "org-a" with permissions "hr.employee.update" as "$updateRole"
    And a custom role "Finance reader" exists in "hr" of "org-a" with permissions "hr.employee.read" as "$readRole"
    And a group "Bare" exists in "hr" of "org-a" as "$bare"
    And a group "Finance" exists in "hr" of "org-a" as "$finance"
    And role "$updateRole" is assigned to group "$bare" in "hr" of "org-a" as "$updateAssignment"
    And role "$readRole" is assigned to group "$finance" in "hr" of "org-a" as "$readAssignment"
    And "user-bidzina" is a member of group "$bare" in "hr" of "org-a"
    And "user-bidzina" is a member of group "$finance" in "hr" of "org-a"
    And the scope of assignment "$readAssignment" is "DirectoryGroup" "dg-a-finance" in "org-a"
    When a product service resolves the scope of "user-bidzina" for "hr.employee.update" in "hr" of "org-a"
    Then the scope is denied
    And the scope reason is "no_scope_row"
    And the scope was collected from assignments "$updateAssignment"

  Scenario: Two carrying assignments are merged and both are named, in one fixed order
    Given the organization administrator of "org-a" is signed in
    And a custom role "Second reader" exists in "hr" of "org-a" with permissions "hr.employee.read" as "$role"
    And a group "Second readers" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$second"
    And "user-zura" is a member of group "$group" in "hr" of "org-a"
    And the scope of assignment "$second" is "DirectoryGroup" "dg-a-engineering" in "org-a"
    When a product service resolves the scope of "user-zura" for "hr.employee.read" in "hr" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the directory groups "dg-a-engineering, dg-a-it"
    And the scope lists exactly the persons "emp-a-finance-2"
    And the scope was collected from assignments "assignment-a-hr-viewer, $second"

  # ---- the gates are the decision's gates -------------------------------------------------------------------

  Scenario Outline: A closed context gate denies the resolution with the decision's reason
    When a product service resolves the scope of "<user>" for "<permission>" in "<product>" of "<organization>"
    Then the scope endpoint answers HTTP 200
    And the scope is denied
    And the scope reason is "<reason>"
    And the scope was collected from no assignment

    Examples:
      | user         | permission         | product | organization | reason                              |
      | user-ana     | hr.employee.update | hr      | org-a        | user_disabled                       |
      | user-nobody  | hr.employee.update | hr      | org-a        | unknown_user                        |
      | user-nino    | hr.employee.update | hr      | org-nowhere  | unknown_organization                |
      | user-nino    | hr.employee.update | hr      | org-c        | organization_disabled               |
      | user-nino    | hr.employee.update | hr      | org-b        | organization_not_a_member           |
      | user-levan   | hr.employee.update | hr      | org-b        | organization_not_a_member           |
      | user-nino    | hr.employee.update | nope    | org-a        | unknown_product                     |
      | user-mariam  | chat.message.send  | chat    | org-b        | product_not_enabled_for_organization |
      | user-nino    | hr.nothing.at.all  | hr      | org-a        | unknown_permission                  |
      | user-nino    | crm.customer.read  | hr      | org-a        | permission_product_mismatch         |

  Scenario: The resolution reads the configuration at the time of asking
    Given the organization administrator of "org-a" is signed in
    When a product service resolves the scope of "user-nino" for "hr.employee.update" in "hr" of "org-a"
    Then the scope lists exactly the directory groups "dg-a-finance"
    When the scope of assignment "assignment-a-hr-manager" in "org-a" is set to:
      | Kind           | Value        |
      | DirectoryGroup | dg-a-finance |
      | DirectoryGroup | dg-a-it      |
    Then the request succeeds
    When a product service resolves the scope of "user-nino" for "hr.employee.update" in "hr" of "org-a"
    Then the scope lists exactly the directory groups "dg-a-finance, dg-a-it"
    When permission "hr.employee.update" is removed from role "role-a-hr-manager" in "hr" of "org-a"
    Then the request answers HTTP 204
    When a product service resolves the scope of "user-nino" for "hr.employee.update" in "hr" of "org-a"
    Then the scope is denied
    And the scope reason is "no_grant"

  Scenario: An incomplete question is not answered with a reach
    When a product service resolves the scope with no permission key for "user-nino" in "hr" of "org-a"
    Then the scope endpoint answers HTTP 400
    And no scope is offered

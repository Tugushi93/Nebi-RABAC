Feature: Collection permissions receive only the permitted scope
  A user receives collection resources only inside their permitted scope. hr.employee.list is a
  Person-dimension permission and tikito.ticket.list a Brand-dimension one, exactly like the
  per-record keys of their product. A record is decided with POST /authz/decide and its target; a
  collection is resolved with POST /authz/resolve-scope into the reach the listing filters by.

  List and read are independent keys: neither implies the other. The reach of an assignment never
  serves a key it does not carry. A listing permission with no reach is refused, never widened to
  the organization, and an explicit wildcard reaches only what is eligible right now.

  # ---- HR -----------------------------------------------------------------------------------------

  Scenario: The Finance manager listing employees receives the Finance scope only
    # Nino holds HR Manager through grp-a-hr-managers, whose assignment reaches dg-a-finance.
    When a product service resolves the scope of "user-nino" for "hr.employee.list" in "hr" of "org-a"
    Then the scope is restricted
    And the scope dimension is "Person"
    And the scope lists exactly the directory groups "dg-a-finance"
    And the scope lists no persons
    And the scope does not cover everyone in the organization
    And the scope was collected from assignments "assignment-a-hr-manager"
    # The same reach, record by record.
    When a gateway asks whether "user-nino" may "hr.employee.list" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-nino" may "hr.employee.list" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: The Engineering manager listing employees receives the Engineering scope only
    # Rusudan holds HR Manager through grp-a-hr-eng-unit, whose assignment reaches dg-a-engineering.
    When a product service resolves the scope of "user-rusudan" for "hr.employee.list" in "hr" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the directory groups "dg-a-engineering"
    And the scope was collected from assignments "assignment-a-hr-eng-unit"
    When a gateway asks whether "user-rusudan" may "hr.employee.list" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-rusudan" may "hr.employee.list" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: A user with the list permission and no reach does not receive unrestricted access
    # Tamar holds the same HR Manager role with no reach at all.
    When a product service resolves the scope of "user-tamar" for "hr.employee.list" in "hr" of "org-a"
    Then the scope is denied
    And the scope reason is "no_scope_row"
    And the scope was collected from assignments "assignment-a-hr-manager-unscoped"
    # Asked as a decision without a target, a collection key is a missing target, never a bulk allow.
    When a gateway asks whether "user-tamar" may "hr.employee.list" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_missing"
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-tamar" in "hr" of "org-a" is read
    Then permission "hr.employee.list" is configured but not effective because "no_scope_row"
    And the effective permissions include "hr.profile.read"

  Scenario: Everyone in the organization requires explicit configuration
    # Mariam's org-b assignment carries an explicit EveryoneInOrganization row; Nino's does not.
    When a product service resolves the scope of "user-mariam" for "hr.employee.list" in "hr" of "org-b"
    Then the scope is unrestricted
    And the scope covers everyone in the organization
    When a product service resolves the scope of "user-nino" for "hr.employee.list" in "hr" of "org-a"
    Then the scope is restricted
    And the scope does not cover everyone in the organization
    # Widening Nino to everyone is an administrator's explicit act, and it takes effect at once.
    Given the organization administrator of "org-a" is signed in
    When the scope of assignment "assignment-a-hr-manager" in "org-a" is set to:
      | Kind                   | Value |
      | EveryoneInOrganization |       |
    Then the request succeeds
    When a product service resolves the scope of "user-nino" for "hr.employee.list" in "hr" of "org-a"
    Then the scope is unrestricted
    And the scope covers everyone in the organization

  Scenario: List and read are independent, and the reach of one assignment never serves the other key
    Given the organization administrator of "org-a" is signed in
    And a custom role "Lister" exists in "hr" of "org-a" with permissions "hr.employee.list" as "$listRole"
    And a custom role "Reader" exists in "hr" of "org-a" with permissions "hr.employee.read" as "$readRole"
    And a group "Listers" exists in "hr" of "org-a" as "$listers"
    And a group "Readers" exists in "hr" of "org-a" as "$readers"
    And role "$listRole" is assigned to group "$listers" in "hr" of "org-a" as "$listAssignment"
    And role "$readRole" is assigned to group "$readers" in "hr" of "org-a" as "$readAssignment"
    And "user-bidzina" is a member of group "$listers" in "hr" of "org-a"
    And the scope of assignment "$listAssignment" is "DirectoryGroup" "dg-a-finance" in "org-a"
    # Listing is granted and reaches Finance; reading is not granted at all.
    When a product service resolves the scope of "user-bidzina" for "hr.employee.list" in "hr" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the directory groups "dg-a-finance"
    When a gateway asks whether "user-bidzina" may "hr.employee.read" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When a product service resolves the scope of "user-bidzina" for "hr.employee.read" in "hr" of "org-a"
    Then the scope is denied
    And the scope reason is "no_grant"
    # Reading arrives on another assignment with no reach of its own: the listing's Finance is not borrowed.
    When "user-bidzina" is added to group "$readers" in "hr" of "org-a"
    Then the request answers HTTP 204
    When a product service resolves the scope of "user-bidzina" for "hr.employee.read" in "hr" of "org-a"
    Then the scope is denied
    And the scope reason is "no_scope_row"
    And the scope was collected from assignments "$readAssignment"
    When a gateway asks whether "user-bidzina" may "hr.employee.read" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"

  # ---- Tikito -------------------------------------------------------------------------------------

  Scenario: An operator with Brand 1 receives Brand 1 only
    # Giorgi operates brand-a-1 by name.
    When a product service resolves the scope of "user-giorgi" for "tikito.ticket.list" in "tikito" of "org-a"
    Then the scope is restricted
    And the scope dimension is "Brand"
    And the scope lists exactly the brands "brand-a-1"
    And the scope does not cover all brands of the organization
    And the scope was collected from assignments "assignment-a-tikito-operator"
    When a gateway asks whether "user-giorgi" may "tikito.ticket.list" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-giorgi" may "tikito.ticket.list" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: An operator with Brand 1 and Brand 2 receives exactly those, and a new Brand 3 does not widen it
    Given the organization administrator of "org-a" is signed in
    When the scope of assignment "assignment-a-tikito-operator" in "tikito" of "org-a" is set to:
      | Kind  | Value     |
      | Brand | brand-a-1 |
      | Brand | brand-a-2 |
    Then the request succeeds
    When a product service resolves the scope of "user-giorgi" for "tikito.ticket.list" in "tikito" of "org-a"
    Then the scope lists exactly the brands "brand-a-1, brand-a-2"
    Given the Platform Administrator is signed in
    When a brand "Brand 3" is created in organization "org-a" for products "tikito" as "$brand3"
    Then the request answers HTTP 201
    When a product service resolves the scope of "user-giorgi" for "tikito.ticket.list" in "tikito" of "org-a"
    Then the scope lists exactly the brands "brand-a-1, brand-a-2"
    When a gateway asks whether "user-giorgi" may "tikito.ticket.list" on "Brand" "$brand3" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: Disabled brands are excluded from the listing
    Given the organization administrator of "org-a" is signed in
    And the scope of assignment "assignment-a-tikito-operator" in "tikito" of "org-a" is:
      | Kind  | Value     |
      | Brand | brand-a-1 |
      | Brand | brand-a-2 |
    Given the Platform Administrator is signed in
    When brand "brand-a-2" is disabled in organization "org-a"
    Then the request succeeds
    When a product service resolves the scope of "user-giorgi" for "tikito.ticket.list" in "tikito" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the brands "brand-a-1"
    When a gateway asks whether "user-giorgi" may "tikito.ticket.list" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_unavailable"

  Scenario: An explicit AllBrandsOfOrganization row reaches only the currently eligible brands
    # Nino views every brand of org-a through an explicit wildcard row.
    When a product service resolves the scope of "user-nino" for "tikito.ticket.list" in "tikito" of "org-a"
    Then the scope is unrestricted
    And the scope covers all brands of the organization
    And the scope lists exactly the brands "brand-a-1, brand-a-2"
    Given the Platform Administrator is signed in
    When brand "brand-a-1" is withdrawn from "tikito" in organization "org-a"
    Then the request succeeds
    When a product service resolves the scope of "user-nino" for "tikito.ticket.list" in "tikito" of "org-a"
    Then the scope is unrestricted
    And the scope lists exactly the brands "brand-a-2"
    When a gateway asks whether "user-nino" may "tikito.ticket.list" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_unavailable"

  Scenario: An empty set of eligible brands never means access to every brand
    # Both brands of org-a are withdrawn from Tikito. The wildcard is still configured, and it
    # reaches nothing: the answer is a restricted reach over no brand, not an unrestricted one.
    Given the Platform Administrator is signed in
    And brand "brand-a-1" is withdrawn from "tikito" in organization "org-a"
    And brand "brand-a-2" is withdrawn from "tikito" in organization "org-a"
    When a product service resolves the scope of "user-nino" for "tikito.ticket.list" in "tikito" of "org-a"
    Then the scope is restricted
    And the scope covers all brands of the organization
    And the scope lists no brands
    When a gateway asks whether "user-nino" may "tikito.ticket.list" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_unavailable"
    When a gateway asks whether "user-nino" may "tikito.ticket.list" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_unavailable"
    # Giving one brand back restores exactly that brand to the wildcard.
    When brand "brand-a-2" is made available to "tikito" in organization "org-a"
    Then the request succeeds
    When a product service resolves the scope of "user-nino" for "tikito.ticket.list" in "tikito" of "org-a"
    Then the scope is unrestricted
    And the scope lists exactly the brands "brand-a-2"

  Scenario: The Tikito listing is independent of the Tikito read and of the unscoped report
    # Mariam manages every brand of org-b: list, read and report are three different keys.
    When a product service resolves the scope of "user-mariam" for "tikito.ticket.list" in "tikito" of "org-b"
    Then the scope is unrestricted
    And the scope lists exactly the brands "brand-b-1"
    When a product service resolves the scope of "user-mariam" for "tikito.report.read" in "tikito" of "org-b"
    Then the scope is unscoped
    Given the organization administrator of "org-b" is signed in
    When permission "tikito.ticket.list" is removed from role "role-b-tikito-manager" in "tikito" of "org-b"
    Then the request answers HTTP 204
    When a product service resolves the scope of "user-mariam" for "tikito.ticket.list" in "tikito" of "org-b"
    Then the scope is denied
    And the scope reason is "no_grant"
    When a product service resolves the scope of "user-mariam" for "tikito.ticket.read" in "tikito" of "org-b"
    Then the scope is unrestricted
    When a gateway asks whether "user-mariam" may "tikito.ticket.read" on "Brand" "brand-b-1" in "tikito" of "org-b"
    Then access is allowed

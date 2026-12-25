Feature: Tikito ticket operations — create, delete, assign, close
  The four ticket keys that had no dedicated scenarios. All four are Brand-scoped: the target is
  the brand the ticket belongs to, or the brand it would be created under. Whether the ticket may
  actually be created, deleted, re-assigned to a given operator or closed in its current state is
  Tikito's workflow; the engine decides only whether the actor holds the key over that brand.

  Seeded org-a: user-giorgi — Tikito Operator (list, read, create, update, assign) over brand-a-1;
  user-nino — Tikito Viewer over all brands. org-b: user-mariam — Tikito Manager (… close, no
  delete) over all brands. Brands: brand-a-1, brand-a-2 (org-a), brand-b-1 (org-b).

  Scenario: Create — inside the assigned brand, outside it, and under a wildcard
    When a gateway asks whether "user-giorgi" may "tikito.ticket.create" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-tikito-operator"
    When a gateway asks whether "user-giorgi" may "tikito.ticket.create" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a product service resolves the scope of "user-giorgi" for "tikito.ticket.create" in "tikito" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the brands "brand-a-1"
    # Several brands, then every brand of the organization.
    Given the organization administrator of "org-a" is signed in
    When the scope of assignment "assignment-a-tikito-operator" in "tikito" of "org-a" is set to:
      | Kind  | Value     |
      | Brand | brand-a-1 |
      | Brand | brand-a-2 |
    Then the request succeeds
    When a gateway asks whether "user-giorgi" may "tikito.ticket.create" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is allowed
    When the scope of assignment "assignment-a-tikito-operator" is set to "AllBrandsOfOrganization" "-" in "tikito" of "org-a"
    Then the request succeeds
    When a product service resolves the scope of "user-giorgi" for "tikito.ticket.create" in "tikito" of "org-a"
    Then the scope is unrestricted
    And the scope lists exactly the brands "brand-a-1, brand-a-2"

  Scenario: Create — missing, unknown, foreign, disabled, withdrawn and never-given brands
    When a gateway asks whether "user-giorgi" may "tikito.ticket.create" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_missing"
    When a gateway asks whether "user-giorgi" may "tikito.ticket.create" on "Brand" "brand-nowhere" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_missing"
    When a gateway asks whether "user-giorgi" may "tikito.ticket.create" on "Brand" "brand-b-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a gateway asks whether "user-giorgi" may "tikito.ticket.create" on "Person" "emp-a-finance-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_missing"
    Given the Platform Administrator is signed in
    And a brand "HR only" exists in organization "org-a" for products "hr" as "$hrOnly"
    When a gateway asks whether "user-nino" may "tikito.ticket.read" on "Brand" "$hrOnly" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_unavailable"
    When brand "brand-a-1" is disabled in organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-giorgi" may "tikito.ticket.create" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_unavailable"
    When brand "brand-a-1" is enabled in organization "org-a"
    Then the request succeeds
    When brand "brand-a-2" is withdrawn from "tikito" in organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-nino" may "tikito.ticket.read" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_unavailable"
    # Disabling brand-a-1 above revoked Nino's explicit HR row that named it, and re-enabling did not
    # restore it (reactivation is conservative), so her HR brand key now has no reach at all.
    When a gateway asks whether "user-nino" may "hr.brand-report.read" on "Brand" "brand-a-2" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"
    And the assignments considered were "assignment-a-hr-brand-reporting"

  Scenario: Create — a brand added later, and revocation by scope, permission, assignment, membership and product
    Given the organization administrator of "org-a" is signed in
    And a custom role "Ticket creator" exists in "tikito" of "org-a" with permissions "tikito.ticket.create" as "$role"
    And a group "Ticket creators" exists in "tikito" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "tikito" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "tikito" of "org-a"
    And the scope of assignment "$assignment" is "Brand" "brand-a-1" in "tikito" of "org-a"
    When a gateway asks whether "user-bidzina" may "tikito.ticket.create" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is allowed
    Given the Platform Administrator is signed in
    When a brand "Late brand" is created in organization "org-a" for products "tikito" as "$late"
    Then the request answers HTTP 201
    When a gateway asks whether "user-bidzina" may "tikito.ticket.create" on "Brand" "$late" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a gateway asks whether "user-nino" may "tikito.ticket.read" on "Brand" "$late" in "tikito" of "org-a"
    Then access is allowed
    Given the organization administrator of "org-a" is signed in
    When the scope of assignment "$assignment" in "tikito" of "org-a" is removed
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "tikito.ticket.create" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"
    When the scope of assignment "$assignment" is set to "Brand" "brand-a-1" in "tikito" of "org-a"
    Then the request succeeds
    When permission "tikito.ticket.create" is removed from role "$role" in "tikito" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "tikito.ticket.create" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When permission "tikito.ticket.create" is attached to role "$role" in "tikito" of "org-a"
    Then the request answers HTTP 204
    When the membership of "user-bidzina" in "org-a" is disabled
    When a gateway asks whether "user-bidzina" may "tikito.ticket.create" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"
    When the membership of "user-bidzina" in "org-a" is reactivated
    Given the Platform Administrator is signed in
    When product "tikito" is disabled for organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-bidzina" may "tikito.ticket.create" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "product_not_enabled_for_organization"
    When product "tikito" is enabled for organization "org-a"
    Then the request succeeds
    Given the organization administrator of "org-a" is signed in
    When role "$role" is unassigned from group "$group" in "tikito" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "tikito.ticket.create" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "no_grant"

  Scenario: Delete — the critical case: read over Brand 1 and delete over Brand 2 on two assignments
    Given the organization administrator of "org-a" is signed in
    And a custom role "Ticket reader" exists in "tikito" of "org-a" with permissions "tikito.ticket.read" as "$readRole"
    And a custom role "Ticket deleter" exists in "tikito" of "org-a" with permissions "tikito.ticket.delete" as "$deleteRole"
    And a group "Brand 1 readers" exists in "tikito" of "org-a" as "$readGroup"
    And a group "Brand 2 deleters" exists in "tikito" of "org-a" as "$deleteGroup"
    And role "$readRole" is assigned to group "$readGroup" in "tikito" of "org-a" as "$readAssignment"
    And role "$deleteRole" is assigned to group "$deleteGroup" in "tikito" of "org-a" as "$deleteAssignment"
    And "user-bidzina" is a member of group "$readGroup" in "tikito" of "org-a"
    And "user-bidzina" is a member of group "$deleteGroup" in "tikito" of "org-a"
    And the scope of assignment "$readAssignment" is "Brand" "brand-a-1" in "tikito" of "org-a"
    And the scope of assignment "$deleteAssignment" is "Brand" "brand-a-2" in "tikito" of "org-a"
    When a gateway asks whether "user-bidzina" may "tikito.ticket.read" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is allowed
    And access is granted through assignment "$readAssignment"
    When a gateway asks whether "user-bidzina" may "tikito.ticket.read" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    And the assignments considered were "$readAssignment"
    When a gateway asks whether "user-bidzina" may "tikito.ticket.delete" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    And the assignments considered were "$deleteAssignment"
    When a gateway asks whether "user-bidzina" may "tikito.ticket.delete" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is allowed
    And access is granted through assignment "$deleteAssignment"
    # Read or update without delete never deletes; the seeded operator has update, not delete.
    When a gateway asks whether "user-giorgi" may "tikito.ticket.delete" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    # One remaining valid assignment, then the last one removed.
    When role "$readRole" is unassigned from group "$readGroup" in "tikito" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "tikito.ticket.delete" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is allowed
    When role "$deleteRole" is unassigned from group "$deleteGroup" in "tikito" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "tikito.ticket.delete" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is denied
    And the reason is "no_grant"

  Scenario: Delete — disabled brand, cross-organization brand, cross-product availability and the wildcard
    Given the organization administrator of "org-a" is signed in
    And a custom role "Wide deleter" exists in "tikito" of "org-a" with permissions "tikito.ticket.delete" as "$role"
    And a group "Wide deleters" exists in "tikito" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "tikito" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "tikito" of "org-a"
    And the scope of assignment "$assignment" is "AllBrandsOfOrganization" "-" in "tikito" of "org-a"
    When a gateway asks whether "user-bidzina" may "tikito.ticket.delete" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "tikito.ticket.delete" on "Brand" "brand-b-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    Given the Platform Administrator is signed in
    When brand "brand-a-2" is disabled in organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-bidzina" may "tikito.ticket.delete" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_unavailable"
    When a product service resolves the scope of "user-bidzina" for "tikito.ticket.delete" in "tikito" of "org-a"
    Then the scope is unrestricted
    And the scope lists exactly the brands "brand-a-1"
    When brand "brand-a-1" is withdrawn from "tikito" in organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-bidzina" may "tikito.ticket.delete" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_unavailable"
    # The same brand remains an HR brand reach for Nino.
    When a gateway asks whether "user-nino" may "hr.brand-report.read" on "Brand" "brand-a-1" in "hr" of "org-a"
    Then access is allowed

  Scenario: Assign — decided against the ticket's brand; the operator receiving the ticket is Tikito's business
    When a gateway asks whether "user-giorgi" may "tikito.ticket.assign" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-tikito-operator"
    When a gateway asks whether "user-giorgi" may "tikito.ticket.assign" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a gateway asks whether "user-giorgi" may "tikito.ticket.assign" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_missing"
    When a gateway asks whether "user-giorgi" may "tikito.ticket.assign" on "Person" "emp-a-finance-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_missing"
    # Nino (viewer) holds no assign key; Mariam holds it in org-b and not in org-a.
    When a gateway asks whether "user-nino" may "tikito.ticket.assign" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When a gateway asks whether "user-mariam" may "tikito.ticket.assign" on "Brand" "brand-b-1" in "tikito" of "org-b"
    Then access is allowed
    When a gateway asks whether "user-mariam" may "tikito.ticket.assign" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"
    # Disabled brand, disabled subscription, disabled user, disabled membership.
    Given the Platform Administrator is signed in
    When brand "brand-a-1" is disabled in organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-giorgi" may "tikito.ticket.assign" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_unavailable"
    When brand "brand-a-1" is enabled in organization "org-a"
    Then the request succeeds
    # Re-enabling is conservative: the explicit row was revoked and is named again by the administrator.
    Given the organization administrator of "org-a" is signed in
    When the scope of assignment "assignment-a-tikito-operator" is set to "Brand" "brand-a-1" in "tikito" of "org-a"
    Then the request succeeds
    Given the Platform Administrator is signed in
    When product "tikito" is disabled for organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-giorgi" may "tikito.ticket.assign" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "product_not_enabled_for_organization"
    When product "tikito" is enabled for organization "org-a"
    Then the request succeeds
    When the account of "user-giorgi" is disabled
    When a gateway asks whether "user-giorgi" may "tikito.ticket.assign" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "user_disabled"
    When the account of "user-giorgi" is reactivated
    When the membership of "user-giorgi" in "org-a" is disabled
    When a gateway asks whether "user-giorgi" may "tikito.ticket.assign" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"
    When the membership of "user-giorgi" in "org-a" is reactivated
    When a gateway asks whether "user-giorgi" may "tikito.ticket.assign" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is allowed

  Scenario: Assign — inherited through several groups, revoked per assignment and per scope, same-assignment invariant
    Given the organization administrator of "org-a" is signed in
    And a custom role "Dispatcher" exists in "tikito" of "org-a" with permissions "tikito.ticket.assign" as "$role"
    And a group "Dispatch desk" exists in "tikito" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "tikito" of "org-a" as "$assignment"
    And "user-giorgi" is a member of group "$group" in "tikito" of "org-a"
    And the scope of assignment "$assignment" is "Brand" "brand-a-2" in "tikito" of "org-a"
    # Two assignments carry assign: the seeded operator (brand-a-1) and the dispatcher (brand-a-2).
    When a gateway asks whether "user-giorgi" may "tikito.ticket.assign" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"
    When a product service resolves the scope of "user-giorgi" for "tikito.ticket.assign" in "tikito" of "org-a"
    Then the scope lists exactly the brands "brand-a-1, brand-a-2"
    And the scope was collected from assignments "assignment-a-tikito-operator, $assignment"
    # The dispatcher's brand-a-2 does not serve a key the dispatcher role does not carry.
    When a gateway asks whether "user-giorgi" may "tikito.ticket.update" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    And the assignments considered were "assignment-a-tikito-operator"
    When the scope of assignment "$assignment" in "tikito" of "org-a" is removed
    Then the request answers HTTP 204
    When a gateway asks whether "user-giorgi" may "tikito.ticket.assign" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When role "$role" is unassigned from group "$group" in "tikito" of "org-a"
    Then the request answers HTTP 204
    When a product service resolves the scope of "user-giorgi" for "tikito.ticket.assign" in "tikito" of "org-a"
    Then the scope lists exactly the brands "brand-a-1"
    And the scope was collected from assignments "assignment-a-tikito-operator"

  Scenario: Close — within and outside the brand scope; read-only, create-only and update-only roles cannot close
    When a gateway asks whether "user-mariam" may "tikito.ticket.close" on "Brand" "brand-b-1" in "tikito" of "org-b"
    Then access is allowed
    And access is granted through assignment "assignment-b-tikito-manager"
    When a gateway asks whether "user-mariam" may "tikito.ticket.close" on "Brand" "brand-a-1" in "tikito" of "org-b"
    Then access is denied
    And the reason is "target_outside_scope"
    When a gateway asks whether "user-nino" may "tikito.ticket.close" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When a gateway asks whether "user-giorgi" may "tikito.ticket.close" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    Given the organization administrator of "org-a" is signed in
    And a custom role "Creator only" exists in "tikito" of "org-a" with permissions "tikito.ticket.create" as "$createRole"
    And a custom role "Updater only" exists in "tikito" of "org-a" with permissions "tikito.ticket.update" as "$updateRole"
    And a group "Creators" exists in "tikito" of "org-a" as "$createGroup"
    And a group "Updaters" exists in "tikito" of "org-a" as "$updateGroup"
    And role "$createRole" is assigned to group "$createGroup" in "tikito" of "org-a" as "$createAssignment"
    And role "$updateRole" is assigned to group "$updateGroup" in "tikito" of "org-a" as "$updateAssignment"
    And "user-bidzina" is a member of group "$createGroup" in "tikito" of "org-a"
    And "user-bidzina" is a member of group "$updateGroup" in "tikito" of "org-a"
    And the scope of assignment "$createAssignment" is "AllBrandsOfOrganization" "-" in "tikito" of "org-a"
    And the scope of assignment "$updateAssignment" is "AllBrandsOfOrganization" "-" in "tikito" of "org-a"
    When a gateway asks whether "user-bidzina" may "tikito.ticket.close" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When a gateway asks whether "user-bidzina" may "tikito.ticket.update" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is allowed

  Scenario: Close — custom role, several roles and assignments, brand activation changes, wildcard, revocation, isolation
    Given the organization administrator of "org-a" is signed in
    And a custom role "Closer" exists in "tikito" of "org-a" with permissions "tikito.ticket.close" as "$closeRole"
    And a custom role "Supervisor" exists in "tikito" of "org-a" with permissions "tikito.ticket.read, tikito.ticket.close" as "$supervisorRole"
    And a group "Closers" exists in "tikito" of "org-a" as "$closeGroup"
    And a group "Supervisors" exists in "tikito" of "org-a" as "$supervisorGroup"
    And role "$closeRole" is assigned to group "$closeGroup" in "tikito" of "org-a" as "$closeAssignment"
    And role "$supervisorRole" is assigned to group "$supervisorGroup" in "tikito" of "org-a" as "$supervisorAssignment"
    And "user-bidzina" is a member of group "$closeGroup" in "tikito" of "org-a"
    And "user-bidzina" is a member of group "$supervisorGroup" in "tikito" of "org-a"
    And the scope of assignment "$closeAssignment" is "Brand" "brand-a-1" in "tikito" of "org-a"
    And the scope of assignment "$supervisorAssignment" is "AllBrandsOfOrganization" "-" in "tikito" of "org-a"
    When a gateway asks whether "user-bidzina" may "tikito.ticket.close" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is allowed
    And the assignments considered were "$closeAssignment, $supervisorAssignment"
    When a gateway asks whether "user-bidzina" may "tikito.ticket.close" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is allowed
    And access is granted through assignment "$supervisorAssignment"
    When a gateway asks whether "user-bidzina" may "tikito.ticket.close" on "Brand" "brand-b-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    Given the Platform Administrator is signed in
    When brand "brand-a-2" is disabled in organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-bidzina" may "tikito.ticket.close" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_unavailable"
    When brand "brand-a-2" is enabled in organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-bidzina" may "tikito.ticket.close" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is allowed
    Given the organization administrator of "org-a" is signed in
    When permission "tikito.ticket.close" is removed from role "$supervisorRole" in "tikito" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "tikito.ticket.close" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    And the assignments considered were "$closeAssignment"
    When "user-bidzina" is removed from group "$closeGroup" in "tikito" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "tikito.ticket.close" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    # Organization isolation: org-b's manager closes org-b tickets only.
    When a gateway asks whether "user-mariam" may "tikito.ticket.close" on "Brand" "brand-b-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"

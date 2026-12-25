Feature: Tikito scoped RBAC lifecycle
  Tikito is the second Scoped RBAC product, served by its own module and its own controller, and
  its scope dimension is the brand. A ticket permission says what may be done; the Brand rows of
  the assignment that carries it say over which brands, and both must come from the same
  assignment. Listing and reporting are unscoped.

  Nothing HR proves transfers to Tikito: it shares the kernel invariants and not the code. So the
  same access is built, scoped, narrowed, widened, revoked and restored here, through the Tikito
  routes, with one unchanged user identity throughout.

  Scenario: Building, scoping by brand, narrowing, widening and removing Tikito access end to end
    # 1. Tikito is provisioned for org-a with its four Default roles.
    Given the organization administrator of "org-a" is signed in
    When the roles of "tikito" in "org-a" are listed
    Then the request succeeds
    And exactly 4 Default roles are listed
    And a Default role provisioned from template "tmpl-tikito-viewer" is listed
    And a Default role provisioned from template "tmpl-tikito-operator" is listed
    And a Default role provisioned from template "tmpl-tikito-manager" is listed
    And a Default role provisioned from template "tmpl-tikito-administrator" is listed
    And every listed role belongs to organization "org-a"

    # 2. The catalogue: every ticket key, the listing included, is scoped by brand; only the report is unscoped.
    When the permission catalog of "tikito" in "org-a" is listed
    Then the request succeeds
    And every catalog entry belongs to product "tikito"
    And the permission catalog contains "tikito.ticket.list" with dimension "Brand"
    And the permission catalog contains "tikito.ticket.read" with dimension "Brand"
    And the permission catalog contains "tikito.ticket.create" with dimension "Brand"
    And the permission catalog contains "tikito.ticket.update" with dimension "Brand"
    And the permission catalog contains "tikito.ticket.delete" with dimension "Brand"
    And the permission catalog contains "tikito.ticket.assign" with dimension "Brand"
    And the permission catalog contains "tikito.ticket.close" with dimension "Brand"
    And the permission catalog contains "tikito.report.read" with dimension "None"
    And the permission catalog does not contain "hr.brand-report.read"

    # 3. An active member of org-a who holds nothing in Tikito.
    When the effective access of "user-bidzina" in "tikito" of "org-a" is read
    Then the request succeeds
    And nothing is held
    When a gateway asks whether "user-bidzina" may "tikito.ticket.read" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    And no assignment is reported

    # 4 to 8. A role, two permissions, a group, an assignment and a member.
    When a custom role "Brand desk" is created in "tikito" of "org-a" as "$role"
    Then the request answers HTTP 201
    When permission "tikito.ticket.read" is attached to role "$role" in "tikito" of "org-a"
    Then the request answers HTTP 204
    When permission "tikito.ticket.list" is attached to role "$role" in "tikito" of "org-a"
    Then the request answers HTTP 204
    When a group "Brand desk" is created in "tikito" of "org-a" as "$group"
    Then the request answers HTTP 201
    When role "$role" is assigned to group "$group" in "tikito" of "org-a" as "$assignment"
    Then the request answers HTTP 201
    # Still nothing: everything exists except the link to a person.
    When a gateway asks whether "user-bidzina" may "tikito.ticket.list" in "tikito" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When "user-bidzina" is added to group "$group" in "tikito" of "org-a"
    Then the request answers HTTP 204

    # 9. Both keys are held and reach no brand yet: the listing is a collection permission over
    # brands, so without a reach there is nothing to list.
    When a gateway asks whether "user-bidzina" may "tikito.ticket.list" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_missing"
    When a gateway asks whether "user-bidzina" may "tikito.ticket.read" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"
    And the assignments considered were "$assignment"

    # 10. The collection question agrees for both keys.
    When a product service resolves the scope of "user-bidzina" for "tikito.ticket.list" in "tikito" of "org-a"
    Then the scope is denied
    And the scope reason is "no_scope_row"
    And the scope was collected from assignments "$assignment"
    When a product service resolves the scope of "user-bidzina" for "tikito.ticket.read" in "tikito" of "org-a"
    Then the scope is denied
    And the scope reason is "no_scope_row"

    # 11. What Tikito may be given a reach over: the organization's brands, and no other's.
    When the available brands of "tikito" in "org-a" are listed
    Then the request succeeds
    And exactly the brands "brand-a-1, brand-a-2" are listed
    And every listed brand is available

    # 12. One brand.
    When the scope of assignment "$assignment" is set to "Brand" "brand-a-1" in "tikito" of "org-a"
    Then the request succeeds
    When the scope of assignment "$assignment" in "tikito" of "org-a" is read
    Then the assignment reaches "Brand" "brand-a-1"
    And the assignment has exactly 1 scope row
    When a gateway asks whether "user-bidzina" may "tikito.ticket.read" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"
    When a gateway asks whether "user-bidzina" may "tikito.ticket.read" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a product service resolves the scope of "user-bidzina" for "tikito.ticket.read" in "tikito" of "org-a"
    Then the scope is restricted
    And the scope dimension is "Brand"
    And the scope lists exactly the brands "brand-a-1"
    And the scope does not cover all brands of the organization
    # The listing shares the reach: the same assignment carries both keys.
    When a product service resolves the scope of "user-bidzina" for "tikito.ticket.list" in "tikito" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the brands "brand-a-1"

    # 13. Person kinds are not Tikito's dimension and are refused, leaving the reach as it was.
    When the scope of assignment "$assignment" is set to "DirectoryGroup" "dg-a-finance" in "tikito" of "org-a"
    Then the request is refused with HTTP 400
    When the scope of assignment "$assignment" is set to "EveryoneInOrganization" "-" in "tikito" of "org-a"
    Then the request is refused with HTTP 400
    When the scope of assignment "$assignment" in "tikito" of "org-a" is read
    Then the assignment reaches "Brand" "brand-a-1"

    # 14. Two brands: the set is replaced, never appended to.
    When the scope of assignment "$assignment" in "tikito" of "org-a" is set to:
      | Kind  | Value     |
      | Brand | brand-a-1 |
      | Brand | brand-a-2 |
    Then the request succeeds
    And the assignment has exactly 2 scope rows
    When a gateway asks whether "user-bidzina" may "tikito.ticket.read" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is allowed
    When a product service resolves the scope of "user-bidzina" for "tikito.ticket.read" in "tikito" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the brands "brand-a-1, brand-a-2"

    # 15. A key the assignment does not carry is not reached, however wide the brand reach.
    When a gateway asks whether "user-bidzina" may "tikito.ticket.close" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "no_grant"

    # 16. Every brand of the organization, as an explicit wildcard.
    When the scope of assignment "$assignment" is set to "AllBrandsOfOrganization" "-" in "tikito" of "org-a"
    Then the request succeeds
    And the assignment has exactly 1 scope row
    When a product service resolves the scope of "user-bidzina" for "tikito.ticket.read" in "tikito" of "org-a"
    Then the scope is unrestricted
    And the scope covers all brands of the organization
    And the scope lists exactly the brands "brand-a-1, brand-a-2"
    When a gateway asks whether "user-bidzina" may "tikito.ticket.read" on "Brand" "brand-b-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

    # 17. A brand created later is in reach of the wildcard once Tikito is given it.
    Given the Platform Administrator is signed in
    When a brand "Nebi Express" is created in organization "org-a" for products "tikito" as "$brand"
    Then the request answers HTTP 201
    When a gateway asks whether "user-bidzina" may "tikito.ticket.read" on "Brand" "$brand" in "tikito" of "org-a"
    Then access is allowed
    When a product service resolves the scope of "user-bidzina" for "tikito.ticket.read" in "tikito" of "org-a"
    Then the scope lists exactly the brands "brand-a-1, brand-a-2, $brand"

    # 18. Narrowing back to one named brand: the new brand drops out.
    Given the organization administrator of "org-a" is signed in
    When the scope of assignment "$assignment" is set to "Brand" "brand-a-2" in "tikito" of "org-a"
    Then the request succeeds
    When a gateway asks whether "user-bidzina" may "tikito.ticket.read" on "Brand" "$brand" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

    # 19. Configured and effective agree while every gate is open.
    When the effective access of "user-bidzina" in "tikito" of "org-a" is read
    Then the effective permissions are "tikito.ticket.list, tikito.ticket.read"
    And the effective permissions are a subset of the configured permissions
    And the effective access reports 1 assignment

    # 20. Removing the permission from the role denies at once; the reach is kept on the assignment.
    When permission "tikito.ticket.read" is removed from role "$role" in "tikito" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "tikito.ticket.read" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When the scope of assignment "$assignment" in "tikito" of "org-a" is read
    Then the assignment reaches "Brand" "brand-a-2"

    # 21. Attaching it again allows again, with no token reissued anywhere.
    When permission "tikito.ticket.read" is attached to role "$role" in "tikito" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "tikito.ticket.read" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"

    # 22. Removing the reach narrows the scoped key to nobody and leaves the unscoped key alone.
    When the scope of assignment "$assignment" in "tikito" of "org-a" is removed
    Then the request answers HTTP 204
    When the scope of assignment "$assignment" in "tikito" of "org-a" is read
    Then the assignment reaches nothing
    When a gateway asks whether "user-bidzina" may "tikito.ticket.read" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"
    When a product service resolves the scope of "user-bidzina" for "tikito.ticket.list" in "tikito" of "org-a"
    Then the scope is denied
    And the scope reason is "no_scope_row"

    # 23. Removing the member revokes everything the group gave.
    When "user-bidzina" is removed from group "$group" in "tikito" of "org-a"
    Then the request answers HTTP 204
    When a product service resolves the scope of "user-bidzina" for "tikito.ticket.list" in "tikito" of "org-a"
    Then the scope is denied
    And the scope reason is "no_grant"
    When the effective access of "user-bidzina" in "tikito" of "org-a" is read
    Then nothing is held

    # 24. Every change was recorded against the administrator who made it.
    When the audit of "tikito" in "org-a" is read
    Then the request succeeds
    And the audit records an action "role.created" by "user-keti"
    And the audit records an action "role.permission.attached" by "user-keti"
    And the audit records an action "group.created" by "user-keti"
    And the audit records an action "assignment.created" by "user-keti"
    And the audit records an action "group.member.added" by "user-keti"
    And the audit records an action "assignment.scope.configured" by "user-keti"
    And the audit records an action "assignment.scope.removed" by "user-keti"
    And the audit records an action "role.permission.removed" by "user-keti"
    And the audit records an action "group.member.removed" by "user-keti"
    And the audit targets organization "org-a"

  Scenario: The seeded Tikito configuration reaches exactly what it names
    # Giorgi operates brand-a-1 by name; Nino views every brand; Mariam manages every brand of org-b.
    When a gateway asks whether "user-giorgi" may "tikito.ticket.update" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-tikito-operator"
    When a gateway asks whether "user-giorgi" may "tikito.ticket.update" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a gateway asks whether "user-giorgi" may "tikito.ticket.close" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    # The operator lists the tickets of brand-a-1 and no other.
    When a product service resolves the scope of "user-giorgi" for "tikito.ticket.list" in "tikito" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the brands "brand-a-1"

    When a gateway asks whether "user-nino" may "tikito.ticket.read" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-tikito-viewer"
    When a gateway asks whether "user-nino" may "tikito.ticket.create" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is denied
    And the reason is "no_grant"

    When a gateway asks whether "user-mariam" may "tikito.report.read" in "tikito" of "org-b"
    Then access is allowed
    When a gateway asks whether "user-mariam" may "tikito.ticket.close" on "Brand" "brand-b-1" in "tikito" of "org-b"
    Then access is allowed
    And access is granted through assignment "assignment-b-tikito-manager"
    When a gateway asks whether "user-mariam" may "tikito.ticket.delete" on "Brand" "brand-b-1" in "tikito" of "org-b"
    Then access is denied
    And the reason is "no_grant"

    # Giorgi belongs to org-b as well and holds nothing there.
    When a gateway asks whether "user-giorgi" may "tikito.ticket.read" on "Brand" "brand-b-1" in "tikito" of "org-b"
    Then access is denied
    And the reason is "no_grant"
    # And an org-a reach is not an org-b reach, however the question is phrased.
    When a gateway asks whether "user-giorgi" may "tikito.ticket.update" on "Brand" "brand-b-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: A brand reach on one assignment does not serve a key carried by another
    # Giorgi reaches brand-a-1 through the operator assignment. A second assignment gives him
    # close with no reach; the operator's brand must not be borrowed for it.
    Given the organization administrator of "org-a" is signed in
    And a custom role "Closer" exists in "tikito" of "org-a" with permissions "tikito.ticket.close" as "$closeRole"
    And a group "Closers" exists in "tikito" of "org-a" as "$closeGroup"
    And role "$closeRole" is assigned to group "$closeGroup" in "tikito" of "org-a" as "$closeAssignment"
    And "user-giorgi" is a member of group "$closeGroup" in "tikito" of "org-a"

    When a gateway asks whether "user-giorgi" may "tikito.ticket.close" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"
    And the assignments considered were "$closeAssignment"
    When a product service resolves the scope of "user-giorgi" for "tikito.ticket.close" in "tikito" of "org-a"
    Then the scope is denied
    And the scope reason is "no_scope_row"
    And the scope was collected from assignments "$closeAssignment"

    When the scope of assignment "$closeAssignment" is set to "Brand" "brand-a-2" in "tikito" of "org-a"
    Then the request succeeds
    When a gateway asks whether "user-giorgi" may "tikito.ticket.close" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a gateway asks whether "user-giorgi" may "tikito.ticket.close" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is allowed
    And access is granted through assignment "$closeAssignment"
    # Update still reaches brand-a-1 only, through the operator assignment only.
    When a gateway asks whether "user-giorgi" may "tikito.ticket.update" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a product service resolves the scope of "user-giorgi" for "tikito.ticket.update" in "tikito" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the brands "brand-a-1"
    And the scope was collected from assignments "assignment-a-tikito-operator"

  Scenario: Two assignments carrying the same key are merged, and both are named
    Given the organization administrator of "org-a" is signed in
    And a custom role "Second desk" exists in "tikito" of "org-a" with permissions "tikito.ticket.update" as "$role"
    And a group "Second desk" exists in "tikito" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "tikito" of "org-a" as "$second"
    And "user-giorgi" is a member of group "$group" in "tikito" of "org-a"
    And the scope of assignment "$second" is "Brand" "brand-a-2" in "tikito" of "org-a"
    When a product service resolves the scope of "user-giorgi" for "tikito.ticket.update" in "tikito" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the brands "brand-a-1, brand-a-2"
    And the scope was collected from assignments "assignment-a-tikito-operator, $second"
    When a gateway asks whether "user-giorgi" may "tikito.ticket.update" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is allowed
    And access is granted through assignment "$second"
    # Both reach brand-a-1 once the second is widened, and the decision names both, in one order.
    When the scope of assignment "$second" is set to "AllBrandsOfOrganization" "-" in "tikito" of "org-a"
    Then the request succeeds
    When a gateway asks whether "user-giorgi" may "tikito.ticket.update" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is allowed
    And the assignments considered were "assignment-a-tikito-operator, $second"

  Scenario: Tikito is administered per organization, and a Tikito session administers nothing
    Given the organization administrator of "org-a" is signed in
    When a group "Intruder" is created in "tikito" of "org-b"
    Then the request is refused with HTTP 403
    And the message mentions "organization org-b"
    When the scope of assignment "assignment-b-tikito-manager" in "tikito" of "org-b" is read
    Then the request is refused with HTTP 403
    Given the organization administrator of "org-b" is signed in
    When the scope of assignment "assignment-b-tikito-manager" in "tikito" of "org-b" is read
    Then the request succeeds
    And the assignment reaches "AllBrandsOfOrganization" "-"
    # A session for the product itself is a business session: it authenticates and administers nothing.
    Given "user-giorgi" is signed in to "org-a" for product "tikito"
    When the groups of "tikito" in "org-a" are listed
    Then the request is refused with HTTP 403
    When the available brands of "tikito" in "org-a" are listed
    Then the request is refused with HTTP 403

  Scenario: Disabling Tikito for the organization closes its administration and its decisions, and keeps its configuration
    Given the Platform Administrator is signed in
    When product "tikito" is disabled for organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-giorgi" may "tikito.ticket.update" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "product_not_enabled_for_organization"
    When a product service resolves the scope of "user-nino" for "tikito.ticket.read" in "tikito" of "org-a"
    Then the scope is denied
    And the scope reason is "product_not_enabled_for_organization"
    When a development token is requested for "user-giorgi" in "org-a" for product "tikito"
    Then the token is refused with reason "product_not_enabled_for_organization"
    Given the organization administrator of "org-a" is signed in
    When the groups of "tikito" in "org-a" are listed
    Then the request is refused with HTTP 409
    # HR is a different product and is untouched.
    When a gateway asks whether "user-nino" may "hr.profile.read" in "hr" of "org-a"
    Then access is allowed
    # Configured is not effective. The organization administrator cannot open a product that is
    # switched off; the platform tier, whose job the recovery is, reads what will come back.
    When the effective access of "user-giorgi" in "tikito" of "org-a" is read
    Then the request is refused with HTTP 409
    Given the Platform Administrator is signed in
    When the effective access of "user-giorgi" in "tikito" of "org-a" is read
    Then the request succeeds
    And the configured permissions include "tikito.ticket.update"
    And no effective permissions are held
    And the effective access reason is "product_not_enabled_for_organization"
    When product "tikito" is enabled for organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-giorgi" may "tikito.ticket.update" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-tikito-operator"

  Scenario: The platform provisions brands for Tikito in an organization, and the administrator scopes access to them
    # 1 to 5. The platform tier selects org-b, confirms Tikito is enabled there, and creates three
    # brands available to Tikito. org-b already has one brand of its own, brand-b-1.
    Given the Platform Administrator is signed in
    When product "tikito" is enabled for organization "org-b"
    Then the request succeeds
    When a brand "Brand 1" is created in organization "org-b" for products "tikito" as "$brand1"
    Then the request answers HTTP 201
    And the brand is available in "tikito"
    When a brand "Brand 2" is created in organization "org-b" for products "tikito" as "$brand2"
    Then the request answers HTTP 201
    When a brand "Brand 3" is created in organization "org-b" for products "tikito" as "$brand3"
    Then the request answers HTTP 201
    When the brands of "tikito" in organization "org-b" are listed by the platform
    Then exactly the brands "brand-b-1, $brand1, $brand2, $brand3" are listed
    And every listed brand is available

    # 6 to 11. The administrator of org-b builds an operator desk and puts Giorgi, a member of
    # org-b who holds nothing there, into it.
    Given the organization administrator of "org-b" is signed in
    When a custom role "Operator desk" is created in "tikito" of "org-b" as "$role"
    Then the request answers HTTP 201
    When permission "tikito.ticket.read" is attached to role "$role" in "tikito" of "org-b"
    Then the request answers HTTP 204
    When permission "tikito.ticket.update" is attached to role "$role" in "tikito" of "org-b"
    Then the request answers HTTP 204
    When a group "Operator desk" is created in "tikito" of "org-b" as "$group"
    Then the request answers HTTP 201
    When role "$role" is assigned to group "$group" in "tikito" of "org-b" as "$assignment"
    Then the request answers HTTP 201
    When "user-giorgi" is added to group "$group" in "tikito" of "org-b"
    Then the request answers HTTP 204

    # 12 and 13. Giorgi's own Tikito session in org-b opens; the role alone reaches no brand.
    When a development token is requested for "user-giorgi" in "org-b" for product "tikito"
    Then the request answers HTTP 200
    And the token names organization "org-b"
    And the token names product "tikito"
    When a gateway asks whether "user-giorgi" may "tikito.ticket.update" on "Brand" "$brand1" in "tikito" of "org-b"
    Then access is denied
    And the reason is "no_scope_row"
    When a product service resolves the scope of "user-giorgi" for "tikito.ticket.update" in "tikito" of "org-b"
    Then the scope is denied
    And the scope reason is "no_scope_row"

    # 14 to 16. Brand 1.
    Given the organization administrator of "org-b" is signed in
    When the scope of assignment "$assignment" is set to "Brand" "$brand1" in "tikito" of "org-b"
    Then the request succeeds
    When a gateway asks whether "user-giorgi" may "tikito.ticket.update" on "Brand" "$brand1" in "tikito" of "org-b"
    Then access is allowed
    And access is granted through assignment "$assignment"
    When a gateway asks whether "user-giorgi" may "tikito.ticket.update" on "Brand" "$brand2" in "tikito" of "org-b"
    Then access is denied
    And the reason is "target_outside_scope"
    When a product service resolves the scope of "user-giorgi" for "tikito.ticket.update" in "tikito" of "org-b"
    Then the scope is restricted
    And the scope lists exactly the brands "$brand1"

    # 17 to 19. Brand 2 added: both reach, Brand 3 does not.
    When the scope of assignment "$assignment" in "tikito" of "org-b" is set to:
      | Kind  | Value   |
      | Brand | $brand1 |
      | Brand | $brand2 |
    Then the request succeeds
    When a gateway asks whether "user-giorgi" may "tikito.ticket.update" on "Brand" "$brand1" in "tikito" of "org-b"
    Then access is allowed
    When a gateway asks whether "user-giorgi" may "tikito.ticket.update" on "Brand" "$brand2" in "tikito" of "org-b"
    Then access is allowed
    When a gateway asks whether "user-giorgi" may "tikito.ticket.update" on "Brand" "$brand3" in "tikito" of "org-b"
    Then access is denied
    And the reason is "target_outside_scope"
    When a product service resolves the scope of "user-giorgi" for "tikito.ticket.update" in "tikito" of "org-b"
    Then the scope is restricted
    And the scope lists exactly the brands "$brand1, $brand2"

    # 20 and 21. Brand 4 appears later: an explicit reach never widens by itself.
    Given the Platform Administrator is signed in
    When a brand "Brand 4" is created in organization "org-b" for products "tikito" as "$brand4"
    Then the request answers HTTP 201
    When a gateway asks whether "user-giorgi" may "tikito.ticket.update" on "Brand" "$brand4" in "tikito" of "org-b"
    Then access is denied
    And the reason is "target_outside_scope"
    When a product service resolves the scope of "user-giorgi" for "tikito.ticket.update" in "tikito" of "org-b"
    Then the scope lists exactly the brands "$brand1, $brand2"

    # 22 to 24. Brand 1 withdrawn from Tikito: denied at once; Brand 2 untouched; the row naming
    # Brand 1 is revoked.
    When brand "$brand1" is withdrawn from "tikito" in organization "org-b"
    Then the request succeeds
    When a gateway asks whether "user-giorgi" may "tikito.ticket.update" on "Brand" "$brand1" in "tikito" of "org-b"
    Then access is denied
    And the reason is "target_unavailable"
    When a gateway asks whether "user-giorgi" may "tikito.ticket.update" on "Brand" "$brand2" in "tikito" of "org-b"
    Then access is allowed
    When a product service resolves the scope of "user-giorgi" for "tikito.ticket.update" in "tikito" of "org-b"
    Then the scope lists exactly the brands "$brand2"

    # 25. Reactivation is conservative: the brand is available again, the revoked row is not back.
    When brand "$brand1" is made available to "tikito" in organization "org-b"
    Then the request succeeds
    When a gateway asks whether "user-giorgi" may "tikito.ticket.update" on "Brand" "$brand1" in "tikito" of "org-b"
    Then access is denied
    And the reason is "target_outside_scope"
    Given the organization administrator of "org-b" is signed in
    When the scope of assignment "$assignment" in "tikito" of "org-b" is read
    Then the assignment has exactly the scopes:
      | Kind  | Value   |
      | Brand | $brand2 |
    When the scope of assignment "$assignment" is set to "Brand" "$brand1" in "tikito" of "org-b"
    Then the request succeeds
    When a gateway asks whether "user-giorgi" may "tikito.ticket.update" on "Brand" "$brand1" in "tikito" of "org-b"
    Then access is allowed

    # Isolation along the way: the brands of org-b are not a reach in org-a, and org-a's
    # administrator cannot touch org-b's Tikito.
    When a gateway asks whether "user-giorgi" may "tikito.ticket.update" on "Brand" "$brand1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    Given the organization administrator of "org-a" is signed in
    When the scope of assignment "$assignment" in "tikito" of "org-b" is read
    Then the request is refused with HTTP 403

    # 26 and 27. The assignment is removed: everything it granted is gone.
    Given the organization administrator of "org-b" is signed in
    When role "$role" is unassigned from group "$group" in "tikito" of "org-b"
    Then the request answers HTTP 204
    When a gateway asks whether "user-giorgi" may "tikito.ticket.update" on "Brand" "$brand1" in "tikito" of "org-b"
    Then access is denied
    And the reason is "no_grant"
    When a product service resolves the scope of "user-giorgi" for "tikito.ticket.update" in "tikito" of "org-b"
    Then the scope is denied
    And the scope reason is "no_grant"
    When the effective access of "user-giorgi" in "tikito" of "org-b" is read
    Then nothing is held

Feature: The brand lifecycle
  A brand belongs to an organization and is owned by the platform tier: created, renamed, switched
  on and off there, and made available to each Scoped RBAC product separately. A product owns
  nothing of the brand but the assignment scope rows that name it.

  A brand is a reach in a product only while the brand is active, the brand is available in that
  product, and the product is enabled for the organization. Switching any of those off denies at
  once. Switching a brand off also revokes the explicit scope rows that named it, in every product
  it was withdrawn from; the AllBrandsOfOrganization wildcard is kept, because it never named the
  brand. Switching the brand back on restores the wildcard reach and nothing that was revoked.

  Scenario: The platform creates a brand, gives it to Tikito, and only then is it a reach
    Given the Platform Administrator is signed in
    When a brand "Nebi Pay" is created in organization "org-a" as "$brand"
    Then the request answers HTTP 201
    And the brand is named "Nebi Pay"
    And the brand is "Active"
    And the brand belongs to organization "org-a"
    And the brand is available in no product
    When the brands of organization "org-a" are listed
    Then the listed brands include "$brand"
    And the listed brands include "brand-a-1"
    And the listed brands do not include "brand-b-1"

    # Tikito sees the brand and sees that it was not given it.
    Given the organization administrator of "org-a" is signed in
    When the available brands of "tikito" in "org-a" are listed
    Then brand "$brand" is listed as not available
    And brand "brand-a-1" is listed as available

    # A reach over it cannot be configured yet.
    Given a custom role "Pay desk" exists in "tikito" of "org-a" with permissions "tikito.ticket.read" as "$role"
    And a group "Pay desk" exists in "tikito" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "tikito" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "tikito" of "org-a"
    When the scope of assignment "$assignment" is set to "Brand" "$brand" in "tikito" of "org-a"
    Then the request is refused with HTTP 400
    And the message mentions "is not available to tikito"

    # The platform gives it to Tikito, and to Tikito only.
    Given the Platform Administrator is signed in
    When brand "$brand" is made available to "tikito" in organization "org-a"
    Then the request succeeds
    When brand "$brand" is read in organization "org-a"
    Then the brand is available in "tikito"
    And the brand is not available in "hr"

    Given the organization administrator of "org-a" is signed in
    When the available brands of "tikito" in "org-a" are listed
    Then brand "$brand" is listed as available
    When the scope of assignment "$assignment" is set to "Brand" "$brand" in "tikito" of "org-a"
    Then the request succeeds
    And the assignment reaches "Brand" "$brand"
    When a gateway asks whether "user-bidzina" may "tikito.ticket.read" on "Brand" "$brand" in "tikito" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"

    # Available in Tikito says nothing about HR, where nobody was granted anything.
    When a gateway asks whether "user-bidzina" may "hr.brand-report.read" on "Brand" "$brand" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_grant"

  Scenario: Disabling a brand denies at once and revokes the explicit rows that named it
    # grp-a-tikito-operators reaches brand-a-1 by name; grp-a-tikito-viewers reaches every brand
    # of the organization. HR's brand reporting names brand-a-1 as well.
    When a gateway asks whether "user-giorgi" may "tikito.ticket.read" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-nino" may "tikito.ticket.read" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-nino" may "hr.brand-report.read" on "Brand" "brand-a-1" in "hr" of "org-a"
    Then access is allowed

    Given the Platform Administrator is signed in
    When brand "brand-a-1" is disabled in organization "org-a"
    Then the request succeeds
    And the brand is "Disabled"

    # Denied everywhere, through every kind of reach, with the reason that names the remedy.
    When a gateway asks whether "user-giorgi" may "tikito.ticket.read" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_unavailable"
    When a gateway asks whether "user-nino" may "tikito.ticket.read" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_unavailable"
    When a gateway asks whether "user-nino" may "hr.brand-report.read" on "Brand" "brand-a-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_unavailable"
    # The other brand is untouched.
    When a gateway asks whether "user-nino" may "tikito.ticket.read" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is allowed

    # The explicit rows were revoked, in Tikito and in HR alike; the wildcard row stays.
    Given the organization administrator of "org-a" is signed in
    When the scope of assignment "assignment-a-tikito-operator" in "tikito" of "org-a" is read
    Then the assignment reaches nothing
    When the scope of assignment "assignment-a-hr-brand-reporting" in "org-a" is read
    Then the assignment reaches nothing
    When the scope of assignment "assignment-a-tikito-viewer" in "tikito" of "org-a" is read
    Then the assignment reaches "AllBrandsOfOrganization" "-"
    # A disabled brand cannot be named again while it is off.
    When the scope of assignment "assignment-a-tikito-operator" is set to "Brand" "brand-a-1" in "tikito" of "org-a"
    Then the request is refused with HTTP 400
    And the message mentions "is not available to tikito"

  Scenario: Re-enabling a brand restores the wildcard reach and none of the revoked rows
    Given the Platform Administrator is signed in
    And brand "brand-a-1" is disabled in organization "org-a"
    When brand "brand-a-1" is enabled in organization "org-a"
    Then the request succeeds
    And the brand is "Active"
    And the brand is available in "tikito, hr"

    # The wildcard reaches it again at once.
    When a gateway asks whether "user-nino" may "tikito.ticket.read" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-tikito-viewer"
    # The explicit reach was revoked when the brand went off, and is not restored behind anybody's back.
    When a gateway asks whether "user-giorgi" may "tikito.ticket.read" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"
    When a gateway asks whether "user-nino" may "hr.brand-report.read" on "Brand" "brand-a-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"

    # An administrator grants it again, deliberately.
    Given the organization administrator of "org-a" is signed in
    When the scope of assignment "assignment-a-tikito-operator" is set to "Brand" "brand-a-1" in "tikito" of "org-a"
    Then the request succeeds
    When a gateway asks whether "user-giorgi" may "tikito.ticket.read" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-tikito-operator"

  Scenario: Withdrawing a brand from one product leaves it available in another
    Given the Platform Administrator is signed in
    When brand "brand-a-1" is withdrawn from "tikito" in organization "org-a"
    Then the request succeeds
    When brand "brand-a-1" is read in organization "org-a"
    Then the brand is "Active"
    And the brand is not available in "tikito"
    And the brand is available in "hr"

    When a gateway asks whether "user-nino" may "tikito.ticket.read" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_unavailable"
    When a gateway asks whether "user-nino" may "hr.brand-report.read" on "Brand" "brand-a-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-hr-brand-reporting"

    # Only Tikito's explicit row was revoked.
    Given the organization administrator of "org-a" is signed in
    When the scope of assignment "assignment-a-tikito-operator" in "tikito" of "org-a" is read
    Then the assignment reaches nothing
    When the scope of assignment "assignment-a-hr-brand-reporting" in "org-a" is read
    Then the assignment reaches "Brand" "brand-a-1"
    When the available brands of "tikito" in "org-a" are listed
    Then brand "brand-a-1" is listed as not available
    And brand "brand-a-2" is listed as available

    # Giving it back restores availability, not the row.
    Given the Platform Administrator is signed in
    When brand "brand-a-1" is made available to "tikito" in organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-nino" may "tikito.ticket.read" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-giorgi" may "tikito.ticket.read" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"

  Scenario: The platform sees availability per product, and a product sees only its own
    Given the Platform Administrator is signed in
    When the brands of "tikito" in organization "org-a" are listed by the platform
    Then the request succeeds
    And exactly the brands "brand-a-1, brand-a-2" are listed
    And every listed brand is available
    When brand "brand-a-2" is withdrawn from "hr" in organization "org-a"
    Then the request succeeds
    When the brands of "hr" in organization "org-a" are listed by the platform
    Then brand "brand-a-1" is listed as available
    And brand "brand-a-2" is listed as not available
    When the brands of "tikito" in organization "org-a" are listed by the platform
    Then brand "brand-a-2" is listed as available
    # The organization view agrees, per product.
    When brand "brand-a-2" is read in organization "org-a"
    Then the brand is available in "tikito"
    And the brand is not available in "hr"

  Scenario: A brand of another organization is never a reach here
    Given the organization administrator of "org-a" is signed in
    When the scope of assignment "assignment-a-tikito-operator" is set to "Brand" "brand-b-1" in "tikito" of "org-a"
    Then the request is refused with HTTP 400
    And the message mentions "does not exist in organization org-a"
    When the scope of assignment "assignment-a-tikito-operator" in "tikito" of "org-a" is read
    Then the assignment reaches "Brand" "brand-a-1"
    # The wildcard of org-b does not cross into org-a's brands either.
    When a gateway asks whether "user-mariam" may "tikito.ticket.read" on "Brand" "brand-a-1" in "tikito" of "org-b"
    Then access is denied
    And the reason is "target_outside_scope"
    When a gateway asks whether "user-mariam" may "tikito.ticket.read" on "Brand" "brand-b-1" in "tikito" of "org-b"
    Then access is allowed

  Scenario: A disabled brand cannot be configured as a reach, and the refused write changes nothing
    Given the Platform Administrator is signed in
    And brand "brand-a-2" is disabled in organization "org-a"
    Given the organization administrator of "org-a" is signed in
    When the scope of assignment "assignment-a-tikito-operator" in "tikito" of "org-a" is set to:
      | Kind  | Value     |
      | Brand | brand-a-1 |
      | Brand | brand-a-2 |
    Then the request is refused with HTTP 400
    And the message mentions "is not available to tikito"
    When the scope of assignment "assignment-a-tikito-operator" in "tikito" of "org-a" is read
    Then the assignment has exactly the scopes:
      | Kind  | Value     |
      | Brand | brand-a-1 |

  Scenario: A product that evaluates no Brand scope cannot be given a brand
    Given the Platform Administrator is signed in
    When brand "brand-a-1" is made available to "crm" in organization "org-a"
    Then the request is refused with HTTP 400
    And the message mentions "evaluates no Brand scope"
    When brand "brand-a-1" is made available to "chat" in organization "org-a"
    Then the request is refused with HTTP 400
    When a brand "Standard only" is created in organization "org-a" for products "crm"
    Then the request is refused with HTTP 400
    And the message mentions "evaluates no Brand scope"
    When brand "brand-a-1" is read in organization "org-a"
    Then the brand is not available in "crm, chat"

  Scenario: A brand cannot be given to a product the organization does not have
    Given the Platform Administrator is signed in
    When product "tikito" is disabled for organization "org-b"
    Then the request succeeds
    When brand "brand-b-1" is made available to "tikito" in organization "org-b"
    Then the request is refused with HTTP 400
    And the message mentions "is not enabled for organization org-b"
    When a brand "Later" is created in organization "org-b" for products "tikito"
    Then the request is refused with HTTP 400
    # And while the product is off, the brand is no reach there, whatever the rows say.
    When a gateway asks whether "user-mariam" may "tikito.ticket.read" on "Brand" "brand-b-1" in "tikito" of "org-b"
    Then access is denied
    And the reason is "product_not_enabled_for_organization"
    # Enabling the product again brings the configured reach back: the rows were never touched.
    When product "tikito" is enabled for organization "org-b"
    Then the request succeeds
    When a gateway asks whether "user-mariam" may "tikito.ticket.read" on "Brand" "brand-b-1" in "tikito" of "org-b"
    Then access is allowed
    And access is granted through assignment "assignment-b-tikito-manager"

  Scenario: Only the platform tier manages brands; a product reads what it may be given
    Given the organization administrator of "org-a" is signed in
    When a brand "Shadow" is created in organization "org-a"
    Then the request is refused with HTTP 403
    When brand "brand-a-1" is disabled in organization "org-a"
    Then the request is refused with HTTP 403
    When brand "brand-a-1" is renamed to "Renamed" in organization "org-a"
    Then the request is refused with HTTP 403
    When brand "brand-a-1" is withdrawn from "tikito" in organization "org-a"
    Then the request is refused with HTTP 403
    When brand "brand-a-1" is made available to "hr" in organization "org-a"
    Then the request is refused with HTTP 403
    When the brands of organization "org-a" are listed
    Then the request is refused with HTTP 403
    When the brands of "tikito" in organization "org-a" are listed by the platform
    Then the request is refused with HTTP 403
    # The product read is theirs: it says what Tikito may be given a reach over, nothing more.
    When the available brands of "tikito" in "org-a" are listed
    Then the request succeeds
    And exactly the brands "brand-a-1, brand-a-2" are listed
    # And an ordinary member reads nothing.
    Given "user-bidzina" is signed in
    When the available brands of "tikito" in "org-a" are listed
    Then the request is refused with HTTP 403
    # Nothing changed.
    When a gateway asks whether "user-giorgi" may "tikito.ticket.read" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is allowed

  Scenario: Brand names are unique within an organization, and a brand can be renamed
    Given the Platform Administrator is signed in
    When a brand "Nebi Pay" is created in organization "org-a" as "$brand"
    Then the request answers HTTP 201
    When a brand "Nebi Pay" is created in organization "org-a"
    Then the request is refused with HTTP 409
    # The same name in another organization is another brand.
    When a brand "Nebi Pay" is created in organization "org-b"
    Then the request answers HTTP 201
    When brand "$brand" is renamed to "Nebi Pay Georgia" in organization "org-a"
    Then the request succeeds
    And the brand is named "Nebi Pay Georgia"
    When brand "$brand" is renamed to "   " in organization "org-a"
    Then the request is refused with HTTP 400
    When brand "$brand" is read in organization "org-a"
    Then the brand is named "Nebi Pay Georgia"

  Scenario: Brands and organizations that do not exist are reported as not found, never as refused
    Given the Platform Administrator is signed in
    When a brand "Nowhere" is created in organization "org-nowhere"
    Then the request is refused with HTTP 404
    When brand "brand-nowhere" is disabled in organization "org-a"
    Then the request is refused with HTTP 404
    # A brand of org-b is not a brand of org-a, whatever the identifier.
    When brand "brand-b-1" is made available to "tikito" in organization "org-a"
    Then the request is refused with HTTP 404
    When brand "brand-a-1" is made available to "nope" in organization "org-a"
    Then the request is refused with HTTP 404

  Scenario: Every brand operation is audited against the platform administrator who made it
    Given the Platform Administrator is signed in
    When a brand "Audited" is created in organization "org-a" for products "tikito" as "$brand"
    Then the request answers HTTP 201
    And the brand is available in "tikito"
    When brand "$brand" is renamed to "Audited brand" in organization "org-a"
    And brand "$brand" is withdrawn from "tikito" in organization "org-a"
    And brand "$brand" is made available to "tikito" in organization "org-a"
    And brand "$brand" is disabled in organization "org-a"
    And brand "$brand" is enabled in organization "org-a"
    And the platform audit is read
    Then the request succeeds
    And the audit records an action "brand.created" by "user-platform"
    And the audit records an action "brand.renamed" by "user-platform"
    And the audit records an action "organization.product.brand.disabled" by "user-platform"
    And the audit records an action "organization.product.brand.enabled" by "user-platform"
    And the audit records an action "brand.disabled" by "user-platform"
    And the audit records an action "brand.enabled" by "user-platform"

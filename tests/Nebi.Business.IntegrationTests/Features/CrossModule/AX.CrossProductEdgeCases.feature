Feature: Cross-product edge cases
  Four products, two of them scoped, share one organization, one membership table, one brand
  table and one engine. These scenarios put two products side by side at the points where one
  change touches both, and pin down what each must and must not see of the other.

  Scenario: A brand is one brand in the platform and a separate reach in every product
    # Nino holds HR brand reporting over brand-a-1 by name and Tikito viewing over every brand.
    When a gateway asks whether "user-nino" may "hr.brand-report.read" on "Brand" "brand-a-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-hr-brand-reporting"
    When a gateway asks whether "user-nino" may "tikito.ticket.read" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-tikito-viewer"
    # An HR key is never answered under Tikito, and a Tikito key never under HR, whatever the brand.
    When a gateway asks whether "user-nino" may "hr.brand-report.read" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "permission_product_mismatch"
    When a gateway asks whether "user-nino" may "tikito.ticket.read" on "Brand" "brand-a-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "permission_product_mismatch"
    # Withdrawing the brand from HR leaves Tikito whole.
    Given the Platform Administrator is signed in
    When brand "brand-a-1" is withdrawn from "hr" in organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-nino" may "hr.brand-report.read" on "Brand" "brand-a-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_unavailable"
    When a gateway asks whether "user-nino" may "tikito.ticket.read" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is allowed
    When a product service resolves the scope of "user-nino" for "tikito.ticket.read" in "tikito" of "org-a"
    Then the scope lists exactly the brands "brand-a-1, brand-a-2"
    When a product service resolves the scope of "user-nino" for "hr.brand-report.read" in "hr" of "org-a"
    Then the scope is denied
    And the scope reason is "no_scope_row"

  Scenario: Disabling one product for the organization touches nothing of the others
    Given the Platform Administrator is signed in
    When product "tikito" is disabled for organization "org-a"
    Then the request succeeds
    Given the organization administrator of "org-a" is signed in
    When the access management context is read
    Then the context lists exactly the products "chat, crm, hr"
    When the groups of "tikito" in "org-a" are listed
    Then the request is refused with HTTP 409
    When the groups of "hr" in "org-a" are listed
    Then the request succeeds
    When the groups of "crm" in "org-a" are listed
    Then the request succeeds
    When the groups of "chat" in "org-a" are listed
    Then the request succeeds
    When a gateway asks whether "user-giorgi" may "tikito.ticket.list" in "tikito" of "org-a"
    Then access is denied
    And the reason is "product_not_enabled_for_organization"
    When a gateway asks whether "user-giorgi" may "hr.profile.read" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-levan" may "chat.message.read" in "chat" of "org-a"
    Then access is allowed
    # The brand is still available to HR while Tikito is off; Tikito's availability row is kept for its return.
    When a gateway asks whether "user-nino" may "hr.brand-report.read" on "Brand" "brand-a-1" in "hr" of "org-a"
    Then access is allowed
    Given the Platform Administrator is signed in
    When product "tikito" is enabled for organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-giorgi" may "tikito.ticket.update" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-tikito-operator"

  Scenario: One membership switched off closes every product at once and deletes nothing
    # Giorgi holds HR viewing and Tikito operating in org-a, and belongs to org-b as well.
    Given "user-giorgi" is signed in to "org-a" for product "tikito"
    When a gateway asks whether "user-giorgi" may "hr.profile.read" in "hr" of "org-a"
    Then access is allowed
    When a product service resolves the scope of "user-giorgi" for "tikito.ticket.list" in "tikito" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the brands "brand-a-1"

    When the membership of "user-giorgi" in "org-a" is disabled
    When a gateway asks whether "user-giorgi" may "hr.employee.list" in "hr" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"
    When a gateway asks whether "user-giorgi" may "tikito.ticket.list" in "tikito" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"
    When a product service resolves the scope of "user-giorgi" for "tikito.ticket.update" in "tikito" of "org-a"
    Then the scope is denied
    And the scope reason is "organization_not_a_member"
    # No new session in org-a; the other organization is untouched.
    When a development token is requested for "user-giorgi" in "org-a" for product "tikito"
    Then the token is refused with reason "organization_not_a_member"
    When a development token is requested for "user-giorgi" in "org-b" for product "tikito"
    Then the request answers HTTP 200

    # The configuration in every product survives, and the administrator can see it.
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-giorgi" in "hr" of "org-a" is read
    Then the configured permissions include "hr.employee.list"
    And no effective permissions are held
    And the reported membership status is "Disabled"
    When the effective access of "user-giorgi" in "tikito" of "org-a" is read
    Then the configured permissions include "tikito.ticket.update"
    And no effective permissions are held
    When the scope of assignment "assignment-a-tikito-operator" in "tikito" of "org-a" is read
    Then the assignment reaches "Brand" "brand-a-1"

    When the membership of "user-giorgi" in "org-a" is reactivated
    When a gateway asks whether "user-giorgi" may "tikito.ticket.update" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-tikito-operator"
    When a gateway asks whether "user-giorgi" may "hr.profile.read" in "hr" of "org-a"
    Then access is allowed

  Scenario: The same name in two products is two roles, two groups and two assignments
    Given the organization administrator of "org-a" is signed in
    And a custom role "Desk" exists in "hr" of "org-a" with permissions "hr.profile.read" as "$hrRole"
    And a custom role "Desk" exists in "tikito" of "org-a" with permissions "tikito.report.read" as "$tikitoRole"
    And a group "Desk" exists in "hr" of "org-a" as "$hrGroup"
    And a group "Desk" exists in "tikito" of "org-a" as "$tikitoGroup"
    And role "$hrRole" is assigned to group "$hrGroup" in "hr" of "org-a" as "$hrAssignment"
    And role "$tikitoRole" is assigned to group "$tikitoGroup" in "tikito" of "org-a" as "$tikitoAssignment"
    And "user-bidzina" is a member of group "$hrGroup" in "hr" of "org-a"
    When a gateway asks whether "user-bidzina" may "hr.profile.read" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "$hrAssignment"
    When a gateway asks whether "user-bidzina" may "tikito.report.read" in "tikito" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    # A role of one product is not visible from the other, so it cannot be assigned there.
    When role "$hrRole" is assigned to group "$tikitoGroup" in "tikito" of "org-a"
    Then the request is refused with HTTP 404
    When role "$tikitoRole" is read in "hr" of "org-a"
    Then the request is refused with HTTP 404
    # And a key of one product cannot be attached to a role of the other.
    When permission "tikito.ticket.list" is attached to role "$hrRole" in "hr" of "org-a"
    Then the request is refused with HTTP 400
    And the message mentions "belongs to product tikito"

  Scenario: A Person reach belongs to HR and a Brand reach to Tikito; neither accepts the other's dimension
    Given the organization administrator of "org-a" is signed in
    And a custom role "Mixed HR" exists in "hr" of "org-a" with permissions "hr.employee.update" as "$hrRole"
    And a group "Mixed HR" exists in "hr" of "org-a" as "$hrGroup"
    And role "$hrRole" is assigned to group "$hrGroup" in "hr" of "org-a" as "$hrAssignment"
    When the scope of assignment "$hrAssignment" is set to "Brand" "brand-a-1" in "org-a"
    Then the request succeeds
    # HR accepts the brand row, because HR has a Brand permission too; it just does not serve
    # a Person permission, and the collection says so as plainly as the decision.
    When "user-bidzina" is added to group "$hrGroup" in "hr" of "org-a"
    Then the request answers HTTP 204
    When a product service resolves the scope of "user-bidzina" for "hr.employee.update" in "hr" of "org-a"
    Then the scope is denied
    And the scope reason is "no_scope_row"
    # Tikito evaluates only the brand and refuses every person kind outright.
    When the scope of assignment "assignment-a-tikito-operator" is set to "Person" "emp-a-finance-1" in "tikito" of "org-a"
    Then the request is refused with HTTP 400
    When the scope of assignment "assignment-a-tikito-operator" is set to "Self" "-" in "tikito" of "org-a"
    Then the request is refused with HTTP 400
    When the scope of assignment "assignment-a-tikito-operator" in "tikito" of "org-a" is read
    Then the assignment reaches "Brand" "brand-a-1"

  Scenario: Platform authority configures every product of every organization and holds no business permission in any
    Given the Platform Administrator is signed in
    And a custom role "Everywhere" exists in "tikito" of "org-b" with permissions "tikito.ticket.read" as "$role"
    And a group "Everywhere" exists in "tikito" of "org-b" as "$group"
    And role "$role" is assigned to group "$group" in "tikito" of "org-b" as "$assignment"
    And "user-mariam" is a member of group "$group" in "tikito" of "org-b"
    When the scope of assignment "$assignment" is set to "Brand" "brand-b-1" in "tikito" of "org-b"
    Then the request succeeds
    When a gateway asks whether "user-mariam" may "tikito.ticket.read" on "Brand" "brand-b-1" in "tikito" of "org-b"
    Then access is allowed
    And the assignments considered were "assignment-b-tikito-manager, $assignment"
    When a gateway asks whether "user-platform" may "tikito.ticket.read" on "Brand" "brand-b-1" in "tikito" of "org-b"
    Then access is denied
    And the reason is "organization_not_a_member"
    When a gateway asks whether "user-platform" may "hr.employee.list" in "hr" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"

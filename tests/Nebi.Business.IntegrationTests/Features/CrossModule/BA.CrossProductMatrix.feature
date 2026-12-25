Feature: Cross-product matrix for one user
  One member of org-a holds something in all four products at once: HR Manager over the Finance
  unit, Tikito Operator over two brands, a Chat sender and a CRM reader. Every mutation below is
  made in one place and all four products are re-verified afterwards, through the real HTTP
  decision, the real collection resolution and the real administrative read. A change inside one
  product must move exactly that product; a change above the products must move all four.

  Background:
    Given the organization administrator of "org-a" is signed in
    # HR: list, read and update over the Finance unit.
    And a custom role "Matrix HR Manager" exists in "hr" of "org-a" with permissions "hr.employee.list, hr.employee.read, hr.employee.update" as "$hrRole"
    And a group "Matrix HR" exists in "hr" of "org-a" as "$hrGroup"
    And role "$hrRole" is assigned to group "$hrGroup" in "hr" of "org-a" as "$hrAssignment"
    And the scope of assignment "$hrAssignment" is "DirectoryGroup" "dg-a-finance" in "hr" of "org-a"
    And "user-bidzina" is a member of group "$hrGroup" in "hr" of "org-a"
    # Tikito: list, read and update over Brand 1 and Brand 2.
    And a custom role "Matrix Operator" exists in "tikito" of "org-a" with permissions "tikito.ticket.list, tikito.ticket.read, tikito.ticket.update" as "$tikitoRole"
    And a group "Matrix Tikito" exists in "tikito" of "org-a" as "$tikitoGroup"
    And role "$tikitoRole" is assigned to group "$tikitoGroup" in "tikito" of "org-a" as "$tikitoAssignment"
    And the scope of assignment "$tikitoAssignment" in "tikito" of "org-a" is:
      | Kind  | Value     |
      | Brand | brand-a-1 |
      | Brand | brand-a-2 |
    And "user-bidzina" is a member of group "$tikitoGroup" in "tikito" of "org-a"
    # Chat: sending only.
    And a custom role "Matrix Sender" exists in "chat" of "org-a" with permissions "chat.message.send" as "$chatRole"
    And a group "Matrix Chat" exists in "chat" of "org-a" as "$chatGroup"
    And role "$chatRole" is assigned to group "$chatGroup" in "chat" of "org-a" as "$chatAssignment"
    And "user-bidzina" is a member of group "$chatGroup" in "chat" of "org-a"
    # CRM: read-only.
    And a custom role "Matrix Reader" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$crmRole"
    And a group "Matrix CRM" exists in "crm" of "org-a" as "$crmGroup"
    And role "$crmRole" is assigned to group "$crmGroup" in "crm" of "org-a" as "$crmAssignment"
    And "user-bidzina" is a member of group "$crmGroup" in "crm" of "org-a"

  Scenario: The baseline holds exactly what was configured in each product and nothing across them
    # HR, per person and as a collection.
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "$hrAssignment"
    When a gateway asks whether "user-bidzina" may "hr.employee.read" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a product service resolves the scope of "user-bidzina" for "hr.employee.list" in "hr" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the directory groups "dg-a-finance"
    # Tikito, per brand and as a collection.
    When a gateway asks whether "user-bidzina" may "tikito.ticket.update" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is allowed
    And access is granted through assignment "$tikitoAssignment"
    When a gateway asks whether "user-bidzina" may "tikito.ticket.update" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "tikito.ticket.update" on "Brand" "brand-b-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a product service resolves the scope of "user-bidzina" for "tikito.ticket.list" in "tikito" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the brands "brand-a-1, brand-a-2"
    # Chat and CRM: held or not.
    When a gateway asks whether "user-bidzina" may "chat.message.send" in "chat" of "org-a"
    Then access is allowed
    And access is granted through assignment "$chatAssignment"
    When a gateway asks whether "user-bidzina" may "chat.message.read" in "chat" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "$crmAssignment"
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    # A key of one product is never answered under another, in any pairing.
    When a gateway asks whether "user-bidzina" may "hr.employee.list" in "tikito" of "org-a"
    Then access is denied
    And the reason is "permission_product_mismatch"
    When a gateway asks whether "user-bidzina" may "tikito.ticket.read" in "chat" of "org-a"
    Then access is denied
    And the reason is "permission_product_mismatch"
    When a gateway asks whether "user-bidzina" may "chat.message.send" in "crm" of "org-a"
    Then access is denied
    And the reason is "permission_product_mismatch"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "hr" of "org-a"
    Then access is denied
    And the reason is "permission_product_mismatch"
    # The administrative read agrees, product by product.
    When the effective access of "user-bidzina" in "hr" of "org-a" is read
    Then the effective permissions are "hr.employee.list, hr.employee.read, hr.employee.update"
    And the effective access reports 1 assignment
    When the effective access of "user-bidzina" in "tikito" of "org-a" is read
    Then the effective permissions are "tikito.ticket.list, tikito.ticket.read, tikito.ticket.update"
    When the effective access of "user-bidzina" in "chat" of "org-a" is read
    Then the effective permissions are "chat.message.send"
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the effective permissions are "crm.customer.read"

  Scenario: Six mutations, each re-verifying all four products
    # 1. The membership is switched off: all four close for the same reason; nothing is deleted.
    When the membership of "user-bidzina" in "org-a" is disabled
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"
    When a gateway asks whether "user-bidzina" may "tikito.ticket.update" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"
    When a gateway asks whether "user-bidzina" may "chat.message.send" in "chat" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"
    When a product service resolves the scope of "user-bidzina" for "hr.employee.list" in "hr" of "org-a"
    Then the scope is denied
    And the scope reason is "organization_not_a_member"
    When a product service resolves the scope of "user-bidzina" for "tikito.ticket.list" in "tikito" of "org-a"
    Then the scope is denied
    And the scope reason is "organization_not_a_member"
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-bidzina" in "hr" of "org-a" is read
    Then the configured permissions are "hr.employee.list, hr.employee.read, hr.employee.update"
    And no effective permissions are held
    And the effective access reason is "organization_not_a_member"
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the configured permissions are "crm.customer.read"
    And no effective permissions are held

    # 2. Switched back on: the baseline, untouched, in all four.
    When the membership of "user-bidzina" in "org-a" is reactivated
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "tikito.ticket.update" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "chat.message.send" in "chat" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    When a product service resolves the scope of "user-bidzina" for "tikito.ticket.list" in "tikito" of "org-a"
    Then the scope lists exactly the brands "brand-a-1, brand-a-2"

    # 3. The HR reach is narrowed to one named person: HR moves, the other three do not.
    Given the organization administrator of "org-a" is signed in
    When the scope of assignment "$hrAssignment" is set to "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then the request succeeds
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.employee.read" on "Person" "emp-a-finance-2" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a product service resolves the scope of "user-bidzina" for "hr.employee.list" in "hr" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the persons "emp-a-finance-1"
    And the scope lists no directory groups
    When a gateway asks whether "user-bidzina" may "tikito.ticket.update" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "chat.message.send" in "chat" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed

    # 4. The platform disables Brand 1: Tikito loses that brand and keeps Brand 2; HR, Chat and CRM stand.
    Given the Platform Administrator is signed in
    When brand "brand-a-1" is disabled in organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-bidzina" may "tikito.ticket.update" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_unavailable"
    When a gateway asks whether "user-bidzina" may "tikito.ticket.update" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is allowed
    When a product service resolves the scope of "user-bidzina" for "tikito.ticket.list" in "tikito" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the brands "brand-a-2"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "chat.message.send" in "chat" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-bidzina" in "tikito" of "org-a" is read
    Then the effective permissions are "tikito.ticket.list, tikito.ticket.read, tikito.ticket.update"

    # 5. The Chat permission is removed from its role: Chat is held no more; the assignment stays.
    When permission "chat.message.send" is removed from role "$chatRole" in "chat" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "chat.message.send" in "chat" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When the effective access of "user-bidzina" in "chat" of "org-a" is read
    Then no configured permissions are held
    And no effective permissions are held
    And the effective access reports 1 assignment
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "tikito.ticket.update" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed

    # 6. CRM is disabled for the organization: CRM answers with the activation; the rest stands.
    Given the Platform Administrator is signed in
    When product "crm" is disabled for organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "product_not_enabled_for_organization"
    When a product service resolves the scope of "user-bidzina" for "crm.customer.read" in "crm" of "org-a"
    Then the scope is denied
    And the scope reason is "product_not_enabled_for_organization"
    When a development token is requested for "user-bidzina" in "org-a" for product "crm"
    Then the token is refused with reason "product_not_enabled_for_organization"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "tikito.ticket.update" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "chat.message.send" in "chat" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    # The platform tier reads what CRM will give back when it returns.
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the configured permissions are "crm.customer.read"
    And no effective permissions are held
    And the effective access reason is "product_not_enabled_for_organization"

    # Undone in reverse order: back to the state after mutation 3, in every product.
    When product "crm" is enabled for organization "org-a"
    Then the request succeeds
    When brand "brand-a-1" is enabled in organization "org-a"
    Then the request succeeds
    Given the organization administrator of "org-a" is signed in
    When permission "chat.message.send" is attached to role "$chatRole" in "chat" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "chat.message.send" in "chat" of "org-a"
    Then access is allowed
    # The platform's re-enabling of a brand is conservative: the row that named it was revoked
    # when it was disabled, so Brand 2 alone remains in reach until an administrator names it again.
    When a product service resolves the scope of "user-bidzina" for "tikito.ticket.list" in "tikito" of "org-a"
    Then the scope lists exactly the brands "brand-a-2"
    When a product service resolves the scope of "user-bidzina" for "hr.employee.list" in "hr" of "org-a"
    Then the scope lists exactly the persons "emp-a-finance-1"

  Scenario: Removing the user from one product's group revokes that product only
    Given the organization administrator of "org-a" is signed in
    When "user-bidzina" is removed from group "$tikitoGroup" in "tikito" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "tikito.ticket.update" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When a product service resolves the scope of "user-bidzina" for "tikito.ticket.list" in "tikito" of "org-a"
    Then the scope is denied
    And the scope reason is "no_grant"
    When the effective access of "user-bidzina" in "tikito" of "org-a" is read
    Then nothing is held
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "chat.message.send" in "chat" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed

  Scenario: One business session per product, and none of them administers anything
    When a development token is requested for "user-bidzina" in "org-a" for product "hr"
    Then the request answers HTTP 200
    And the token names product "hr"
    And the token carries no roles and no permissions
    When a development token is requested for "user-bidzina" in "org-a" for product "tikito"
    Then the request answers HTTP 200
    And the token names product "tikito"
    When a development token is requested for "user-bidzina" in "org-a" for product "chat"
    Then the request answers HTTP 200
    And the token names product "chat"
    When a development token is requested for "user-bidzina" in "org-a" for product "crm"
    Then the request answers HTTP 200
    And the token names product "crm"
    Given "user-bidzina" is signed in to "org-a" for product "hr"
    When the groups of "hr" in "org-a" are listed
    Then the request is refused with HTTP 403
    When the groups of "tikito" in "org-a" are listed
    Then the request is refused with HTTP 403
    When the access management context is read
    Then the request is refused with HTTP 403

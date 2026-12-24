Feature: Organization products
  A product authorizes nobody unless it is globally active AND enabled for the organization.

  Disabling a product for an organization denies immediately and deletes nothing, so re-enabling
  restores exactly the access that was configured rather than an empty product.

  Scenario: Authorization requires the product to be enabled for the organization
    # Chat is enabled for org-a and not for org-b. Nothing else distinguishes the two requests.
    When a gateway asks whether "user-levan" may "chat.message.send" in "chat" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-dato" may "chat.message.send" in "chat" of "org-b"
    Then access is denied
    And the reason is "product_not_enabled_for_organization"

  Scenario: Disabling a product denies access immediately
    Given the Platform Administrator is signed in
    When a gateway asks whether "user-nino" may "crm.customer.list" in "crm" of "org-a"
    Then access is allowed
    When product "crm" is disabled for organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-nino" may "crm.customer.list" in "crm" of "org-a"
    Then access is denied
    And the reason is "product_not_enabled_for_organization"

  Scenario: Disabling a product preserves the configuration beneath it
    Given the Platform Administrator is signed in
    When product "crm" is disabled for organization "org-a"
    And role "role-a-crm-operator" is read in "crm" of "org-a"
    Then the request succeeds
    And the role carries permissions "crm.customer.list, crm.customer.read"

  Scenario: Re-enabling a product restores the previously configured access
    Given the organization administrator of "org-a" is signed in
    And permission "crm.customer.create" is attached to role "role-a-crm-operator" in "crm" of "org-a"
    When a gateway asks whether "user-nino" may "crm.customer.create" in "crm" of "org-a"
    Then access is allowed
    Given the Platform Administrator is signed in
    When product "crm" is disabled for organization "org-a"
    And a gateway asks whether "user-nino" may "crm.customer.create" in "crm" of "org-a"
    Then access is denied
    And the reason is "product_not_enabled_for_organization"
    When product "crm" is enabled for organization "org-a"
    And a gateway asks whether "user-nino" may "crm.customer.create" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-crm-operator"

  Scenario: A globally disabled product is denied however the organization is configured
    # legacy is Disabled platform-wide, so no organization row can rescue it.
    When a gateway asks whether "user-nino" may "legacy.report.read" in "legacy" of "org-a"
    Then access is denied
    And the reason is "product_inactive"

  Scenario: Global product status and organization activation are respected independently
    Given the Platform Administrator is signed in
    When the products of organization "org-a" are listed
    Then organization "org-a" has the products:
      | product | available |
      | hr      | true      |
      | crm     | true      |
      | chat    | true      |
      | legacy  | false     |

  Scenario: An organization administrator cannot configure a product their organization lacks
    Given the organization administrator of "org-b" is signed in
    When a group "Chat for org-b" is created in "chat" of "org-b"
    Then the request is refused with HTTP 409
    And the message mentions "not enabled for organization"

  Scenario: A disabled organization denies every decision in it
    Given the Platform Administrator is signed in
    When organization "org-a" is deactivated
    Then the request succeeds
    When a gateway asks whether "user-nino" may "crm.customer.list" in "crm" of "org-a"
    Then access is denied
    And the reason is "organization_disabled"
    When organization "org-a" is activated
    And a gateway asks whether "user-nino" may "crm.customer.list" in "crm" of "org-a"
    Then access is allowed

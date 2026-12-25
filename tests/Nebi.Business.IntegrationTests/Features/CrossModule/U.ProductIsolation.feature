Feature: Product isolation
  A permission key belongs to the product that declares it. Groups, roles and assignments belong
  to one product too, and nothing crosses between them.

  Enabling or disabling one product therefore changes nothing about another, and restoring a
  product restores the configuration that was there before — scope included.

  Scenario: One user, two products, two different effective permission sets
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-nino" in "hr" of "org-a" is read
    Then the effective permissions are "hr.profile.read, hr.employee.list, hr.employee.read, hr.employee.update, hr.vacation.approve, hr.report.read, hr.brand-report.read"
    When the effective access of "user-nino" in "crm" of "org-a" is read
    Then the effective permissions are "crm.customer.list, crm.customer.read"

  Scenario: The same group name in two products is two different groups
    Given the organization administrator of "org-a" is signed in
    And a group "Shared Desk" exists in "hr" of "org-a" as "$hrGroup"
    And a group "Shared Desk" exists in "crm" of "org-a" as "$crmGroup"
    When the groups of "hr" in "org-a" are listed
    Then the listed groups include "$hrGroup"
    And the listed groups do not include "$crmGroup"
    When group "$crmGroup" is read in "hr" of "org-a"
    Then the request is refused with HTTP 404

  Scenario: The same role name in two products is two different roles
    Given the organization administrator of "org-a" is signed in
    And a custom role "Shared Desk" exists in "hr" of "org-a" with permissions "hr.employee.list" as "$hrRole"
    And a custom role "Shared Desk" exists in "crm" of "org-a" with permissions "crm.customer.list" as "$crmRole"
    When role "$hrRole" is read in "hr" of "org-a"
    Then the role carries permissions "hr.employee.list"
    When role "$crmRole" is read in "crm" of "org-a"
    Then the role carries permissions "crm.customer.list"
    When role "$crmRole" is read in "hr" of "org-a"
    Then the request is refused with HTTP 404

  Scenario Outline: A permission of one product cannot be attached to a role of another
    Given the organization administrator of "org-a" is signed in
    And a custom role "Desk" exists in "<product>" of "org-a" with permissions "<own>" as "$role"
    When permission "<foreign>" is attached to role "$role" in "<product>" of "org-a"
    Then the request is refused with HTTP 400
    And the message mentions "belongs to product"
    When role "$role" is read in "<product>" of "org-a"
    Then the role carries permissions "<own>"

    Examples:
      | product | own              | foreign           |
      | hr      | hr.employee.list | crm.customer.read |
      | crm     | crm.customer.read | hr.employee.list |
      | chat    | chat.message.read | crm.customer.read |

  Scenario: A role cannot be assigned to a group of another product
    Given the organization administrator of "org-a" is signed in
    And a custom role "HR Desk" exists in "hr" of "org-a" with permissions "hr.employee.list" as "$hrRole"
    And a group "CRM Desk" exists in "crm" of "org-a" as "$crmGroup"
    When role "$hrRole" is assigned to group "$crmGroup" in "crm" of "org-a"
    Then the request is refused with HTTP 404
    When group "$crmGroup" is read in "crm" of "org-a"
    Then the group holds no roles

  Scenario: Scope cannot be configured in a product that evaluates none
    Given the organization administrator of "org-a" is signed in
    And a custom role "CRM Desk" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$role"
    And a group "CRM Desk" exists in "crm" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    When the scope of assignment "$assignment" is set to "Person" "emp-a-finance-1" in "crm" of "org-a"
    # CRM is Standard RBAC and exposes no scope surface at all: the route does not exist, so the
    # refusal is a 404 from routing rather than a 400 from a handler. Nothing in CRM can be given a reach.
    Then the request is refused with HTTP 404

  Scenario: Disabling one product leaves the others alone
    Given the Platform Administrator is signed in
    When product "crm" is disabled for organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-nino" may "crm.customer.list" in "crm" of "org-a"
    Then access is denied
    And the reason is "product_not_enabled_for_organization"
    When a gateway asks whether "user-nino" may "hr.profile.read" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-levan" may "chat.message.send" in "chat" of "org-a"
    Then access is allowed

  Scenario: Disabling HR leaves CRM alone, and restoring HR restores its scope configuration
    Given the Platform Administrator is signed in
    When a gateway asks whether "user-nino" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-hr-manager"
    When product "hr" is disabled for organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-nino" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "product_not_enabled_for_organization"
    When a gateway asks whether "user-nino" may "crm.customer.list" in "crm" of "org-a"
    Then access is allowed
    # Restoring brings back the assignment and the reach configured on it, not an empty product.
    When product "hr" is enabled for organization "org-a"
    Then the request succeeds
    When the scope of assignment "assignment-a-hr-manager" in "org-a" is read
    Then the assignment has exactly the scopes:
      | Kind           | Value        |
      | DirectoryGroup | dg-a-finance |
    When a gateway asks whether "user-nino" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-hr-manager"
    When a gateway asks whether "user-nino" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: A product the organization never had grants nothing, however complete the chain elsewhere
    When a gateway asks whether "user-dato" may "chat.message.send" in "chat" of "org-b"
    Then access is denied
    And the reason is "product_not_enabled_for_organization"

  Scenario: Activating a product for an organization grants nobody anything on its own
    # Enabling chat for org-b provisions that organization its Default Roles. Nobody is in any
    # group of it, so nobody holds anything until somebody is put in one.
    Given the Platform Administrator is signed in
    When product "chat" is enabled for organization "org-b"
    Then the request succeeds
    When a gateway asks whether "user-mariam" may "chat.message.send" in "chat" of "org-b"
    Then access is denied
    And the reason is "no_grant"
    And no assignment is reported
    When the effective access of "user-mariam" in "chat" of "org-b" is read
    Then nothing is held
    When the roles of "chat" in "org-b" are listed
    Then a Default role provisioned from template "tmpl-chat-participant" is listed
    # Membership is what finally grants it.
    When a group "Chat desk" is created in "chat" of "org-b"
    And role "the provisioned tmpl-chat-participant" is assigned to group "the group" in "chat" of "org-b" as "$assignment"
    And "user-mariam" is added to group "the group" in "chat" of "org-b"
    And a gateway asks whether "user-mariam" may "chat.message.send" in "chat" of "org-b"
    Then access is allowed
    And access is granted through assignment "$assignment"

  Scenario: The permission catalog of a product contains only that product's keys
    Given the organization administrator of "org-a" is signed in
    When the permission catalog of "hr" in "org-a" is listed
    Then the request succeeds
    And every catalog entry belongs to product "hr"
    And the permission catalog contains "hr.employee.update" with dimension "Person"
    And the permission catalog contains "hr.brand-report.read" with dimension "Brand"
    And the permission catalog contains "hr.employee.list" with dimension "Person"
    And the permission catalog contains "hr.profile.read" with dimension "None"
    And the permission catalog does not contain "crm.customer.read"
    When the permission catalog of "crm" in "org-a" is listed
    Then every catalog entry belongs to product "crm"
    And the permission catalog contains "crm.customer.read" with dimension "None"
    And the permission catalog does not contain "hr.employee.update"

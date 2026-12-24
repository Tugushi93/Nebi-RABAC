Feature: The role lifecycle
  Roles are created, customised, renamed and deleted by the organization that owns them — and
  every one of those changes is read back here, because a write that answers 2xx and stores
  something else is the failure this suite exists to catch.

  A rejected change must leave the role exactly as it was.

  Background:
    Given the organization administrator of "org-a" is signed in

  Scenario: A Custom Role is created empty and stays empty until something is attached
    When a custom role "Desk" is created in "crm" of "org-a" as "$role"
    Then the request answers HTTP 201
    And the role is a "Custom" role
    And the role carries no permissions
    When role "$role" is read in "crm" of "org-a"
    Then the request succeeds
    And the role carries no permissions
    And the role belongs to organization "org-a"
    When the roles of "crm" in "org-a" are listed
    Then the listed roles include "$role"

  Scenario: A Custom Role created with permissions carries exactly those
    When a custom role "Desk" is created in "crm" of "org-a" with permissions "crm.customer.read, crm.customer.list"
    Then the request answers HTTP 201
    When role "the role" is read in "crm" of "org-a"
    Then the role carries permissions "crm.customer.read, crm.customer.list"

  Scenario: Renaming a role is visible on the next read
    Given a custom role "Desk" exists in "crm" of "org-a" as "$role"
    When role "$role" is renamed to "Front Desk" in "crm" of "org-a"
    Then the request succeeds
    When role "$role" is read in "crm" of "org-a"
    Then the request succeeds
    And the role is named "Front Desk"
    And the role is a "Custom" role
    And the role belongs to organization "org-a"

  Scenario: Renaming a Default Role keeps it a Default Role of its template
    When role "role-a-crm-operator" is renamed to "Customer Desk" in "crm" of "org-a"
    Then the request succeeds
    When role "role-a-crm-operator" is read in "crm" of "org-a"
    Then the role is named "Customer Desk"
    And the role is a "Default" role
    And the role was provisioned from template "tmpl-crm-operator"
    And the role carries permissions "crm.customer.list, crm.customer.read"

  Scenario: A rejected permission change leaves the role exactly as it was
    Given a custom role "Desk" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$role"
    When permission "hr.employee.list" is attached to role "$role" in "crm" of "org-a"
    Then the request is refused with HTTP 400
    When role "$role" is read in "crm" of "org-a"
    Then the role carries permissions "crm.customer.read"
    When permission "crm.customer.teleport" is attached to role "$role" in "crm" of "org-a"
    Then the request is refused with HTTP 404
    When role "$role" is read in "crm" of "org-a"
    Then the role carries permissions "crm.customer.read"
    When permission "crm.customer.update" is removed from role "$role" in "crm" of "org-a"
    Then the request is refused with HTTP 404
    When role "$role" is read in "crm" of "org-a"
    Then the role carries permissions "crm.customer.read"

  Scenario: A role still assigned cannot be deleted, and survives the attempt
    Given a custom role "Desk" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$role"
    And a group "Desk" exists in "crm" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "crm" of "org-a"
    When role "$role" is deleted in "crm" of "org-a"
    Then the request is refused with HTTP 409
    And the message mentions "still assigned to"
    When role "$role" is read in "crm" of "org-a"
    Then the request succeeds
    And the role carries permissions "crm.customer.read"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    # Once nothing holds it, the deletion goes through and the access goes with it.
    When role "$role" is unassigned from group "$group" in "crm" of "org-a"
    And role "$role" is deleted in "crm" of "org-a"
    Then the request answers HTTP 204
    When role "$role" is read in "crm" of "org-a"
    Then the request is refused with HTTP 404
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"

  Scenario: A Default Role cannot be deleted, and survives the attempt
    When role "role-a-crm-operator" is deleted in "crm" of "org-a"
    Then the request is refused with HTTP 409
    When role "role-a-crm-operator" is read in "crm" of "org-a"
    Then the request succeeds
    And the role carries permissions "crm.customer.list, crm.customer.read"
    When a gateway asks whether "user-nino" may "crm.customer.list" in "crm" of "org-a"
    Then access is allowed

  Scenario: Permissions can be attached and removed repeatedly, and the role follows each change
    Given a custom role "Desk" exists in "crm" of "org-a" as "$role"
    And a group "Desk" exists in "crm" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "crm" of "org-a"
    When permission "crm.customer.read" is attached to role "$role" in "crm" of "org-a"
    And role "$role" is read in "crm" of "org-a"
    Then the role carries permissions "crm.customer.read"
    When permission "crm.customer.update" is attached to role "$role" in "crm" of "org-a"
    And role "$role" is read in "crm" of "org-a"
    Then the role carries permissions "crm.customer.read, crm.customer.update"
    When permission "crm.customer.read" is removed from role "$role" in "crm" of "org-a"
    And role "$role" is read in "crm" of "org-a"
    Then the role carries permissions "crm.customer.update"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is allowed

  Scenario: Every permission a role carries comes from the product's own catalog
    # The catalog is the list of keys a product checks. A role may carry these and nothing else.
    Given a custom role "Desk" exists in "crm" of "org-a" with permissions "crm.customer.read, crm.customer.update" as "$role"
    When the permission catalog of "crm" in "org-a" is listed
    Then the permission catalog contains "crm.customer.read" with dimension "None"
    And the permission catalog contains "crm.customer.update" with dimension "None"
    When role "$role" is read in "crm" of "org-a"
    Then every permission of the role is in the catalog of "crm" in "org-a"

  Scenario: A Default Role provisioned for a new organization matches its template
    Given the Platform Administrator is signed in
    When an organization named "Nebi Delta" is created
    And product "hr" is enabled for organization "the organization"
    And the roles of "hr" in "the organization" are listed
    Then a Default role provisioned from template "tmpl-hr-manager" is listed
    And a Default role provisioned from template "tmpl-hr-viewer" is listed
    And a Default role provisioned from template "tmpl-hr-brand-reporting" is listed
    And exactly 3 Default roles are listed
    When role "the provisioned tmpl-hr-viewer" is read in "hr" of "the organization"
    Then the role carries permissions "hr.profile.read, hr.employee.list, hr.employee.read"
    And the role belongs to organization "the organization"

Feature: Default roles
  Enabling a product for an organization provisions that organization its own copy of the
  product Default Role templates.

  The copies are ordinary roles the organization owns and may customise. A template is
  configuration, never an authorization role: no group can reference one and the engine never
  reads one.

  Background:
    Given the Platform Administrator is signed in

  Scenario: Enabling a product provisions organization-specific Default Roles
    When an organization named "Nebi Delta" is created
    And product "crm" is enabled for organization "the organization"
    Then the request succeeds
    When the roles of "crm" in "the organization" are listed
    Then the request succeeds
    And a Default role provisioned from template "tmpl-crm-administrator" is listed
    And a Default role provisioned from template "tmpl-crm-operator" is listed
    And every listed role belongs to organization "the organization"

  Scenario: Default Roles carry the predefined permissions of their template
    When an organization named "Nebi Delta" is created
    And product "crm" is enabled for organization "the organization"
    And the roles of "crm" in "the organization" are listed
    Then a Default role provisioned from template "tmpl-crm-operator" is listed
    When role "the provisioned tmpl-crm-operator" is read in "crm" of "the organization"
    Then the role carries permissions "crm.customer.list, crm.customer.read"
    And the role is a "Default" role
    And the role was provisioned from template "tmpl-crm-operator"

  Scenario: Repeated activation does not duplicate the Default Roles
    When an organization named "Nebi Delta" is created
    And product "crm" is enabled for organization "the organization"
    And product "crm" is enabled for organization "the organization"
    Then the request succeeds
    When the roles of "crm" in "the organization" are listed
    Then exactly 2 Default roles are listed

  Scenario: Re-enabling a product does not reset a customised Default Role
    Given the organization administrator of "org-a" is signed in
    And permission "crm.customer.create" is attached to role "role-a-crm-operator" in "crm" of "org-a"
    Given the Platform Administrator is signed in
    When product "crm" is disabled for organization "org-a"
    And product "crm" is enabled for organization "org-a"
    And role "role-a-crm-operator" is read in "crm" of "org-a"
    Then the role carries permissions "crm.customer.list, crm.customer.read, crm.customer.create"

  Scenario: An Organization Administrator can customise their own Default Role
    Given the organization administrator of "org-a" is signed in
    When permission "crm.customer.create" is attached to role "role-a-crm-operator" in "crm" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-nino" may "crm.customer.create" in "crm" of "org-a"
    Then access is allowed

  Scenario: Customising a Default Role in one organization does not affect another
    # Both organizations hold a CRM Administrator. They are different rows, and this is the
    # regression that the shared-role vulnerability produced before roles became organization-owned.
    Given the organization administrator of "org-a" is signed in
    When permission "crm.customer.create" is removed from role "role-a-crm-administrator" in "crm" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-dato" may "crm.customer.create" in "crm" of "org-b"
    Then access is allowed
    And access is granted through assignment "assignment-b-crm-admin"
    When a gateway asks whether "user-dato" may "crm.customer.create" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"

  Scenario: Changing a template does not modify existing organization role copies
    # A template edit decides what the NEXT organization receives. Propagating would reach across
    # every tenant at once, which is the behaviour organization-owned roles exist to prevent.
    When the Default Role template "tmpl-crm-operator" is given permissions "crm.customer.list"
    Then the request succeeds
    When role "role-a-crm-operator" is read in "crm" of "org-a"
    Then the role carries permissions "crm.customer.list, crm.customer.read"

  Scenario: A changed template is what a newly enabled organization receives
    When the Default Role template "tmpl-crm-operator" is given permissions "crm.customer.list"
    And an organization named "Nebi Delta" is created
    And product "crm" is enabled for organization "the organization"
    And the roles of "crm" in "the organization" are listed
    Then a Default role provisioned from template "tmpl-crm-operator" is listed
    When role "the provisioned tmpl-crm-operator" is read in "crm" of "the organization"
    Then the role carries permissions "crm.customer.list"

  Scenario: A Default Role cannot be deleted
    Given the organization administrator of "org-a" is signed in
    When role "role-a-crm-operator" is deleted in "crm" of "org-a"
    Then the request is refused with HTTP 409
    And the message mentions "Default role provisioned from template"

  Scenario: A template is not addressable as a role
    Given the organization administrator of "org-a" is signed in
    When role "tmpl-crm-operator" is read in "crm" of "org-a"
    Then the request is refused with HTTP 404

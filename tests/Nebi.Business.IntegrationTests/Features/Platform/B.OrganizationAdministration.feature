Feature: Organization administration
  An Organization Administrator manages every product enabled for their own organization — and
  nothing outside it.

  There is no per-product delegation: one administrator covers HR, CRM and Chat alike. What they
  cannot do is cross into another organization, enable a product, or touch the administrative
  permissions themselves, which only the platform tier grants and revokes.

  Scenario: An Organization Administrator reads the configuration of every enabled product
    # Reach, not authority: this says the administrative surface of each enabled product answers
    # them. What they may actually do with it is proved by performing the writes, in
    # AL.AdministratorLifecycle.
    Given the organization administrator of "org-a" is signed in
    When the roles of "hr" in "org-a" are listed
    Then the request succeeds
    When the roles of "crm" in "org-a" are listed
    Then the request succeeds
    When the groups of "chat" in "org-a" are listed
    Then the request succeeds

  Scenario Outline: An Organization Administrator cannot manage another organization
    Given the organization administrator of "org-a" is signed in
    When a group "Intruder" is created in "<product>" of "org-b"
    Then the request is refused with HTTP 403
    And the error code is "forbidden"
    And the message mentions "organization org-b"

    Examples:
      | product |
      | hr      |
      | crm     |

  Scenario: An Organization Administrator cannot enable a product for their own organization
    Given the organization administrator of "org-a" is signed in
    When product "legacy" is enabled for organization "org-a"
    Then the request is refused with HTTP 403
    And the message mentions "platform administrative authority"

  Scenario: An Organization Administrator cannot appoint another administrator
    Given the organization administrator of "org-a" is signed in
    When "user-bidzina" is appointed administrator of organization "org-a"
    Then the request is refused with HTTP 403
    # And nothing happened: the appointment list is what it was.
    Given the Platform Administrator is signed in
    When the administrators of organization "org-a" are listed
    Then the administrators of the organization do not include "user-bidzina"
    And the administrators of the organization include "user-keti"
    When a gateway asks whether "user-bidzina" may "access.group.manage" in "access" of "org-a"
    Then access is denied
    And the reason is "no_grant"

  Scenario: An Organization Administrator cannot grant an administrative key through a product role
    # The administrative permissions belong to the internal access product, which has no
    # management surface: nobody configures it through group and role operations. An attempt to
    # attach one of its keys to a role of a business product is refused as a key of another
    # product, the role is unchanged, and the engine never sees a grant.
    Given the organization administrator of "org-a" is signed in
    And a custom role "Shadow" exists in "crm" of "org-a" as "$role"
    When permission "access.group.manage" is attached to role "$role" in "crm" of "org-a"
    Then the request is refused with HTTP 400
    And the message mentions "belongs to product access"
    When role "$role" is read in "crm" of "org-a"
    Then the role carries no permissions
    When a gateway asks whether "user-keti" may "access.group.manage" in "crm" of "org-a"
    Then access is denied
    And the reason is "permission_product_mismatch"

  Scenario: An Organization Administrator cannot modify a global Default Role template
    Given the organization administrator of "org-a" is signed in
    When the Default Role template "tmpl-crm-operator" is given permissions "crm.customer.create"
    Then the request is refused with HTTP 403
    # The template is global. A refused write must leave it as it was for every organization.
    Given the Platform Administrator is signed in
    When the Default Role template "tmpl-crm-operator" is read
    Then the template carries permissions "crm.customer.list, crm.customer.read"

  Scenario: Revoking administrative privileges stops subsequent administrative operations
    Given the Platform Administrator is signed in
    And "user-tamar" is appointed administrator of organization "org-a"
    And "user-tamar" is signed in
    When a group "Before revocation" is created in "crm" of "org-a"
    Then the request answers HTTP 201
    Given the Platform Administrator is signed in
    When the administrator role of "user-tamar" in organization "org-a" is revoked
    Then the request answers HTTP 204
    Given "user-tamar" is signed in
    When a group "After revocation" is created in "crm" of "org-a"
    Then the request is refused with HTTP 403
    And the message mentions "access.group.manage"

  Scenario: An administrator cannot add themselves to a group
    # The self-escalation guard: granting yourself what a group holds turns the right to
    # administer access into the right to hold it.
    Given the organization administrator of "org-a" is signed in
    And a group "Self service" exists in "crm" of "org-a"
    When "user-keti" is added to group "the group" in "crm" of "org-a"
    Then the request is refused with HTTP 403
    And the message mentions "cannot add themselves"

  Scenario: An administrator cannot change the access of a group they belong to
    Given the Platform Administrator is signed in
    And a group "Keti is here" exists in "crm" of "org-a"
    And "user-keti" is a member of group "the group" in "crm" of "org-a"
    Given the organization administrator of "org-a" is signed in
    When role "role-a-crm-operator" is assigned to group "the group" in "crm" of "org-a"
    Then the request is refused with HTTP 403
    And the message mentions "a group they are a member of"

  Scenario: An ordinary user holds no administrative rights
    Given "user-bidzina" is signed in
    When the roles of "crm" in "org-a" are listed
    Then the request is refused with HTTP 403
    And the message mentions "access.directory.read"

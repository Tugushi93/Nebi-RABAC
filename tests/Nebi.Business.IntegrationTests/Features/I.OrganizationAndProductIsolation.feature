Feature: Organization and product isolation
  Access is held in one organization and one product at a time.

  Belonging to two organizations means holding two separate sets of access, not one set usable in
  both. A permission key belongs to the product that declares it and is worthless anywhere else.
  And a configuration change made in one organization is a change to that organization only.

  Scenario: Membership of one organization confers nothing in another
    # user-mariam is an HR Manager in org-b and has no membership of org-a at all.
    When a gateway asks whether "user-mariam" may "hr.employee.update" on "Person" "emp-b-finance-1" in "hr" of "org-b"
    Then access is allowed
    When a gateway asks whether "user-mariam" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"

  Scenario: A user of two organizations holds each set separately
    # user-giorgi belongs to both org-a and org-b. He is an HR Viewer in org-a and in no group at
    # all in org-b, so the membership on its own carries nothing across.
    When a gateway asks whether "user-giorgi" may "hr.employee.read" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-hr-viewer"
    When a gateway asks whether "user-giorgi" may "hr.employee.read" on "Person" "emp-b-finance-1" in "hr" of "org-b"
    Then access is denied
    And the reason is "no_grant"
    And no assignment is reported

  Scenario: Removing a permission in one organization leaves the other untouched
    # The same business role name in two organizations is two rows. This is the regression that
    # organization-owned roles exist to prevent.
    Given the organization administrator of "org-a" is signed in
    When permission "crm.customer.update" is removed from role "role-a-crm-administrator" in "crm" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-dato" may "crm.customer.update" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When a gateway asks whether "user-dato" may "crm.customer.update" in "crm" of "org-b"
    Then access is allowed
    And access is granted through assignment "assignment-b-crm-admin"

  Scenario: A target in another organization is out of reach however wide the scope
    # assignment-b-hr-manager is scoped EveryoneInOrganization. "Everyone" is everyone in org-b.
    When a gateway asks whether "user-mariam" may "hr.employee.update" on "Person" "emp-b-finance-1" in "hr" of "org-b"
    Then access is allowed
    When a gateway asks whether "user-mariam" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-b"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario Outline: A permission key is spendable only in the product that declares it
    When a gateway asks whether "<user>" may "<permission>" in "<product>" of "org-a"
    Then access is denied
    And the reason is "permission_product_mismatch"

    Examples:
      | user       | permission         | product |
      | user-nino  | hr.employee.list   | crm     |
      | user-nino  | crm.customer.list  | hr      |
      | user-levan | chat.message.send  | hr      |

  Scenario: An administrator cannot reach another organization's configuration
    Given the organization administrator of "org-a" is signed in
    When the roles of "crm" in "org-b" are listed
    Then the request is refused with HTTP 403
    When role "role-b-crm-administrator" is read in "crm" of "org-b"
    Then the request is refused with HTTP 403
    When group "grp-b-crm-admins" is read in "crm" of "org-b"
    Then the request is refused with HTTP 403

  Scenario: A group cannot take in a user who belongs to another organization
    Given the organization administrator of "org-a" is signed in
    And a group "Finance HR" exists in "hr" of "org-a"
    When "user-mariam" is added to group "the group" in "hr" of "org-a"
    Then the request is refused with HTTP 400
    And the message mentions "no active membership of organization org-a"

  Scenario: A disabled user is refused before their assignments are even considered
    # user-ana is in grp-a-hr-dormant, which carries HR Manager scoped to Finance. A complete
    # chain, and still refused — the account state is checked first.
    When a gateway asks whether "user-ana" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "user_disabled"
    And no assignment is reported

  Scenario: A disabled user cannot be added to a group either
    Given the organization administrator of "org-a" is signed in
    And a group "Finance HR" exists in "hr" of "org-a"
    When "user-ana" is added to group "the group" in "hr" of "org-a"
    Then the request is refused with HTTP 400
    And the message mentions "is Disabled and cannot be added"

  Scenario: An inactive membership is refused exactly like no membership
    # user-levan has an org-b membership row that is switched off, and an active one in org-a.
    When a gateway asks whether "user-levan" may "chat.message.send" in "chat" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-levan" may "chat.message.send" in "chat" of "org-b"
    Then access is denied
    And the reason is "organization_not_a_member"

  Scenario: Listing never crosses the organization boundary
    Given the organization administrator of "org-a" is signed in
    When the groups of "crm" in "org-a" are listed
    Then the request succeeds
    And the listed groups include "grp-a-crm-admins"
    And the listed groups do not include "grp-b-crm-admins"
    When the users of "crm" in "org-a" are listed
    Then the request succeeds
    And the listed users include "user-dato"

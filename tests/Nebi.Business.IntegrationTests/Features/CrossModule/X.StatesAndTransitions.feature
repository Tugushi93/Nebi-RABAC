Feature: Organization, user and membership states
  Three switches sit above every assignment: the user's account, the organization, and the membership
  that joins them. Any one of them being off denies, whatever is configured beneath.

  Each switch is tested in both directions, because an entitlement system that cannot restore
  access is as broken as one that cannot withdraw it.

  Scenario: A disabled organization denies every decision in it and admits its administrator again when restored
    Given the Platform Administrator is signed in
    When a gateway asks whether "user-nino" may "crm.customer.list" in "crm" of "org-a"
    Then access is allowed
    When organization "org-a" is deactivated
    Then the request succeeds
    When a gateway asks whether "user-nino" may "crm.customer.list" in "crm" of "org-a"
    Then access is denied
    And the reason is "organization_disabled"
    # The user, the group, the role and the permission are all still there.
    When role "role-a-crm-operator" is read in "crm" of "org-a"
    Then the request succeeds
    And the role carries permissions "crm.customer.list, crm.customer.read"
    When organization "org-a" is activated
    Then the request succeeds
    When a gateway asks whether "user-nino" may "crm.customer.list" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-crm-operator"

  Scenario: A Platform Administrator can still administer a disabled organization
    # Recovering a disabled organization is exactly what the platform tier is for.
    Given the Platform Administrator is signed in
    When organization "org-a" is deactivated
    Then the request succeeds
    When the roles of "crm" in "org-a" are listed
    Then the request succeeds
    When a custom role "Recovery" is created in "crm" of "org-a"
    Then the request answers HTTP 201

  Scenario: An Organization Administrator cannot administer their organization while it is disabled
    # The administrator's session is opened while the organization is active and kept: no new
    # token is issued, and none could be, for a disabled organization.
    Given the organization administrator of "org-a" is signed in
    And the Platform Administrator is signed in
    When organization "org-a" is deactivated
    Then the request succeeds
    When a development token is requested for "user-keti" in "org-a" for product "access-management"
    Then the token is refused with reason "organization_disabled"
    Given the organization administrator of "org-a" is signed in
    When a group "Anything" is created in "crm" of "org-a"
    Then the request is refused with HTTP 409
    And the message mentions "is disabled"
    When the roles of "crm" in "org-a" are listed
    Then the request is refused with HTTP 409

  Scenario: A disabled user is refused everywhere, and allowed again when re-enabled is not possible here
    # user-ana holds a complete, scoped HR Manager assignment and is disabled in the identity system.
    # Account state is not administered through this API, so the restoration half of this pair is
    # out of scope: what is testable is that the configuration beneath her is untouched.
    When a gateway asks whether "user-ana" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "user_disabled"
    And no assignment is reported
    When a gateway asks whether "user-ana" may "hr.employee.list" in "hr" of "org-a"
    Then access is denied
    And the reason is "user_disabled"
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-ana" in "hr" of "org-a" is read
    Then the request succeeds
    # Everything configured for her is still there; none of it is usable.
    And the configured permissions are "hr.profile.read, hr.employee.list, hr.employee.read, hr.employee.update, hr.vacation.approve, hr.report.read"
    And no effective permissions are held
    And the effective access reason is "user_disabled"

  Scenario: An inactive membership is refused exactly like no membership at all
    # user-levan is active in org-a and has a switched-off membership of org-b.
    When a gateway asks whether "user-levan" may "chat.message.send" in "chat" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-levan" may "chat.message.send" in "chat" of "org-b"
    Then access is denied
    And the reason is "organization_not_a_member"
    When a gateway asks whether "user-bidzina" may "crm.customer.list" in "crm" of "org-b"
    Then access is denied
    And the reason is "organization_not_a_member"

  Scenario: A user of two organizations is judged separately in each
    When a gateway asks whether "user-giorgi" may "hr.employee.read" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-giorgi" may "hr.employee.read" on "Person" "emp-b-finance-1" in "hr" of "org-b"
    Then access is denied
    And the reason is "no_grant"

  Scenario: An active user with no assignments at all is denied for want of an assignment, not for want of standing
    When a gateway asks whether "user-bidzina" may "crm.customer.list" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When a gateway asks whether "user-bidzina" may "hr.employee.list" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_grant"

  Scenario: Grants inside a disabled organization are kept and denied, not deleted
    Given the Platform Administrator is signed in
    And a custom role "Desk" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$role"
    And a group "Desk" exists in "crm" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "crm" of "org-a"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    When organization "org-a" is deactivated
    And a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "organization_disabled"
    When organization "org-a" is activated
    And a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"

  Scenario: A product disabled for the organization and an organization disabled altogether are different answers
    # Both deny. A gateway operator needs to know which switch to look at, so the reason codes
    # must stay distinct — and the organization is resolved before the product.
    Given the Platform Administrator is signed in
    When product "crm" is disabled for organization "org-a"
    And a gateway asks whether "user-nino" may "crm.customer.list" in "crm" of "org-a"
    Then access is denied
    And the reason is "product_not_enabled_for_organization"
    When organization "org-a" is deactivated
    And a gateway asks whether "user-nino" may "crm.customer.list" in "crm" of "org-a"
    Then access is denied
    And the reason is "organization_disabled"

  Scenario: A newly created organization starts active and administrable
    Given the Platform Administrator is signed in
    When an organization named "Nebi Delta" is created
    Then the request answers HTTP 201
    When organization "the organization" is read
    Then the request succeeds
    And the organization is "Active"
    When organization "the organization" is deactivated
    And organization "the organization" is read
    Then the organization is "Disabled"
    When organization "the organization" is activated
    And organization "the organization" is read
    Then the organization is "Active"

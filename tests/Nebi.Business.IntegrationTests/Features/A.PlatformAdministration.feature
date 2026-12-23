Feature: Platform administration
  The platform tier is the one administrative authority above the organization.

  It is explicit trusted configuration — a PlatformAdministrator row — and it confers
  administrative authority over every organization while conferring no product permission
  anywhere. Those two halves are asserted separately, because the second is what keeps global
  management from becoming a universal authorization bypass.

  Background:
    Given the Platform Administrator is signed in

  Scenario: The Platform Administrator exists as soon as the application starts
    When a development token is requested for "user-platform"
    Then the request succeeds
    And the token asserts no organization membership
    And the token carries no roles and no permissions

  Scenario: The Platform Administrator can register an organization
    When an organization named "Nebi Delta" is created
    Then the request answers HTTP 201
    When the organizations are listed
    Then the request succeeds
    And the organization list includes "the organization"

  Scenario: A new organization is administrable immediately
    # Creating an organization enables the access product and provisions its administrator role in
    # the same commit, so the first administrator can actually be appointed.
    When an organization named "Nebi Delta" is created
    And the products of organization "the organization" are listed
    Then organization "the organization" has the products:
      | product | available |
      | access  | true      |
      | crm     | false     |

  Scenario: The Platform Administrator can activate and deactivate a product for an organization
    When the products of organization "org-b" are listed
    Then organization "org-b" has the products:
      | product | available |
      | crm     | true      |
      | chat    | false     |
    When product "chat" is enabled for organization "org-b"
    Then the request succeeds
    When the products of organization "org-b" are listed
    Then organization "org-b" has the products:
      | product | available |
      | chat    | true      |
    When product "chat" is disabled for organization "org-b"
    Then the request succeeds
    When the products of organization "org-b" are listed
    Then organization "org-b" has the products:
      | product | available |
      | chat    | false     |

  Scenario: A globally retired product cannot be enabled for an organization
    # Availability needs both halves. legacy is disabled platform-wide.
    When product "legacy" is enabled for organization "org-a"
    Then the request is refused with HTTP 400
    And the message mentions "disabled platform-wide"

  Scenario: The access product cannot be disabled for an organization
    # It carries the administrative permissions; disabling it would lock the organization's
    # administrators out with no route back.
    When product "access" is disabled for organization "org-a"
    Then the request is refused with HTTP 400
    And the message mentions "cannot be disabled"

  Scenario: The Platform Administrator can appoint and revoke an Organization Administrator
    When "user-tamar" is appointed administrator of organization "org-a"
    Then the request answers HTTP 204
    When the administrators of organization "org-a" are listed
    Then the administrators of the organization include "user-tamar"
    When a gateway asks whether "user-tamar" may "access.group.manage" in "access" of "org-a"
    Then access is allowed
    When the administrator role of "user-tamar" in organization "org-a" is revoked
    Then the request answers HTTP 204
    When a gateway asks whether "user-tamar" may "access.group.manage" in "access" of "org-a"
    Then access is denied
    And the reason is "no_grant"

  Scenario: Appointing an administrator requires an existing organization membership
    # Users and memberships are owned by the identity system. This API reads them and never
    # creates them, and says so rather than quietly provisioning one.
    When an organization named "Nebi Delta" is created
    And "user-bidzina" is appointed administrator of organization "the organization"
    Then the request is refused with HTTP 400
    And the message mentions "owned by the identity system"

  Scenario: The Platform Administrator can manage access configuration in any organization
    When the roles of "crm" in "org-a" are listed
    Then the request succeeds
    And every listed role belongs to organization "org-a"
    When the roles of "crm" in "org-b" are listed
    Then the request succeeds
    And every listed role belongs to organization "org-b"
    And the listed roles include "role-b-crm-administrator"

  Scenario: Platform authority confers no product business permission
    # The decision engine never reads the platform table. Global management is not a bypass.
    When a gateway asks whether "user-platform" may "crm.customer.list" in "crm" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"

  Scenario Outline: Ordinary users cannot perform platform administration
    Given "<user>" is signed in
    When an organization named "Should not exist" is created
    Then the request is refused with HTTP 403
    And the message mentions "platform administrative authority"

    Examples:
      | user         |
      | user-keti    |
      | user-vato    |
      | user-bidzina |
      | user-nino    |

  Scenario: An unauthenticated caller cannot reach the platform API
    Given nobody is signed in
    When the organizations are listed
    Then the request is refused with HTTP 401

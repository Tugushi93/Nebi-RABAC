Feature: The access management context
  The one read an administrative client makes before it renders anything: who the caller is, which
  organization they are acting in, which business products of it are available, and which
  administrative actions they may take in each.

  Nothing product-specific is in the token. No roles, permissions, groups, assignments, scopes or
  capabilities — all of it is resolved from current configuration on every request. That is what
  lets one token administer every enabled product, lets two browser tabs administer two products
  at once, and makes a configuration change take effect without anybody signing in again.

  The context describes what the caller may do. It does not permit it: every management endpoint
  re-checks the same rules for itself, so a stale context changes nothing.

  # ---- the organization administrator -----------------------------------------------------------

  Scenario: An organization administrator is told who they are and where they are
    Given the organization administrator of "org-a" is signed in
    When the access management context is read
    Then the request succeeds
    And the context identifies "user-keti"
    And the context names the user "Keti Nozadze"
    And the context organization is "org-a"
    And the context organization is named "Nebi Georgia"
    And the context reports organization administration
    And the context reports no platform administration
    And the context offers no platform capabilities

  Scenario: Only the business products of this organization are offered
    Given the organization administrator of "org-a" is signed in
    When the access management context is read
    Then the request succeeds
    # org-a subscribes to hr, crm and chat. In that order, because the order is by identifier.
    And the context lists exactly the products "chat, crm, hr"
    And the listed products are in a deterministic order

  Scenario: The internal access product is never offered as a business product
    # It carries the administrative permissions themselves and is managed by the platform tier.
    # Offering it beside HR and CRM would invite a client to render it as something to configure.
    Given the organization administrator of "org-a" is signed in
    When the access management context is read
    Then the context does not list product "access"

  Scenario: A product the organization does not subscribe to is not offered
    Given the organization administrator of "org-b" is signed in
    When the access management context is read
    Then the request succeeds
    # org-b has hr and crm, and was never given chat.
    And the context lists exactly the products "crm, hr"
    And the context does not list product "chat"

  Scenario: A globally retired product is not offered even to an organization that has it
    Given the organization administrator of "org-a" is signed in
    When the access management context is read
    # legacy is disabled platform-wide, so it is in nobody's switcher.
    Then the context does not list product "legacy"

  # ---- what each product is ------------------------------------------------------------------------

  Scenario: The scoped product declares its mode and every scope kind its integration accepts
    Given the organization administrator of "org-a" is signed in
    When the access management context is read
    Then product "hr" has authorization mode "ScopedRbac"
    And product "hr" supports scopes
    And product "hr" supports exactly the scope kinds "Person, DirectoryGroup, EveryoneInOrganization, Self, Brand, AllBrandsOfOrganization"

  Scenario Outline: A standard product declares no scope and offers no scope kinds
    Given the organization administrator of "org-a" is signed in
    When the access management context is read
    Then product "<product>" has authorization mode "StandardRbac"
    And product "<product>" does not support scopes
    And product "<product>" offers no scope kinds
    # The capability follows the product, so a client never has to know which one is scoped.
    And product "<product>" does not allow "canManageScopes"

    Examples:
      | product |
      | crm     |
      | chat    |

  Scenario: Scope management is allowed only where there is scope to manage
    Given the organization administrator of "org-a" is signed in
    When the access management context is read
    # The same administrator, the same organization, the same permission. What differs is whether
    # the product evaluates scope at all.
    Then product "hr" allows "canManageScopes"
    And product "crm" does not allow "canManageScopes"

  # ---- capabilities --------------------------------------------------------------------------------

  Scenario: Capabilities are the administrative permissions the caller actually holds
    Given the organization administrator of "org-a" is signed in
    When the access management context is read
    Then product "crm" allows "canViewDirectory"
    And product "crm" allows "canManageGroups"
    And product "crm" allows "canManageRoles"
    And product "crm" allows "canManagePermissions"
    And product "crm" allows "canManageAssignments"
    And product "crm" allows "canViewAudit"

  Scenario: A narrow administrator is offered only what they may actually do
    # Built by the platform tier: a role in the access product carrying one key and nothing else.
    Given the Platform Administrator is signed in
    And a custom role "Narrow reader" exists in "access" of "org-a" with permissions "access.directory.read" as "$role"
    And a group "Narrow readers" exists in "access" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "access" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "access" of "org-a"

    Given "user-bidzina" is signed in
    When the access management context is read
    Then the request succeeds
    And the context organization is "org-a"
    And the context reports organization administration
    # Exactly the one key they hold, and none of the six they do not.
    And product "crm" allows "canViewDirectory"
    And product "crm" does not allow "canManageGroups"
    And product "crm" does not allow "canManageRoles"
    And product "crm" does not allow "canManagePermissions"
    And product "crm" does not allow "canManageAssignments"
    And product "crm" does not allow "canViewAudit"
    And product "hr" does not allow "canManageScopes"

  Scenario: The context agrees with what the management endpoints actually allow
    # A capability that says yes where the operation says no would be worse than no capability.
    Given the Platform Administrator is signed in
    And a custom role "Narrow reader" exists in "access" of "org-a" with permissions "access.directory.read" as "$role"
    And a group "Narrow readers" exists in "access" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "access" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "access" of "org-a"

    Given "user-bidzina" is signed in
    When the access management context is read
    Then product "crm" allows "canViewDirectory"
    And product "crm" does not allow "canManageGroups"
    # canViewDirectory said yes, and the read works.
    When the groups of "crm" in "org-a" are listed
    Then the request succeeds
    # canManageGroups said no, and the write is refused.
    When a group "Should not exist" is created in "crm" of "org-a"
    Then the request is refused with HTTP 403

  # ---- the platform administrator ------------------------------------------------------------------

  Scenario: A platform administrator has no membership and still gets a context
    # user-platform holds no OrganizationMembership by design. Platform authority is the tier
    # above the organization and does not depend on belonging to one.
    Given the Platform Administrator is signed in
    When the access management context is read
    Then the request succeeds
    And the context identifies "user-platform"
    And the context reports platform administration
    And the context has no organization
    And the context lists no products
    And the context offers platform capabilities

  Scenario: A platform administrator selects an organization and gets its products
    Given the Platform Administrator is signed in
    When the access management context of "org-a" is read
    Then the request succeeds
    And the context organization is "org-a"
    And the context reports platform administration
    And the context lists exactly the products "chat, crm, hr"
    And the context offers platform capabilities
    # Administrative authority over everything configurable here...
    And product "hr" allows every administrative action

  Scenario: Platform authority still confers no product business permission
    Given the Platform Administrator is signed in
    When the access management context of "org-a" is read
    Then the request succeeds
    # ...and none at all over the product's own business data.
    When a gateway asks whether "user-platform" may "crm.customer.list" in "crm" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"

  Scenario: A platform administrator may select the other organization just as well
    Given the Platform Administrator is signed in
    When the access management context of "org-b" is read
    Then the request succeeds
    And the context organization is "org-b"
    And the context lists exactly the products "crm, hr"

  # ---- choosing the organization ---------------------------------------------------------------------

  Scenario: An identity asserting several organizations must say which one
    # user-dato is an active member of org-a and org-b. Choosing the first would make the answer
    # depend on enumeration order and would quietly administer the wrong organization.
    Given "user-dato" is signed in
    When the access management context is read
    Then the request is refused with HTTP 400
    And the message mentions "organizationId"

  Scenario: An administrator cannot select an organization they do not belong to
    Given the organization administrator of "org-a" is signed in
    When the access management context of "org-b" is read
    Then the request is refused with HTTP 403

  Scenario: An organization that does not exist is reported as not found
    Given the organization administrator of "org-a" is signed in
    When the access management context of "org-nowhere" is read
    Then the request is refused with HTTP 404

  Scenario: An ordinary user with no administrative rights is refused
    Given "user-bidzina" is signed in
    When the access management context is read
    Then the request is refused with HTTP 403

  Scenario: A disabled account is refused
    Given "user-ana" is signed in
    When the access management context is read
    Then the request is refused with HTTP 403

  Scenario: An unauthenticated request is refused
    Given nobody is signed in
    When the access management context is read
    Then the request is refused with HTTP 401

  Scenario: A membership switched off takes the context with it
    Given the organization administrator of "org-a" is signed in
    When the access management context is read
    Then the request succeeds

    When the membership of "user-keti" in "org-a" is disabled
    Given "user-keti" is signed in
    When the access management context is read
    Then the request is refused with HTTP 403

  Scenario: Revoking administrative authority is reflected on the next read
    Given the Platform Administrator is signed in
    When "user-tamar" is appointed administrator of organization "org-a"
    Then the request succeeds
    Given "user-tamar" is signed in
    When the access management context is read
    Then the request succeeds
    And the context reports organization administration
    And product "crm" allows "canManageGroups"

    Given the Platform Administrator is signed in
    When the administrator role of "user-tamar" in organization "org-a" is revoked
    Then the request succeeds
    Given "user-tamar" is signed in
    When the access management context is read
    # No token was reissued and none expired. The configuration changed, so the answer changed.
    Then the request is refused with HTTP 403

  # ---- one token, every product ------------------------------------------------------------------------

  Scenario: One token administers every enabled product without being reissued
    Given the organization administrator of "org-a" is signed in
    When the access management context is read
    Then the context lists exactly the products "chat, crm, hr"
    # The same signed-in administrator, three products, no new token anywhere.
    When the groups of "hr" in "org-a" are listed
    Then the request succeeds
    When the groups of "crm" in "org-a" are listed
    Then the request succeeds
    When the groups of "chat" in "org-a" are listed
    Then the request succeeds

  Scenario: Reading one product does not change what another answers
    # What a client selected is a client concern. The server holds no selected product, which is
    # what lets two browser tabs administer two products at once.
    Given the organization administrator of "org-a" is signed in
    When the groups of "hr" in "org-a" are listed
    Then the request succeeds
    And the listed groups include "grp-a-hr-managers"
    When the groups of "crm" in "org-a" are listed
    Then the request succeeds
    And the listed groups include "grp-a-crm-admins"
    And the listed groups do not include "grp-a-hr-managers"
    # Back to the first, unchanged by the second.
    When the groups of "hr" in "org-a" are listed
    Then the listed groups include "grp-a-hr-managers"
    And the listed groups do not include "grp-a-crm-admins"

  Scenario: The context never leaks another organization
    Given the organization administrator of "org-b" is signed in
    When the access management context is read
    Then the context organization is "org-b"
    And the context lists exactly the products "crm, hr"
    Given the organization administrator of "org-a" is signed in
    When the access management context is read
    Then the context organization is "org-a"

  # ---- configuration changes take effect at once ------------------------------------------------------

  Scenario: Disabling a product for the organization removes it from the next context
    Given the organization administrator of "org-a" is signed in
    When the access management context is read
    Then the context lists product "crm"

    Given the Platform Administrator is signed in
    When product "crm" is disabled for organization "org-a"
    Then the request succeeds

    Given the organization administrator of "org-a" is signed in
    When the access management context is read
    # No token expired and none was reissued.
    Then the context does not list product "crm"
    And the context lists exactly the products "chat, hr"
    # And the management surface agrees.
    When the groups of "crm" in "org-a" are listed
    Then the request is refused with HTTP 409

  Scenario: Re-enabling a product brings it back to the next context
    Given the Platform Administrator is signed in
    When product "crm" is disabled for organization "org-a"
    And product "crm" is enabled for organization "org-a"
    Then the request succeeds

    Given the organization administrator of "org-a" is signed in
    When the access management context is read
    Then the context lists product "crm"
    And the context lists exactly the products "chat, crm, hr"
    When the groups of "crm" in "org-a" are listed
    Then the request succeeds

  Scenario: An organization with no business products is an empty list, not an error
    Given the Platform Administrator is signed in
    When an organization named "Nebi Empty" is created
    Then the request succeeds
    When the access management context of "the organization" is read
    Then the request succeeds
    And the context organization is "the organization"
    # The access product is enabled for every new organization and is never a business product.
    And the context lists no products
    And the context reports platform administration

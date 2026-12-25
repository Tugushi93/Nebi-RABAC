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
    # org-a subscribes to hr, crm, chat and tikito. In that order, because the order is by identifier.
    And the context lists exactly the products "chat, crm, hr, tikito"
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
    # org-b has hr, crm and tikito, and was never given chat.
    And the context lists exactly the products "crm, hr, tikito"
    And the context does not list product "chat"

  Scenario: A globally retired product is not offered even to an organization that has it
    Given the organization administrator of "org-a" is signed in
    When the access management context is read
    # legacy is disabled platform-wide, so it is in nobody's switcher.
    Then the context does not list product "legacy"

  # ---- what each product is ------------------------------------------------------------------------

  Scenario: The scoped products declare their mode and every scope kind their integration accepts
    Given the organization administrator of "org-a" is signed in
    When the access management context is read
    Then product "hr" has authorization mode "ScopedRbac"
    And product "hr" supports scopes
    And product "hr" supports exactly the scope kinds "Person, DirectoryGroup, EveryoneInOrganization, Self, Brand, AllBrandsOfOrganization"
    # Tikito evaluates the Brand dimension only: no person kind is offered for it.
    And product "tikito" has authorization mode "ScopedRbac"
    And product "tikito" supports scopes
    And product "tikito" supports exactly the scope kinds "Brand, AllBrandsOfOrganization"
    And product "tikito" allows "canManageScopes"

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

  Scenario: An appointment gives the whole administrative surface, and there is nothing narrower
    # There are two administrative tiers and nothing in between. A member who holds no
    # administrative authority is not offered a partial list of actions; they are refused. Once
    # appointed, every capability is theirs on the next read, with no new token.
    Given "user-bidzina" is signed in
    When the access management context is read
    Then the request is refused with HTTP 403

    Given the Platform Administrator is signed in
    When "user-bidzina" is appointed administrator of organization "org-a"
    Then the request succeeds

    Given "user-bidzina" is signed in
    When the access management context is read
    Then the request succeeds
    And the context organization is "org-a"
    And the context reports organization administration
    And the context reports no platform administration
    And product "crm" allows "canViewDirectory"
    And product "crm" allows "canManageGroups"
    And product "crm" allows "canManageRoles"
    And product "crm" allows "canManagePermissions"
    And product "crm" allows "canManageAssignments"
    And product "crm" allows "canViewAudit"
    And product "hr" allows "canManageScopes"
    And product "tikito" allows "canManageScopes"
    And product "crm" does not allow "canManageScopes"

  Scenario: The context agrees with what the management endpoints actually allow
    # A capability that says yes where the operation says no would be worse than no capability,
    # and a context that still says yes after the authority was revoked would be the same thing.
    Given the Platform Administrator is signed in
    And "user-tamar" is appointed administrator of organization "org-a"
    Given "user-tamar" is signed in
    When the access management context is read
    Then product "crm" allows "canViewDirectory"
    And product "crm" allows "canManageGroups"
    # Both said yes, and both work.
    When the groups of "crm" in "org-a" are listed
    Then the request succeeds
    When a group "Agreed" is created in "crm" of "org-a"
    Then the request answers HTTP 201

    Given the Platform Administrator is signed in
    When the administrator role of "user-tamar" in organization "org-a" is revoked
    Then the request succeeds
    # The same token. The context is refused, and so is every operation it would have described.
    Given "user-tamar" is signed in
    When the access management context is read
    Then the request is refused with HTTP 403
    When the groups of "crm" in "org-a" are listed
    Then the request is refused with HTTP 403
    When a group "Disagreed" is created in "crm" of "org-a"
    Then the request is refused with HTTP 403

  Scenario: A business product session opens no administrative context
    # The same administrator, holding a token for HR rather than for the administrative
    # application. The token says what it was opened for, and the administrative surface is not it.
    Given "user-keti" is signed in to "org-a" for product "hr"
    When the access management context is read
    Then the request is refused with HTTP 403
    When the groups of "hr" in "org-a" are listed
    Then the request is refused with HTTP 403
    When a group "From a product token" is created in "hr" of "org-a"
    Then the request is refused with HTTP 403
    # The administrative session of the same person works as before.
    Given the organization administrator of "org-a" is signed in
    When the access management context is read
    Then the request succeeds
    And the context reports organization administration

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
    And the context lists exactly the products "chat, crm, hr, tikito"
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
    And the context lists exactly the products "crm, hr, tikito"

  # ---- choosing the organization ---------------------------------------------------------------------

  Scenario: A session names one organization, so an administrator of two opens one session per organization
    # user-dato is an active member of org-a and org-b. A token that names no organization is
    # refused rather than guessed: choosing the first would make the answer depend on enumeration
    # order and would quietly administer the wrong organization.
    When a development token is requested with no organization for "user-dato" for product "access-management"
    Then the token is refused with reason "missing_parameter"
    And the message mentions "organizationId"

    Given the Platform Administrator is signed in
    And "user-dato" is appointed administrator of organization "org-a"
    And "user-dato" is appointed administrator of organization "org-b"

    Given "user-dato" is signed in to "org-a"
    When the access management context is read
    Then the request succeeds
    And the context organization is "org-a"
    And the context lists exactly the products "chat, crm, hr, tikito"
    Given "user-dato" is signed in to "org-b"
    When the access management context is read
    Then the request succeeds
    And the context organization is "org-b"
    And the context lists exactly the products "crm, hr, tikito"
    # A session opened in org-a cannot select org-b, whatever the membership says.
    Given "user-dato" is signed in to "org-a"
    When the access management context of "org-b" is read
    Then the request is refused with HTTP 403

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
    # user-ana is disabled in the identity system: no session is opened for her at all. An
    # administrator whose account is switched off after signing in keeps the token and loses the
    # context on the next read.
    When a development token is requested for "user-ana" in "org-a" for product "access-management"
    Then the token is refused with reason "user_disabled"

    Given the organization administrator of "org-a" is signed in
    When the access management context is read
    Then the request succeeds
    When the account of "user-keti" is disabled
    Given "user-keti" is signed in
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
    Then the context lists exactly the products "chat, crm, hr, tikito"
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
    And the context lists exactly the products "crm, hr, tikito"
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
    And the context lists exactly the products "chat, hr, tikito"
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
    And the context lists exactly the products "chat, crm, hr, tikito"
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

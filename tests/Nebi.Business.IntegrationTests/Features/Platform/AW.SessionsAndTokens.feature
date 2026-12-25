Feature: Sessions and development tokens
  A session is a token for one user, in one organization, for one application context: a business
  product, or the administrative application named access-management. The token carries who, where
  and what for, and nothing else: no roles, permissions, groups, assignments or scopes. Every
  right is resolved from the current configuration on every request, which is what makes a
  revocation immediate and a token for one context useless in another.

  The development token provider is the only issuer in this environment. It refuses what a real
  identity provider would refuse, with a reason a developer can act on.

  # ---- the contract ------------------------------------------------------------------------------

  Scenario: An administrative token names the user, the organization and the administrative application
    When a development token is requested for "user-keti" in "org-a" for product "access-management"
    Then the request answers HTTP 200
    And the token identifies "user-keti"
    And the token names organization "org-a"
    And the token names product "access-management"
    And the token carries no roles and no permissions

  Scenario: A business product token names the product
    When a development token is requested for "user-nino" in "org-a" for product "hr"
    Then the request answers HTTP 200
    And the token identifies "user-nino"
    And the token names organization "org-a"
    And the token names product "hr"
    And the token carries no roles and no permissions
    When a development token is requested for "user-giorgi" in "org-a" for product "tikito"
    Then the request answers HTTP 200
    And the token names product "tikito"

  Scenario: An active member with no permissions at all is still authenticated
    # Authentication is who you are; authorization is what you hold. Bidzina holds nothing in HR
    # and gets an HR token like anybody else. What he can do with it is the engine's answer: nothing.
    When a development token is requested for "user-bidzina" in "org-a" for product "hr"
    Then the request answers HTTP 200
    And the token identifies "user-bidzina"
    And the token carries no roles and no permissions
    When a gateway asks whether "user-bidzina" may "hr.employee.list" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_grant"

  Scenario: The Platform Administrator opens an administrative session with no organization
    When a development token is requested with no organization for "user-platform" for product "access-management"
    Then the request answers HTTP 200
    And the token identifies "user-platform"
    And the token names product "access-management"
    And the token asserts no organization membership
    # Selecting an organization is still allowed, membership or not: platform authority needs none.
    When a development token is requested for "user-platform" in "org-b" for product "access-management"
    Then the request answers HTTP 200
    And the token names organization "org-b"

  Scenario Outline: Every mandatory field is required and every refusal says why
    When a development token is requested for "<user>" in "<organization>" for product "<product>"
    Then the token is refused with reason "<reason>"

    Examples: Missing parameters
      | user         | organization | product           | reason            |
      |              | org-a        | access-management | missing_parameter |
      | user-keti    | org-a        |                   | missing_parameter |
      | user-keti    |              | access-management | missing_parameter |
      | user-nino    |              | hr                | missing_parameter |

    Examples: The user
      | user         | organization | product           | reason                   |
      | user-nobody  | org-a        | access-management | unknown_development_user |
      | user-ana     | org-a        | access-management | user_disabled            |
      | user-ana     | org-a        | hr                | user_disabled            |

    Examples: The organization and the membership
      | user         | organization | product           | reason                    |
      | user-keti    | org-nowhere  | access-management | unknown_organization      |
      | user-keti    | org-c        | access-management | organization_disabled     |
      | user-keti    | org-b        | access-management | organization_not_a_member |
      | user-levan   | org-b        | hr                | organization_not_a_member |
      | user-nino    | org-b        | tikito            | organization_not_a_member |

    Examples: The product
      | user         | organization | product | reason                               |
      | user-nino    | org-a        | nope    | unknown_product                      |
      | user-nino    | org-a        | legacy  | product_inactive                     |
      | user-mariam  | org-b        | chat    | product_not_enabled_for_organization |

  Scenario: The platform tier cannot omit the organization for a business product, and nobody else can omit it at all
    When a development token is requested with no organization for "user-platform" for product "hr"
    Then the token is refused with reason "missing_parameter"
    When a development token is requested with no organization for "user-keti" for product "access-management"
    Then the token is refused with reason "missing_parameter"
    And the message mentions "organizationId"

  # ---- what a session is good for -------------------------------------------------------------------

  Scenario: A business product session administers nothing, in its own product or any other
    Given "user-nino" is signed in to "org-a" for product "hr"
    When the roles of "hr" in "org-a" are listed
    Then the request is refused with HTTP 403
    When the roles of "crm" in "org-a" are listed
    Then the request is refused with HTTP 403
    When a group "From a product token" is created in "hr" of "org-a"
    Then the request is refused with HTTP 403
    When the access management context is read
    Then the request is refused with HTTP 403
    When the organizations are listed
    Then the request is refused with HTTP 403
    # Even for the administrator herself: the context is in the token, and the token says HR.
    Given "user-keti" is signed in to "org-a" for product "crm"
    When the groups of "crm" in "org-a" are listed
    Then the request is refused with HTTP 403
    Given the organization administrator of "org-a" is signed in
    When the groups of "crm" in "org-a" are listed
    Then the request succeeds

  Scenario: An administrative session is bound to the organization it was opened in
    # Giorgi is appointed in both organizations. Each session administers the organization it
    # names and refuses the other; the refusal says which session to open.
    Given the Platform Administrator is signed in
    And "user-giorgi" is appointed administrator of organization "org-a"
    And "user-giorgi" is appointed administrator of organization "org-b"
    Given "user-giorgi" is signed in to "org-a"
    When the roles of "hr" in "org-a" are listed
    Then the request succeeds
    When the roles of "hr" in "org-b" are listed
    Then the request is refused with HTTP 403
    And the message mentions "organization org-b"
    When the access management context of "org-b" is read
    Then the request is refused with HTTP 403
    Given "user-giorgi" is signed in to "org-b"
    When the roles of "hr" in "org-b" are listed
    Then the request succeeds
    When the roles of "hr" in "org-a" are listed
    Then the request is refused with HTTP 403
    And the message mentions "organization org-a"

  Scenario: A platform session administers every organization without a membership
    Given the Platform Administrator is signed in
    When the roles of "hr" in "org-a" are listed
    Then the request succeeds
    When the roles of "hr" in "org-b" are listed
    Then the request succeeds
    When the access management context of "org-a" is read
    Then the request succeeds
    And the context reports platform administration
    When the access management context of "org-b" is read
    Then the request succeeds
    And the context organization is "org-b"

  Scenario: Nothing in the token is consulted for a right, so a revocation needs no new token
    Given the Platform Administrator is signed in
    And "user-tamar" is appointed administrator of organization "org-a"
    Given "user-tamar" is signed in
    When a group "With authority" is created in "crm" of "org-a"
    Then the request answers HTTP 201
    Given the Platform Administrator is signed in
    When the administrator role of "user-tamar" in organization "org-a" is revoked
    Then the request answers HTTP 204
    # The same token, the next request.
    Given "user-tamar" is signed in
    When a group "Without authority" is created in "crm" of "org-a"
    Then the request is refused with HTTP 403
    And the message mentions "access.group.manage"
    # And a business grant made while the token lives is honoured just as immediately.
    Given the organization administrator of "org-a" is signed in
    And a custom role "Reader" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$role"
    And a group "Readers" exists in "crm" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    When a gateway asks whether "user-tamar" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    When "user-tamar" is added to group "$group" in "crm" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-tamar" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"

  Scenario: The development identities list says which contexts each identity may select
    # What GET /dev/users offers is exactly what POST /dev/token will accept: an eligible
    # membership per organization with the products enabled there, and platform authority with
    # no organization at all. It lists contexts, never rights.
    When the development users are listed
    Then the request succeeds
    And development user "user-keti" may select organization "org-a" for products "access-management, chat, crm, hr, tikito"
    And development user "user-mariam" may select organization "org-b" for products "access-management, crm, hr, tikito"
    And development user "user-levan" may not select organization "org-b"
    And development user "user-ana" may not select organization "org-a"
    And development user "user-platform" is a platform administrator with no eligible organization
    And the development users list carries no roles and no permissions

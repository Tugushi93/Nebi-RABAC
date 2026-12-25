Feature: Dynamic permission lifecycle with one unchanged identity
  Authorization reads the current configuration on every decision. A token says who the caller
  is and never what they hold, so no token is reissued, refreshed or inspected when an
  administrator changes what a person may do: the next decision simply sees the new configuration.

  The identity here is user-bidzina: an active member of org-a who holds nothing in CRM. Every
  decision is asked by a gateway about that same identity, and every change in between is an
  ordinary administrative operation over HTTP.

  Scenario: The whole lifecycle, from nothing to allowed to denied and back, then the product is switched off
    # 1. The identity exists and asserts its membership; it carries no roles and no permissions.
    When a development token is requested for "user-bidzina"
    Then the request succeeds
    And the token asserts membership of "org-a"
    And the token carries no roles and no permissions

    # 2 and 3. Nothing is configured: denied.
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"

    # 4 to 8. The administrator builds the chain out of ordinary parts.
    Given the organization administrator of "org-a" is signed in
    When a custom role "Lifecycle Editor" is created in "crm" of "org-a"
    Then the request answers HTTP 201
    When permission "crm.customer.update" is attached to role "the role" in "crm" of "org-a"
    Then the request answers HTTP 204
    When a group "Lifecycle Editors" is created in "crm" of "org-a"
    Then the request answers HTTP 201
    When role "the role" is assigned to group "the group" in "crm" of "org-a"
    Then the request answers HTTP 201
    When "user-bidzina" is added to group "the group" in "crm" of "org-a"
    Then the request answers HTTP 204

    # 9. Allowed on the very next decision, through the assignment just created.
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is allowed
    And the reason is "allowed"
    And access is granted through assignment "the assignment"

    # 10 and 11. Removing the permission denies immediately.
    When permission "crm.customer.update" is removed from role "the role" in "crm" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"

    # 12 and 13. Restoring it allows again.
    When permission "crm.customer.update" is attached to role "the role" in "crm" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "the assignment"

    # 14 and 15. Removing the membership denies immediately.
    When "user-bidzina" is removed from group "the group" in "crm" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"

    # 16. Restoring the membership allows again.
    When "user-bidzina" is added to group "the group" in "crm" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is allowed

    # 17 and 18. The product is switched off for the organization: denied, with the reason that
    # names the subscription rather than the grant, because the grant is still there.
    Given the Platform Administrator is signed in
    When product "crm" is disabled for organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is denied
    And the reason is "product_not_enabled_for_organization"

    # The configuration survived the switch: re-enabling restores exactly what was configured.
    When product "crm" is enabled for organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "the assignment"

    # Throughout, the same identity: the token requested at the start still says the same thing.
    When a development token is requested for "user-bidzina"
    Then the request succeeds
    And the token carries no roles and no permissions

  Scenario: The administrative read agrees with every step of the decision
    Given the organization administrator of "org-a" is signed in
    And a custom role "Lifecycle Reader" exists in "crm" of "org-a" with permissions "crm.customer.read"
    And a group "Lifecycle Readers" exists in "crm" of "org-a"
    And role "the role" is assigned to group "the group" in "crm" of "org-a"
    And "user-bidzina" is a member of group "the group" in "crm" of "org-a"
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the request succeeds
    And the configured permissions are "crm.customer.read"
    And the effective permissions are "crm.customer.read"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed

    # Switching the product off keeps the configuration and empties what is effective.
    Given the Platform Administrator is signed in
    When product "crm" is disabled for organization "org-a"
    Then the request succeeds
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the request succeeds
    And the configured permissions are "crm.customer.read"
    And permission "crm.customer.read" is configured but not effective because "product_not_enabled_for_organization"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "product_not_enabled_for_organization"
    When product "crm" is enabled for organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed

Feature: Users receive access only through groups
  There is no user-to-role relationship and no user-to-permission relationship anywhere in the
  model. A user holds something because a group they are in carries a role that carries it, and
  there is no other route.

  That is why an administrator who wants to give one person one permission creates a group of
  one: the model has no individual exception to reach for, and these scenarios show that the
  absence is real rather than merely undocumented.

  Background:
    Given the organization administrator of "org-a" is signed in

  Scenario: The API offers no way to give a user a role directly
    # Roles are addressed under /roles and joined to groups under /groups/{id}/roles. There is no
    # /users/{id}/roles, and asking for one is not a route this service has.
    When a custom role "Desk" is created in "crm" of "org-a" as "$role"
    Then the request answers HTTP 201
    When a role is assigned directly to user "user-bidzina" in "crm" of "org-a"
    Then the request is refused with HTTP 404
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"

  Scenario: The API offers no way to give a user a permission directly
    When a permission is attached directly to user "user-bidzina" in "crm" of "org-a"
    Then the request is refused with HTTP 404
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"

  Scenario: The API offers no way to give a group a permission directly
    # A group holds roles, never permission keys. Permissions reach a group only through the role
    # an assignment names.
    Given a group "Desk" exists in "crm" of "org-a" as "$group"
    When a permission is attached directly to group "$group" in "crm" of "org-a"
    Then the request is refused with HTTP 404
    When group "$group" is read in "crm" of "org-a"
    Then the group holds no roles

  Scenario: A user in no group holds nothing, however much the organization has
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the request succeeds
    And nothing is held
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    And no assignment is reported

  Scenario: The whole chain, one link at a time, and nothing works until the last one
    # Each step adds exactly one relationship. Only the last makes the decision flip.
    Given a custom role "Desk" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$role"
    # 6. A role exists and its creator holds nothing by virtue of creating it.
    When a gateway asks whether "user-keti" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied

    # 7. A group with no assignment grants nothing.
    Given a group "Desk" exists in "crm" of "org-a" as "$group"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"

    # 8. A member of that still-empty group holds nothing either.
    Given "user-bidzina" is a member of group "$group" in "crm" of "org-a"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    And no assignment is reported

    # 9. The assignment is what finally joins the two halves.
    When role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    Then the request answers HTTP 201
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"

    # 10. And removing the membership takes it away again.
    When "user-bidzina" is removed from group "$group" in "crm" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"

  Scenario: A group of one is a perfectly ordinary group
    # The model has no individual exception, so this is how one person gets one permission.
    Given a custom role "Sole Editor" exists in "crm" of "org-a" with permissions "crm.customer.update" as "$role"
    And a group "Sole Editor" exists in "crm" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "crm" of "org-a"
    When group "$group" is read in "crm" of "org-a"
    Then the group has members "user-bidzina"
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"
    # And nobody else is carried along by it.
    When a gateway asks whether "user-tamar" may "crm.customer.update" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"

  Scenario: Creating a role grants its creator nothing
    When a custom role "Powerful" is created in "crm" of "org-a" with permissions "crm.customer.read, crm.customer.update"
    Then the request answers HTTP 201
    When the effective access of "user-keti" in "crm" of "org-a" is read
    Then nothing is held
    When a gateway asks whether "user-keti" may "crm.customer.update" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"

  Scenario: Creating a group and an assignment grants the creator nothing either
    Given a custom role "Powerful" exists in "crm" of "org-a" with permissions "crm.customer.update" as "$role"
    And a group "Powerful" exists in "crm" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    When a gateway asks whether "user-keti" may "crm.customer.update" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    # And the administrator cannot put themselves in to fix that.
    When "user-keti" is added to group "$group" in "crm" of "org-a"
    Then the request is refused with HTTP 403
    And the message mentions "cannot add themselves"

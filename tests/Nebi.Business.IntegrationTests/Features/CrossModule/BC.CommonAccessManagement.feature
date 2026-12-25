Feature: Common access management, independently in every product
  Groups, memberships, roles, permissions and assignments are the same five parts in HR, Tikito,
  Chat and CRM, each served by its own module and its own routes. These outlines run the same
  story through each product, so that nothing proved for one is assumed for another. The
  probe key is the product's own unscoped key, so that holding it needs no reach.

  Scenario Outline: A group is created, renamed, listed, read and deleted in <product>
    Given the organization administrator of "org-a" is signed in
    When a group "Common desk" is created in "<product>" of "org-a" as "$group"
    Then the request answers HTTP 201
    When a group "Common desk" is created in "<product>" of "org-a"
    Then the request is refused with HTTP 409
    When group "$group" is renamed to "Common desk renamed" in "<product>" of "org-a"
    Then the request succeeds
    When group "$group" is read in "<product>" of "org-a"
    Then the group is named "Common desk renamed"
    And the group has no members
    And the group holds no roles
    When the groups of "<product>" in "org-a" are listed
    Then the listed groups include "$group"
    When group "$group" is deleted in "<product>" of "org-a"
    Then the request answers HTTP 204
    When group "$group" is deleted in "<product>" of "org-a"
    Then the request is refused with HTTP 404
    When the groups of "<product>" in "org-a" are listed
    Then the listed groups do not include "$group"

    Examples:
      | product |
      | hr      |
      | tikito  |
      | chat    |
      | crm     |

  Scenario Outline: Membership of a group in <product> is added once, listed, and removed once
    Given the organization administrator of "org-a" is signed in
    And a group "Common members" exists in "<product>" of "org-a" as "$group"
    When "user-bidzina" is added to group "$group" in "<product>" of "org-a"
    Then the request answers HTTP 204
    When "user-bidzina" is added to group "$group" in "<product>" of "org-a"
    Then the request is refused with HTTP 409
    When the members of group "$group" in "<product>" of "org-a" are listed
    Then the listed members include "user-bidzina"
    # A disabled account and a member of another organization cannot be put into the group.
    When "user-ana" is added to group "$group" in "<product>" of "org-a"
    Then the request is refused with HTTP 400
    When "user-mariam" is added to group "$group" in "<product>" of "org-a"
    Then the request is refused with HTTP 400
    When "user-bidzina" is removed from group "$group" in "<product>" of "org-a"
    Then the request answers HTTP 204
    When "user-bidzina" is removed from group "$group" in "<product>" of "org-a"
    Then the request is refused with HTTP 404
    When group "$group" is read in "<product>" of "org-a"
    Then the group has no members

    Examples:
      | product |
      | hr      |
      | tikito  |
      | chat    |
      | crm     |

  Scenario Outline: A custom role in <product> is created, given and relieved of a permission, renamed and deleted
    Given the organization administrator of "org-a" is signed in
    When a custom role "Common role" is created in "<product>" of "org-a" as "$role"
    Then the request answers HTTP 201
    When role "$role" is read in "<product>" of "org-a"
    Then the role is a "Custom" role
    And the role carries no permissions
    And the role belongs to organization "org-a"
    When permission "<key>" is attached to role "$role" in "<product>" of "org-a"
    Then the request answers HTTP 204
    When permission "<key>" is attached to role "$role" in "<product>" of "org-a"
    Then the request is refused with HTTP 409
    When permission "<foreignKey>" is attached to role "$role" in "<product>" of "org-a"
    Then the request is refused with HTTP 400
    When permission "no.such.key" is attached to role "$role" in "<product>" of "org-a"
    Then the request is refused with HTTP 404
    When role "$role" is read in "<product>" of "org-a"
    Then the role carries permissions "<key>"
    And every permission of the role is in the catalog of "<product>" in "org-a"
    When role "$role" is renamed to "Common role renamed" in "<product>" of "org-a"
    Then the request succeeds
    When role "$role" is read in "<product>" of "org-a"
    Then the role is named "Common role renamed"
    When permission "<key>" is removed from role "$role" in "<product>" of "org-a"
    Then the request answers HTTP 204
    When permission "<key>" is removed from role "$role" in "<product>" of "org-a"
    Then the request is refused with HTTP 404
    When role "$role" is deleted in "<product>" of "org-a"
    Then the request answers HTTP 204
    When role "$role" is read in "<product>" of "org-a"
    Then the request is refused with HTTP 404

    Examples:
      | product | key                 | foreignKey          |
      | hr      | hr.profile.read     | crm.customer.read   |
      | tikito  | tikito.report.read  | hr.profile.read     |
      | chat    | chat.message.send   | tikito.report.read  |
      | crm     | crm.customer.read   | chat.message.send   |

  Scenario Outline: An assignment in <product> is the only way a role reaches a group, and it is removed as one piece
    Given the organization administrator of "org-a" is signed in
    And a custom role "Common holder" exists in "<product>" of "org-a" with permissions "<key>" as "$role"
    And a group "Common holders" exists in "<product>" of "org-a" as "$group"
    And "user-bidzina" is a member of group "$group" in "<product>" of "org-a"
    When a gateway asks whether "user-bidzina" may "<key>" in "<product>" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When role "$role" is assigned to group "$group" in "<product>" of "org-a" as "$assignment"
    Then the request answers HTTP 201
    When role "$role" is assigned to group "$group" in "<product>" of "org-a"
    Then the request is refused with HTTP 409
    When a gateway asks whether "user-bidzina" may "<key>" in "<product>" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"
    When group "$group" is read in "<product>" of "org-a"
    Then the group holds roles "$role"
    # A role that is assigned cannot be deleted; the assignment must go first.
    When role "$role" is deleted in "<product>" of "org-a"
    Then the request is refused with HTTP 409
    When role "$role" is unassigned from group "$group" in "<product>" of "org-a"
    Then the request answers HTTP 204
    When role "$role" is unassigned from group "$group" in "<product>" of "org-a"
    Then the request is refused with HTTP 404
    When a gateway asks whether "user-bidzina" may "<key>" in "<product>" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When role "$role" is deleted in "<product>" of "org-a"
    Then the request answers HTTP 204

    Examples:
      | product | key                |
      | hr      | hr.profile.read    |
      | tikito  | tikito.report.read |
      | chat    | chat.message.send  |
      | crm     | crm.customer.read  |

  Scenario Outline: In <product> there is no way to give a user a role or a permission directly, nor a group a permission
    Given the organization administrator of "org-a" is signed in
    And a custom role "Common direct" exists in "<product>" of "org-a" with permissions "<key>" as "$role"
    And a group "Common direct" exists in "<product>" of "org-a" as "$group"
    When a role is assigned directly to user "user-bidzina" in "<product>" of "org-a"
    Then the request is refused with HTTP 404
    When a permission is attached directly to user "user-bidzina" in "<product>" of "org-a"
    Then the request is refused with HTTP 404
    When a permission is attached directly to group "$group" in "<product>" of "org-a"
    Then the request is refused with HTTP 404
    When a gateway asks whether "user-bidzina" may "<key>" in "<product>" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When group "$group" is read in "<product>" of "org-a"
    Then the group holds no roles
    # The administrator who built all of this holds none of it.
    When a gateway asks whether "user-keti" may "<key>" in "<product>" of "org-a"
    Then access is denied
    And the reason is "no_grant"

    Examples:
      | product | key                |
      | hr      | hr.profile.read    |
      | tikito  | tikito.report.read |
      | chat    | chat.message.send  |
      | crm     | crm.customer.read  |

  Scenario Outline: The configuration of <product> in org-a is invisible to and untouchable by another organization's administrator
    Given the organization administrator of "org-a" is signed in
    And a custom role "Common isolated" exists in "<product>" of "org-a" as "$role"
    And a group "Common isolated" exists in "<product>" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "<product>" of "org-a" as "$assignment"
    Given the organization administrator of "org-b" is signed in
    When role "$role" is read in "<product>" of "org-a"
    Then the request is refused with HTTP 403
    When group "$group" is read in "<product>" of "org-a"
    Then the request is refused with HTTP 403
    When "user-mariam" is added to group "$group" in "<product>" of "org-a"
    Then the request is refused with HTTP 403
    When role "$role" is unassigned from group "$group" in "<product>" of "org-a"
    Then the request is refused with HTTP 403
    When group "$group" is deleted in "<product>" of "org-a"
    Then the request is refused with HTTP 403
    Given the organization administrator of "org-a" is signed in
    When group "$group" is read in "<product>" of "org-a"
    Then the group holds roles "$role"

    Examples:
      | product |
      | hr      |
      | tikito  |
      | chat    |
      | crm     |

Feature: The organization lifecycle in the audit trail
  Creating an organization, renaming it and switching it off and on are platform operations, and
  each one is recorded against the administrator who performed it.

  They are filed under the organization they affect — not the actor's, because a platform
  administrator has none — and under the access product, which is the one every organization has.

  Background:
    Given the Platform Administrator is signed in

  Scenario: Creating an organization is recorded
    When an organization named "Nebi Delta" is created
    Then the request answers HTTP 201
    When the audit of "access" in "the organization" is read
    Then the request succeeds
    And the audit contains one record where:
      | Property       | Value                |
      | action         | organization.created |
      | actorId        | user-platform        |
      | organizationId | the organization     |
      | productId      | access               |
      | entityType     | Organization         |
      | entityId       | the organization     |
      | newValue       | Nebi Delta           |

  Scenario: Renaming an organization is recorded with both names
    When an organization named "Nebi Delta" is created
    And organization "the organization" is renamed to "Nebi Delta Group"
    Then the request succeeds
    When the audit of "access" in "the organization" is read
    Then the audit contains one record where:
      | Property       | Value                |
      | action         | organization.updated |
      | actorId        | user-platform        |
      | organizationId | the organization     |
      | entityType     | Organization         |
      | entityId       | the organization     |
      | previousValue  | Nebi Delta           |
      | newValue       | Nebi Delta Group     |
    When organization "the organization" is read
    Then the organization is "Active"

  Scenario: Deactivating and reactivating an organization are recorded with both statuses
    When organization "org-a" is deactivated
    And organization "org-a" is activated
    And the audit of "access" in "org-a" is read
    Then the request succeeds
    And the audit contains one record where:
      | Property       | Value                 |
      | action         | organization.disabled |
      | actorId        | user-platform         |
      | organizationId | org-a                 |
      | productId      | access                |
      | entityType     | Organization          |
      | entityId       | org-a                 |
      | previousValue  | Active                |
      | newValue       | Disabled              |
    And the audit contains one record where:
      | Property      | Value                |
      | action        | organization.enabled |
      | actorId       | user-platform        |
      | entityId      | org-a                |
      | previousValue | Disabled             |
      | newValue      | Active               |

  Scenario: The whole lifecycle of one organization reads as one story
    When an organization named "Nebi Delta" is created
    And organization "the organization" is renamed to "Nebi Delta Group"
    And organization "the organization" is deactivated
    And organization "the organization" is activated
    And the audit of "access" in "the organization" is read
    Then the audit contains exactly 1 record with action "organization.created"
    And the audit contains exactly 1 record with action "organization.updated"
    And the audit contains exactly 1 record with action "organization.disabled"
    And the audit contains exactly 1 record with action "organization.enabled"

  Scenario: One organization's lifecycle does not appear in another's audit
    When an organization named "Nebi Delta" is created
    And organization "the organization" is deactivated
    And the audit of "access" in "org-a" is read
    Then the request succeeds
    And the audit contains no record with action "organization.created"
    And the audit contains no record with action "organization.disabled"
    # And org-a's own history is intact.
    When product "crm" is disabled for organization "org-a"
    And the audit of "crm" in "org-a" is read
    Then the audit contains one record where:
      | Property       | Value                         |
      | action         | organization.product.disabled |
      | organizationId | org-a                         |

  Scenario: A refused organization operation writes nothing
    Given the organization administrator of "org-a" is signed in
    When an organization named "Not allowed" is created
    Then the request is refused with HTTP 403
    When organization "org-a" is deactivated
    Then the request is refused with HTTP 403
    Given the Platform Administrator is signed in
    When the audit of "access" in "org-a" is read
    Then the request succeeds
    And the audit contains no record with action "organization.created"
    And the audit contains no record with action "organization.disabled"

  Scenario: Appointing an administrator of a new organization is recorded against that organization
    When an organization named "Nebi Delta" is created
    And product "crm" is enabled for organization "the organization"
    Then the request succeeds
    When the audit of "crm" in "the organization" is read
    Then the audit contains one record where:
      | Property       | Value                        |
      | action         | organization.product.enabled |
      | actorId        | user-platform                |
      | organizationId | the organization             |
      | productId      | crm                          |
      | entityType     | OrganizationProduct          |
      | newValue       | Active                       |

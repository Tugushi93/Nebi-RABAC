Feature: The administrative audit trail
  Every administrative change is recorded against the actor who made it, in the organization and
  product it touched, naming the entity and what changed about it.

  Each assertion below matches one record on all of its properties at once. Matching them
  separately would pass when the action came from one record and the actor from another, which is
  precisely the agreement an audit trail exists to prove.

  Background:
    Given the organization administrator of "org-a" is signed in

  Scenario: Creating, renaming and deleting a group is recorded
    Given a group "Audited desk" exists in "crm" of "org-a" as "$group"
    When group "$group" is renamed to "Renamed desk" in "crm" of "org-a"
    And group "$group" is deleted in "crm" of "org-a"
    And the audit of "crm" in "org-a" is read
    Then the request succeeds
    And the audit contains one record where:
      | Property       | Value       |
      | action         | group.created |
      | actorId        | user-keti   |
      | organizationId | org-a       |
      | productId      | crm         |
      | entityType     | Group       |
      | entityId       | $group      |
    And the audit contains one record where:
      | Property   | Value        |
      | action     | group.updated |
      | actorId    | user-keti    |
      | entityId   | $group       |
      | newValue   | Renamed desk |
    And the audit contains one record where:
      | Property   | Value         |
      | action     | group.deleted |
      | actorId    | user-keti     |
      | entityId   | $group        |

  Scenario: Adding and removing a member is recorded with the user
    Given a group "Audited desk" exists in "crm" of "org-a" as "$group"
    When "user-bidzina" is added to group "$group" in "crm" of "org-a"
    And "user-bidzina" is removed from group "$group" in "crm" of "org-a"
    And the audit of "crm" in "org-a" is read
    Then the audit contains one record where:
      | Property   | Value              |
      | action     | group.member.added |
      | actorId    | user-keti          |
      | entityType | GroupMembership          |
      | entityId   | $group             |
      | newValue   | user-bidzina       |
    And the audit contains one record where:
      | Property      | Value                |
      | action        | group.member.removed |
      | actorId       | user-keti            |
      | entityId      | $group               |
      | previousValue | user-bidzina         |

  Scenario: Creating, renaming and deleting a role is recorded
    Given a custom role "Audited role" exists in "crm" of "org-a" as "$role"
    When role "$role" is renamed to "Renamed role" in "crm" of "org-a"
    And role "$role" is deleted in "crm" of "org-a"
    And the audit of "crm" in "org-a" is read
    Then the audit contains one record where:
      | Property       | Value        |
      | action         | role.created |
      | actorId        | user-keti    |
      | organizationId | org-a        |
      | productId      | crm          |
      | entityType     | Role         |
      | entityId       | $role        |
    And the audit contains one record where:
      | Property | Value        |
      | action   | role.updated |
      | entityId | $role        |
      | newValue | Renamed role |
    And the audit contains one record where:
      | Property | Value        |
      | action   | role.deleted |
      | entityId | $role        |

  Scenario: Attaching and removing a permission is recorded with the key
    Given a custom role "Audited role" exists in "crm" of "org-a" as "$role"
    When permission "crm.customer.read" is attached to role "$role" in "crm" of "org-a"
    And permission "crm.customer.read" is removed from role "$role" in "crm" of "org-a"
    And the audit of "crm" in "org-a" is read
    Then the audit contains one record where:
      | Property   | Value                   |
      | action     | role.permission.attached |
      | actorId    | user-keti               |
      | entityId   | $role                   |
      | newValue   | crm.customer.read       |
    And the audit contains one record where:
      | Property      | Value                   |
      | action        | role.permission.removed |
      | entityId      | $role                   |
      | previousValue | crm.customer.read       |

  Scenario: Creating and removing an assignment is recorded
    Given a custom role "Audited role" exists in "crm" of "org-a" as "$role"
    And a group "Audited desk" exists in "crm" of "org-a" as "$group"
    When role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    And role "$role" is unassigned from group "$group" in "crm" of "org-a"
    And the audit of "crm" in "org-a" is read
    Then the audit contains one record where:
      | Property       | Value         |
      | action         | assignment.created |
      | actorId        | user-keti     |
      | organizationId | org-a         |
      | productId      | crm           |
      | entityType     | Assignment     |
      | entityId       | $assignment        |
    And the audit contains one record where:
      | Property | Value         |
      | action   | assignment.removed |
      | entityId | $assignment        |

  Scenario: Configuring and removing scope is recorded with the rows
    Given a custom role "Audited HR" exists in "hr" of "org-a" with permissions "hr.employee.update" as "$role"
    And a group "Audited HR" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    When the scope of assignment "$assignment" is set to "DirectoryGroup" "dg-a-finance" in "org-a"
    And the scope of assignment "$assignment" in "org-a" is removed
    And the audit of "hr" in "org-a" is read
    Then the audit contains one record where:
      | Property       | Value                       |
      | action         | assignment.scope.configured      |
      | actorId        | user-keti                   |
      | organizationId | org-a                       |
      | productId      | hr                          |
      | entityType     | AssignmentScope             |
      | entityId       | $assignment                      |
      | previousValue  | (none)                      |
      | newValue       | DirectoryGroup:dg-a-finance |
    And the audit contains one record where:
      | Property      | Value                       |
      | action        | assignment.scope.removed         |
      | entityId      | $assignment                      |
      | previousValue | DirectoryGroup:dg-a-finance |

  Scenario: Enabling and disabling a product for an organization is recorded
    Given the Platform Administrator is signed in
    When product "crm" is disabled for organization "org-a"
    And product "crm" is enabled for organization "org-a"
    And the audit of "crm" in "org-a" is read
    Then the audit contains one record where:
      | Property       | Value                         |
      | action         | organization.product.disabled |
      | actorId        | user-platform                 |
      | organizationId | org-a                         |
      | productId      | crm                           |
      | entityType     | OrganizationProduct           |
      | entityId       | org-a -> crm                  |
      | previousValue  | Active                        |
      | newValue       | Disabled                      |
    And the audit contains one record where:
      | Property      | Value                        |
      | action        | organization.product.enabled |
      | actorId       | user-platform                |
      | entityId      | org-a -> crm                 |
      | previousValue | Disabled                     |
      | newValue      | Active                       |

  Scenario: Appointing and revoking an organization administrator is recorded
    Given the Platform Administrator is signed in
    When "user-tamar" is appointed administrator of organization "org-a"
    And the administrator role of "user-tamar" in organization "org-a" is revoked
    And the audit of "access" in "org-a" is read
    Then the request succeeds
    And the audit contains one record where:
      | Property       | Value                               |
      | action         | organization.administrator.assigned |
      | actorId        | user-platform                       |
      | organizationId | org-a                               |
      | productId      | access                              |
      | entityType     | GroupMembership                           |
      | newValue       | user-tamar                          |
    And the audit contains one record where:
      | Property      | Value                              |
      | action        | organization.administrator.revoked |
      | actorId       | user-platform                      |
      | previousValue | user-tamar                         |

  Scenario: The actor is taken from the token and never from the request
    # Two administrators, one organization. Each change is filed against whoever actually made it.
    Given the Platform Administrator is signed in
    And "user-tamar" is appointed administrator of organization "org-a"
    Given "user-tamar" is signed in
    And a group "Tamar's desk" exists in "crm" of "org-a" as "$tamarGroup"
    Given the organization administrator of "org-a" is signed in
    And a group "Keti's desk" exists in "crm" of "org-a" as "$ketiGroup"
    When the audit of "crm" in "org-a" is read
    Then the audit contains one record where:
      | Property | Value         |
      | action   | group.created |
      | actorId  | user-tamar    |
      | entityId | $tamarGroup   |
    And the audit contains one record where:
      | Property | Value         |
      | action   | group.created |
      | actorId  | user-keti     |
      | entityId | $ketiGroup    |

  Scenario: A refused change writes no audit record
    Given "user-bidzina" is signed in
    When a group "Intruder" is created in "crm" of "org-a"
    Then the request is refused with HTTP 403
    Given the organization administrator of "org-a" is signed in
    When the audit of "crm" in "org-a" is read
    Then the request succeeds
    And the audit contains no record with action "group.created"

  Scenario: The audit of one organization does not show another organization's changes
    Given a group "Only in A" exists in "crm" of "org-a" as "$group"
    Given the organization administrator of "org-b" is signed in
    When the audit of "crm" in "org-b" is read
    Then the request succeeds
    And the audit contains no record with action "group.created"

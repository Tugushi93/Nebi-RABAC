Feature: Standard RBAC lifecycle
  Access built from nothing, exercised, revoked and restored — with one unchanged user identity
  throughout.

  The point is not that each endpoint works. It is that every authorization decision reads the
  current configuration: no token is reissued after any change, nothing is cached, and an assignment or
  a revocation is in force on the very next decision.

  Scenario: Granting and revoking CRM access end to end
    # 1. An active user of org-a who holds nothing in CRM.
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the request succeeds
    And nothing is held

    # 2. Authorization is denied before anything is configured.
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    And no assignment is reported

    # 3 to 5. The administrator builds the access out of ordinary parts.
    When a custom role "Customer Editor" is created in "crm" of "org-a"
    Then the request answers HTTP 201
    When permission "crm.customer.update" is attached to role "the role" in "crm" of "org-a"
    Then the request answers HTTP 204

    # 6 and 7. A group, and the assignment that joins it to the role.
    When a group "Customer Editors" is created in "crm" of "org-a"
    Then the request answers HTTP 201
    When role "the role" is assigned to group "the group" in "crm" of "org-a"
    Then the request answers HTTP 201

    # Still denied: everything exists except the link to a person.
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"

    # 8 and 9. Membership is the only way a user comes to hold anything.
    When "user-bidzina" is added to group "the group" in "crm" of "org-a"
    Then the request answers HTTP 204

    # 10. Allowed, through the assignment this scenario created.
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is allowed
    And the reason is "allowed"
    And access is granted through assignment "the assignment"

    # The administrative read agrees with the decision.
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the effective permissions are "crm.customer.update"

    # 11 and 12. Removing the permission denies immediately. The assignment still exists and carries
    # nothing, which is why no assignment is reported.
    When permission "crm.customer.update" is removed from role "the role" in "crm" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    And no assignment is reported

    # 13 and 14. Restoring it allows again, with no token reissued anywhere.
    When permission "crm.customer.update" is attached to role "the role" in "crm" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "the assignment"

    # 15 and 16. Removing the membership revokes just as immediately.
    When "user-bidzina" is removed from group "the group" in "crm" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"

  Scenario: Removing the assignment revokes every permission it carried
    Given the organization administrator of "org-a" is signed in
    And a custom role "Customer Editor" exists in "crm" of "org-a" with permissions "crm.customer.read, crm.customer.update"
    And a group "Customer Editors" exists in "crm" of "org-a"
    And role "the role" is assigned to group "the group" in "crm" of "org-a"
    And "user-bidzina" is a member of group "the group" in "crm" of "org-a"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    When role "the role" is unassigned from group "the group" in "crm" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is denied

  Scenario: A seeded permission held through two assignments survives losing one of them
    # user-dato is in both grp-a-crm-admins and grp-a-crm-operators, and both roles carry
    # crm.customer.list.
    Given the organization administrator of "org-a" is signed in
    When a gateway asks whether "user-dato" may "crm.customer.list" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "assignment-a-crm-admin, assignment-a-crm-operator"
    When permission "crm.customer.list" is removed from role "role-a-crm-operator" in "crm" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-dato" may "crm.customer.list" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "assignment-a-crm-admin"
    When permission "crm.customer.list" is removed from role "role-a-crm-administrator" in "crm" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-dato" may "crm.customer.list" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"

  Scenario: Administrative changes are audited against the actor who made them
    Given the organization administrator of "org-a" is signed in
    And a group "Audited" exists in "crm" of "org-a"
    When the audit of "crm" in "org-a" is read
    Then the request succeeds
    And the audit records an action "group.created" by "user-keti"
    And the audit targets organization "org-a"

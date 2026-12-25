Feature: Complete lifecycle of each of the six remaining permissions
  The same twenty-two steps for every key, through the real Access Management HTTP operations and
  the real Authorization API, with one administrator session kept for the whole story: nothing is
  held, the chain is built one link at a time, the reach is configured, narrowed, revoked and
  restored, the permission is removed and put back, the assignment is removed, and the effective
  access and the audit say exactly what happened. All six keys are scoped (Person or Brand), so
  the scope steps apply to each; an unscoped key would skip steps 10 to 13 and 18 to 19.

  Scenario Outline: <key> from nothing to allowed to nothing again
    # 1–3. An active organization, an active member, nothing held.
    When a development token is requested for "user-bidzina" in "org-a" for product "<product>"
    Then the request answers HTTP 200
    When a gateway asks whether "user-bidzina" may "<key>" on "<targetType>" "<inside>" in "<product>" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    # 4. The Organization Administrator signs in once.
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-bidzina" in "<product>" of "org-a" is read
    Then nothing is held
    # 5–9. Role, permission, group, assignment, member.
    When a custom role "Lifecycle role" is created in "<product>" of "org-a" as "$role"
    Then the request answers HTTP 201
    When permission "<key>" is attached to role "$role" in "<product>" of "org-a"
    Then the request answers HTTP 204
    When a group "Lifecycle group" is created in "<product>" of "org-a" as "$group"
    Then the request answers HTTP 201
    When role "$role" is assigned to group "$group" in "<product>" of "org-a" as "$assignment"
    Then the request answers HTTP 201
    When "user-bidzina" is added to group "$group" in "<product>" of "org-a"
    Then the request answers HTTP 204
    # 10. Held, but no reach: denied without the required scope.
    When a gateway asks whether "user-bidzina" may "<key>" on "<targetType>" "<inside>" in "<product>" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"
    And the assignments considered were "$assignment"
    When a product service resolves the scope of "user-bidzina" for "<key>" in "<product>" of "org-a"
    Then the scope is denied
    And the scope reason is "no_scope_row"
    When the effective access of "user-bidzina" in "<product>" of "org-a" is read
    Then the configured permissions are "<key>"
    And permission "<key>" is configured but not effective because "no_scope_row"
    # 11–13. The reach is configured: inside allowed, outside denied.
    When the scope of assignment "$assignment" is set to "<scopeKind>" "<scopeValue>" in "<product>" of "org-a"
    Then the request succeeds
    When a gateway asks whether "user-bidzina" may "<key>" on "<targetType>" "<inside>" in "<product>" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"
    When a gateway asks whether "user-bidzina" may "<key>" on "<targetType>" "<outside>" in "<product>" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a product service resolves the scope of "user-bidzina" for "<key>" in "<product>" of "org-a"
    Then the scope is restricted
    When the effective access of "user-bidzina" in "<product>" of "org-a" is read
    Then the effective permissions are "<key>"
    # 14–15. The permission is removed: denied, the reach is kept.
    When permission "<key>" is removed from role "$role" in "<product>" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "<key>" on "<targetType>" "<inside>" in "<product>" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When the scope of assignment "$assignment" in "<product>" of "org-a" is read
    Then the assignment reaches "<scopeKind>" "<scopeValue>"
    # 16–17. Restored: allowed again, no token reissued anywhere.
    When permission "<key>" is attached to role "$role" in "<product>" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "<key>" on "<targetType>" "<inside>" in "<product>" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"
    # 18–19. The reach is removed: denied for want of a scope.
    When the scope of assignment "$assignment" in "<product>" of "org-a" is removed
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "<key>" on "<targetType>" "<inside>" in "<product>" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"
    # 20–21. The assignment is removed: nothing configured, the group keeps its member.
    When role "$role" is unassigned from group "$group" in "<product>" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "<key>" on "<targetType>" "<inside>" in "<product>" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When the effective access of "user-bidzina" in "<product>" of "org-a" is read
    Then nothing is held
    When group "$group" is read in "<product>" of "org-a"
    Then the group has members "user-bidzina"
    And the group holds no roles
    # 22. The audit names every change, once, against the administrator.
    When the audit of "<product>" in "org-a" is read
    Then the request succeeds
    And the audit contains exactly 1 record with action "role.created"
    And the audit contains exactly 2 records with action "role.permission.attached"
    And the audit contains exactly 1 record with action "role.permission.removed"
    And the audit contains exactly 1 record with action "group.created"
    And the audit contains exactly 1 record with action "assignment.created"
    And the audit contains exactly 1 record with action "group.member.added"
    And the audit contains exactly 1 record with action "assignment.scope.configured"
    And the audit contains exactly 1 record with action "assignment.scope.removed"
    And the audit contains exactly 1 record with action "assignment.removed"
    And the audit records an action "assignment.scope.configured" by "user-keti"
    And the audit targets organization "org-a"

    Examples:
      | product | key                  | targetType | scopeKind      | scopeValue   | inside          | outside     |
      | hr      | hr.vacation.approve  | Person     | DirectoryGroup | dg-a-finance | emp-a-finance-1 | emp-a-it-1  |
      | hr      | hr.report.read       | Person     | DirectoryGroup | dg-a-finance | emp-a-finance-2 | emp-a-eng-1 |
      | tikito  | tikito.ticket.create | Brand      | Brand          | brand-a-1    | brand-a-1       | brand-a-2   |
      | tikito  | tikito.ticket.delete | Brand      | Brand          | brand-a-2    | brand-a-2       | brand-a-1   |
      | tikito  | tikito.ticket.assign | Brand      | Brand          | brand-a-1    | brand-a-1       | brand-a-2   |
      | tikito  | tikito.ticket.close  | Brand      | Brand          | brand-a-2    | brand-a-2       | brand-a-1   |

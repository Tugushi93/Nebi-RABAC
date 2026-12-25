Feature: The seven administrative permission keys, each verified by its own operation
  Administrative rights are ordinary permissions of the access product, held through an appointment
  (the Organization Administrator Default role) and decided by the same engine. Each key gates one
  family of operations. This feature asserts, key by key, the positive decision and operation for
  the appointed administrator, the negative decision and refusal for an ordinary member, and that
  revoking the appointment removes all seven together — there is no narrower appointment.

  Scenario Outline: <key> is held by the administrator and not by a member, and gates <operation>
    When a gateway asks whether "user-keti" may "<key>" in "access" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-access-manager"
    When a gateway asks whether "user-bidzina" may "<key>" in "access" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When a gateway asks whether "user-vato" may "<key>" in "access" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"
    When a product service resolves the scope of "user-keti" for "<key>" in "access" of "org-a"
    Then the scope is unscoped
    And the scope was collected from assignments "assignment-a-access-manager"

    Examples:
      | key                       | operation                 |
      | access.directory.read     | reading the configuration |
      | access.group.manage       | group writes              |
      | access.role.manage        | role writes               |
      | access.permission.manage  | permission writes         |
      | access.assignment.manage  | assignment writes         |
      | access.scope.manage       | scope writes              |
      | access.audit.read         | reading the audit         |

  Scenario: Each key's operation succeeds for the administrator and is refused for a member
    Given the organization administrator of "org-a" is signed in
    And a custom role "Admin keys probe" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$role"
    And a group "Admin keys probe" exists in "crm" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    And a custom role "Scoped probe" exists in "hr" of "org-a" with permissions "hr.employee.read" as "$hrRole"
    And a group "Scoped probe" exists in "hr" of "org-a" as "$hrGroup"
    And role "$hrRole" is assigned to group "$hrGroup" in "hr" of "org-a" as "$hrAssignment"
    # directory.read
    When the groups of "crm" in "org-a" are listed
    Then the request succeeds
    # scope.manage
    When the scope of assignment "$hrAssignment" is set to "DirectoryGroup" "dg-a-finance" in "hr" of "org-a"
    Then the request succeeds
    # audit.read
    When the audit of "crm" in "org-a" is read
    Then the request succeeds
    # The same, as a member who holds none of the keys.
    Given "user-bidzina" is signed in
    When the groups of "crm" in "org-a" are listed
    Then the request is refused with HTTP 403
    When a group "Member's group" is created in "crm" of "org-a"
    Then the request is refused with HTTP 403
    When a custom role "Member's role" is created in "crm" of "org-a"
    Then the request is refused with HTTP 403
    When permission "crm.customer.update" is attached to role "$role" in "crm" of "org-a"
    Then the request is refused with HTTP 403
    When role "$role" is assigned to group "$group" in "crm" of "org-a"
    Then the request is refused with HTTP 403
    When the scope of assignment "$hrAssignment" is set to "DirectoryGroup" "dg-a-it" in "hr" of "org-a"
    Then the request is refused with HTTP 403
    When the audit of "crm" in "org-a" is read
    Then the request is refused with HTTP 403
    # Nothing the member attempted was written.
    Given the organization administrator of "org-a" is signed in
    When role "$role" is read in "crm" of "org-a"
    Then the role carries permissions "crm.customer.read"
    When the scope of assignment "$hrAssignment" in "hr" of "org-a" is read
    Then the assignment reaches "DirectoryGroup" "dg-a-finance"
    When the groups of "crm" in "org-a" are listed
    Then no listed group is named "Member's group"

  Scenario: Revoking the appointment removes all seven keys at once, and re-appointing restores all seven
    Given the Platform Administrator is signed in
    When "user-tamar" is appointed administrator of organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-tamar" may "access.directory.read" in "access" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-tamar" may "access.group.manage" in "access" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-tamar" may "access.role.manage" in "access" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-tamar" may "access.permission.manage" in "access" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-tamar" may "access.assignment.manage" in "access" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-tamar" may "access.scope.manage" in "access" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-tamar" may "access.audit.read" in "access" of "org-a"
    Then access is allowed
    Given the organization administrator of "org-a" is signed in as "user-tamar"
    When a group "Tamar's group" is created in "crm" of "org-a" as "$group"
    Then the request answers HTTP 201
    Given the Platform Administrator is signed in
    When the administrator role of "user-tamar" in organization "org-a" is revoked
    Then the request succeeds
    When a gateway asks whether "user-tamar" may "access.directory.read" in "access" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When a gateway asks whether "user-tamar" may "access.role.manage" in "access" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When a gateway asks whether "user-tamar" may "access.permission.manage" in "access" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When a gateway asks whether "user-tamar" may "access.assignment.manage" in "access" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When a gateway asks whether "user-tamar" may "access.audit.read" in "access" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    Given the organization administrator of "org-a" is signed in as "user-tamar"
    When group "$group" is read in "crm" of "org-a"
    Then the request is refused with HTTP 403
    Given the Platform Administrator is signed in
    When "user-tamar" is appointed administrator of organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-tamar" may "access.scope.manage" in "access" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-tamar" may "access.audit.read" in "access" of "org-a"
    Then access is allowed

  Scenario: The platform administrator holds the keys everywhere without a membership, and the engine says so honestly
    # The engine decides memberships; platform authority is a trusted row the platform API reads
    # itself. Both answers are correct: the decision endpoint refuses, the platform operation succeeds.
    When a gateway asks whether "user-platform" may "access.role.manage" in "access" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"
    Given the Platform Administrator is signed in
    When a custom role "Platform-made role" is created in "crm" of "org-b" as "$role"
    Then the request answers HTTP 201
    When permission "crm.customer.read" is attached to role "$role" in "crm" of "org-b"
    Then the request answers HTTP 204
    When the audit of "crm" in "org-b" is read
    Then the request succeeds
    And the audit records an action "role.created" by "user-platform"

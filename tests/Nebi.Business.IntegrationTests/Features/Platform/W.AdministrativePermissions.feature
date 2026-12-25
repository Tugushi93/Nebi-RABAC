Feature: The administrative permission keys and the two administrative tiers
  Administrative authority is itself ordinary access: an Organization Administrator holds the
  seven access.* keys through a group, a role and an assignment in the internal access product of
  one organization, provisioned by the platform tier when they are appointed.

  There are exactly two tiers. The Platform Administrator holds every key in every organization
  without belonging to any. An Organization Administrator holds every key in their own
  organization and none anywhere else. There is nothing narrower: nobody is given one key.

  Each key still gates its own operations. That is what the refusals prove: an operation refused
  to a member without authority names the one key it required, so the gate is per operation and
  not a single on/off switch.

  Scenario Outline: Each administrative key gates its own operation: held by the administrator, missing for a member
    Given the organization administrator of "org-a" is signed in
    And a group "Target desk" exists in "crm" of "org-a" as "$target"
    When <operation>
    Then the request succeeds

    Given "user-bidzina" is signed in
    When <operation>
    Then the request is refused with HTTP 403
    And the message mentions "<key>"

    Examples:
      | key                      | operation                                                                                        |
      | access.directory.read    | the roles of "crm" in "org-a" are listed                                                        |
      | access.directory.read    | the effective access of "user-nino" in "crm" of "org-a" is read                                 |
      | access.group.manage      | a group "Managed" is created in "crm" of "org-a"                                                |
      | access.group.manage      | "user-tamar" is added to group "$target" in "crm" of "org-a"                                    |
      | access.role.manage       | a custom role "Managed" is created in "crm" of "org-a"                                          |
      | access.permission.manage | permission "crm.customer.create" is attached to role "role-a-crm-operator" in "crm" of "org-a"  |
      | access.assignment.manage | role "role-a-crm-operator" is assigned to group "$target" in "crm" of "org-a"                   |
      | access.scope.manage      | the scope of assignment "assignment-a-hr-manager" is set to "DirectoryGroup" "dg-a-finance" in "org-a" |
      | access.audit.read        | the audit of "crm" in "org-a" is read                                                            |

  Scenario: An Organization Administrator holds all seven keys, and the engine says through which assignment
    # The keys are ordinary permissions of the access product, decided by the same engine as
    # anything else. Keti holds them through the seeded administrator assignment.
    When a gateway asks whether "user-keti" may "access.directory.read" in "access" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-access-manager"
    When a gateway asks whether "user-keti" may "access.group.manage" in "access" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-keti" may "access.role.manage" in "access" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-keti" may "access.permission.manage" in "access" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-keti" may "access.assignment.manage" in "access" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-keti" may "access.scope.manage" in "access" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-keti" may "access.audit.read" in "access" of "org-a"
    Then access is allowed
    # And none of them in the organization she does not belong to.
    When a gateway asks whether "user-keti" may "access.directory.read" in "access" of "org-b"
    Then access is denied
    And the reason is "organization_not_a_member"

  Scenario: An appointment grants all seven keys at once; there is no narrower appointment
    When a gateway asks whether "user-bidzina" may "access.directory.read" in "access" of "org-a"
    Then access is denied
    And the reason is "no_grant"

    Given the Platform Administrator is signed in
    When "user-bidzina" is appointed administrator of organization "org-a"
    Then the request succeeds

    When a gateway asks whether "user-bidzina" may "access.directory.read" in "access" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "access.group.manage" in "access" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "access.role.manage" in "access" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "access.permission.manage" in "access" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "access.assignment.manage" in "access" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "access.scope.manage" in "access" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "access.audit.read" in "access" of "org-a"
    Then access is allowed
    # Every operation of every enabled product is theirs on the next request, with no new token.
    Given "user-bidzina" is signed in
    When a group "Mine now" is created in "crm" of "org-a"
    Then the request answers HTTP 201
    When a custom role "Mine now" is created in "hr" of "org-a"
    Then the request answers HTTP 201
    When the audit of "tikito" in "org-a" is read
    Then the request succeeds

  Scenario: Administrative keys are held through the same chain as any other permission
    # Revoking the appointment removes the keys immediately, with no new token: the control plane
    # is protected by the data plane it configures.
    Given the Platform Administrator is signed in
    And "user-tamar" is appointed administrator of organization "org-a"
    Given "user-tamar" is signed in
    When a group "Before" is created in "crm" of "org-a"
    Then the request answers HTTP 201
    When a gateway asks whether "user-tamar" may "access.group.manage" in "access" of "org-a"
    Then access is allowed

    Given the Platform Administrator is signed in
    When the administrator role of "user-tamar" in organization "org-a" is revoked
    Then the request answers HTTP 204

    When a gateway asks whether "user-tamar" may "access.group.manage" in "access" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    And no assignment is reported
    Given "user-tamar" is signed in
    When a group "After" is created in "crm" of "org-a"
    Then the request is refused with HTTP 403
    And the message mentions "access.group.manage"
    When the roles of "crm" in "org-a" are listed
    Then the request is refused with HTTP 403
    And the message mentions "access.directory.read"

  Scenario: An administrator of one organization holds nothing in another
    # user-giorgi belongs to org-a and org-b. Appointed in org-a, he administers org-a; in org-b
    # he is an ordinary member, and a session opened there says so.
    Given the Platform Administrator is signed in
    And "user-giorgi" is appointed administrator of organization "org-a"
    Given "user-giorgi" is signed in to "org-a"
    When a group "Allowed here" is created in "crm" of "org-a"
    Then the request answers HTTP 201
    Given "user-giorgi" is signed in to "org-b"
    When a group "Not allowed there" is created in "crm" of "org-b"
    Then the request is refused with HTTP 403
    And the message mentions "access.group.manage"
    When a gateway asks whether "user-giorgi" may "access.group.manage" in "access" of "org-b"
    Then access is denied
    And the reason is "no_grant"

  Scenario: The Platform Administrator holds every key in every organization without a membership
    # Platform authority is administrative and unconditional. It is read from the platform
    # administrator table and needs no membership, no group and no role in the organization.
    Given the Platform Administrator is signed in
    When a group "Platform made this" is created in "crm" of "org-a"
    Then the request answers HTTP 201
    When a group "Platform made this too" is created in "hr" of "org-b"
    Then the request answers HTTP 201
    When the scope of assignment "assignment-b-hr-manager" in "org-b" is read
    Then the request succeeds
    When the audit of "tikito" in "org-b" is read
    Then the request succeeds
    # It confers no business permission anywhere: the engine never reads the platform table.
    When a gateway asks whether "user-platform" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"
    When a gateway asks whether "user-platform" may "access.group.manage" in "access" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"

  Scenario: An Organization Administrator cannot build a narrower administrator of their own
    # The administrative keys belong to the access product, which no product surface configures.
    # Attaching one to a business role is refused as a key of another product, and appointing is
    # a platform operation.
    Given the organization administrator of "org-a" is signed in
    And a custom role "Shadow reader" exists in "crm" of "org-a" as "$role"
    When permission "access.directory.read" is attached to role "$role" in "crm" of "org-a"
    Then the request is refused with HTTP 400
    And the message mentions "belongs to product access"
    When "user-bidzina" is appointed administrator of organization "org-a"
    Then the request is refused with HTTP 403
    And the message mentions "platform administrative authority"
    # Nothing was granted.
    Given "user-bidzina" is signed in
    When the roles of "crm" in "org-a" are listed
    Then the request is refused with HTTP 403
    And the message mentions "access.directory.read"

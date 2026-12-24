Feature: The administrative permission keys
  Administrative authority is itself ordinary access: a user holds an access.* key through a
  group, a role and an assignment in the access product of one organization.

  Each key gates its own operations. An administrator who holds one of them can do that and only
  that — which is what makes the seven keys a delegation model rather than a single on/off switch.

  The access product is platform-managed, so the Platform Administrator builds these narrow
  administrators; an Organization Administrator cannot.

  Background:
    Given the Platform Administrator is signed in
    And a group "Narrow admins" exists in "access" of "org-a" as "$adminGroup"

  Scenario: access.directory.read reads configuration and changes nothing
    Given a custom role "Reader" exists in "access" of "org-a" with permissions "access.directory.read" as "$role"
    And role "$role" is assigned to group "$adminGroup" in "access" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$adminGroup" in "access" of "org-a"
    Given "user-bidzina" is signed in
    When the roles of "crm" in "org-a" are listed
    Then the request succeeds
    When the groups of "crm" in "org-a" are listed
    Then the request succeeds
    When the effective access of "user-nino" in "crm" of "org-a" is read
    Then the request succeeds
    When a group "Intruder" is created in "crm" of "org-a"
    Then the request is refused with HTTP 403
    When a custom role "Intruder" is created in "crm" of "org-a"
    Then the request is refused with HTTP 403
    When the audit of "crm" in "org-a" is read
    Then the request is refused with HTTP 403

  Scenario: access.group.manage creates groups and manages membership, and nothing else
    Given a custom role "Group manager" exists in "access" of "org-a" with permissions "access.group.manage" as "$role"
    And role "$role" is assigned to group "$adminGroup" in "access" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$adminGroup" in "access" of "org-a"
    Given "user-bidzina" is signed in
    When a group "Managed" is created in "crm" of "org-a" as "$group"
    Then the request answers HTTP 201
    When "user-tamar" is added to group "$group" in "crm" of "org-a"
    Then the request answers HTTP 204
    When group "$group" is renamed to "Renamed" in "crm" of "org-a"
    Then the request succeeds
    # Reading is a different key.
    When the groups of "crm" in "org-a" are listed
    Then the request is refused with HTTP 403
    When a custom role "Intruder" is created in "crm" of "org-a"
    Then the request is refused with HTTP 403
    When permission "crm.customer.read" is attached to role "role-a-crm-operator" in "crm" of "org-a"
    Then the request is refused with HTTP 403

  Scenario: access.role.manage creates and deletes roles, and cannot change their permissions
    Given a custom role "Role manager" exists in "access" of "org-a" with permissions "access.role.manage" as "$role"
    And role "$role" is assigned to group "$adminGroup" in "access" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$adminGroup" in "access" of "org-a"
    Given "user-bidzina" is signed in
    When a custom role "Managed" is created in "crm" of "org-a" as "$managed"
    Then the request answers HTTP 201
    When role "$managed" is renamed to "Renamed" in "crm" of "org-a"
    Then the request succeeds
    When role "$managed" is deleted in "crm" of "org-a"
    Then the request answers HTTP 204
    # Attaching a permission is access.permission.manage, not access.role.manage.
    When permission "crm.customer.read" is attached to role "role-a-crm-operator" in "crm" of "org-a"
    Then the request is refused with HTTP 403
    When a group "Intruder" is created in "crm" of "org-a"
    Then the request is refused with HTTP 403

  Scenario: access.permission.manage changes what a role carries, and cannot create one
    Given a custom role "Permission manager" exists in "access" of "org-a" with permissions "access.permission.manage" as "$role"
    And role "$role" is assigned to group "$adminGroup" in "access" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$adminGroup" in "access" of "org-a"
    Given "user-bidzina" is signed in
    When permission "crm.customer.create" is attached to role "role-a-crm-operator" in "crm" of "org-a"
    Then the request answers HTTP 204
    When permission "crm.customer.create" is removed from role "role-a-crm-operator" in "crm" of "org-a"
    Then the request answers HTTP 204
    When a custom role "Intruder" is created in "crm" of "org-a"
    Then the request is refused with HTTP 403
    When role "role-a-crm-operator" is read in "crm" of "org-a"
    Then the request is refused with HTTP 403

  Scenario: access.assignment.manage joins roles to groups, and nothing else
    Given a custom role "Assignment manager" exists in "access" of "org-a" with permissions "access.assignment.manage" as "$role"
    And role "$role" is assigned to group "$adminGroup" in "access" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$adminGroup" in "access" of "org-a"
    And a group "Target desk" exists in "crm" of "org-a" as "$target"
    Given "user-bidzina" is signed in
    When role "role-a-crm-operator" is assigned to group "$target" in "crm" of "org-a" as "$newAssignment"
    Then the request answers HTTP 201
    When role "role-a-crm-operator" is unassigned from group "$target" in "crm" of "org-a"
    Then the request answers HTTP 204
    When "user-tamar" is added to group "$target" in "crm" of "org-a"
    Then the request is refused with HTTP 403
    When permission "crm.customer.create" is attached to role "role-a-crm-operator" in "crm" of "org-a"
    Then the request is refused with HTTP 403

  Scenario: access.scope.manage configures reach, and nothing else
    Given a custom role "Scope manager" exists in "access" of "org-a" with permissions "access.scope.manage" as "$role"
    And role "$role" is assigned to group "$adminGroup" in "access" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$adminGroup" in "access" of "org-a"
    Given "user-bidzina" is signed in
    When the scope of assignment "assignment-a-hr-manager" is set to "DirectoryGroup" "dg-a-it" in "org-a"
    Then the request succeeds
    When the scope of assignment "assignment-a-hr-manager" in "org-a" is removed
    Then the request answers HTTP 204
    # Reading the scope back is a directory read.
    When the scope of assignment "assignment-a-hr-manager" in "org-a" is read
    Then the request is refused with HTTP 403
    When role "role-a-hr-manager" is deleted in "hr" of "org-a"
    Then the request is refused with HTTP 403

  Scenario: access.audit.read reads the history, and nothing else
    Given a custom role "Auditor" exists in "access" of "org-a" with permissions "access.audit.read" as "$role"
    And role "$role" is assigned to group "$adminGroup" in "access" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$adminGroup" in "access" of "org-a"
    Given "user-bidzina" is signed in
    When the audit of "crm" in "org-a" is read
    Then the request succeeds
    When the roles of "crm" in "org-a" are listed
    Then the request is refused with HTTP 403
    When a group "Intruder" is created in "crm" of "org-a"
    Then the request is refused with HTTP 403

  Scenario: A narrow administrator of one organization holds nothing in another
    Given a custom role "Group manager" exists in "access" of "org-a" with permissions "access.group.manage" as "$role"
    And role "$role" is assigned to group "$adminGroup" in "access" of "org-a" as "$assignment"
    And "user-giorgi" is a member of group "$adminGroup" in "access" of "org-a"
    Given "user-giorgi" is signed in
    When a group "Allowed here" is created in "crm" of "org-a"
    Then the request answers HTTP 201
    # user-giorgi is a member of org-b too, and holds no administrative key there.
    When a group "Not allowed there" is created in "crm" of "org-b"
    Then the request is refused with HTTP 403

  Scenario: Administrative keys are held through the same chain as any other permission
    # Removing the key from the role revokes the administrative right immediately, with no new
    # token: the control plane is protected by the data plane it configures.
    Given a custom role "Group manager" exists in "access" of "org-a" with permissions "access.group.manage" as "$role"
    And role "$role" is assigned to group "$adminGroup" in "access" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$adminGroup" in "access" of "org-a"
    Given "user-bidzina" is signed in
    When a group "Before" is created in "crm" of "org-a"
    Then the request answers HTTP 201
    Given the Platform Administrator is signed in
    When permission "access.group.manage" is removed from role "$role" in "access" of "org-a"
    Then the request answers HTTP 204
    Given "user-bidzina" is signed in
    When a group "After" is created in "crm" of "org-a"
    Then the request is refused with HTTP 403
    And the message mentions "access.group.manage"

  Scenario: An Organization Administrator cannot build a narrow administrator of their own
    Given the organization administrator of "org-a" is signed in
    When a group "Shadow admins" is created in "access" of "org-a"
    Then the request is refused with HTTP 403
    When a custom role "Shadow" is created in "access" of "org-a"
    Then the request is refused with HTTP 403
    When the roles of "access" in "org-a" are listed
    Then the request is refused with HTTP 403

Feature: Organization membership and assignment invariants
  Group membership is a relationship between an organization membership and a group, and an
  assignment is a relationship between a group and a role inside one organization.

  Both carry their boundary structurally rather than by convention, so the scenarios below are
  about what the model refuses to represent as much as what it allows.

  # ---- organization membership ------------------------------------------------------------------

  Scenario: One user, two organizations, two independent sets of access
    # user-giorgi belongs to org-a and org-b. The two memberships are separate rows with separate
    # lifecycles, and what he holds in one says nothing about the other.
    When a gateway asks whether "user-giorgi" may "hr.employee.read" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-hr-viewer"
    When a gateway asks whether "user-giorgi" may "hr.employee.read" on "Person" "emp-b-finance-1" in "hr" of "org-b"
    Then access is denied
    And the reason is "no_grant"
    And no assignment is reported

  Scenario: A group membership is resolved against the membership of that organization
    # The group belongs to org-a, so the membership that goes into it is the org-a one. Adding
    # the same user to an org-b group uses the other membership entirely, and neither reaches
    # across.
    Given the organization administrator of "org-a" is signed in
    And a custom role "Desk" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$roleA"
    And a group "Desk" exists in "crm" of "org-a" as "$groupA"
    And role "$roleA" is assigned to group "$groupA" in "crm" of "org-a" as "$assignmentA"
    And "user-giorgi" is a member of group "$groupA" in "crm" of "org-a"
    When a gateway asks whether "user-giorgi" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignmentA"
    When a gateway asks whether "user-giorgi" may "crm.customer.read" in "crm" of "org-b"
    Then access is denied
    And the reason is "no_grant"

  Scenario: A user of another organization cannot be put into this organization's group
    Given the organization administrator of "org-a" is signed in
    And a group "Desk" exists in "crm" of "org-a" as "$group"
    When "user-mariam" is added to group "$group" in "crm" of "org-a"
    Then the request is refused with HTTP 400
    When group "$group" is read in "crm" of "org-a"
    Then the group has no members

  Scenario: The same user cannot be added to one group twice
    Given the organization administrator of "org-a" is signed in
    And a group "Desk" exists in "crm" of "org-a" as "$group"
    And "user-bidzina" is a member of group "$group" in "crm" of "org-a"
    When "user-bidzina" is added to group "$group" in "crm" of "org-a"
    Then the request is refused with HTTP 409
    And the error code is "conflict"
    When group "$group" is read in "crm" of "org-a"
    Then the group has members "user-bidzina"

  Scenario: A user holding one active and one disabled membership is answered per organization
    # A static-state check, not a lifecycle one: user-levan is seeded with an active org-a
    # membership and a disabled org-b one, and each organization is answered on its own row.
    # The transition itself is performed in AJ.MembershipLifecycle.
    When a gateway asks whether "user-levan" may "chat.message.send" in "chat" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-levan" may "chat.message.send" in "chat" of "org-b"
    Then access is denied
    And the reason is "organization_not_a_member"

  Scenario: Reactivating an account restores only the permissions that still exist
    # This is the User account lifecycle. Switching one organization membership off is a
    # different business operation and is covered in AJ.MembershipLifecycle.
    Given the organization administrator of "org-a" is signed in
    And a custom role "Desk" exists in "crm" of "org-a" with permissions "crm.customer.read, crm.customer.update" as "$role"
    And a group "Desk" exists in "crm" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "crm" of "org-a"
    When the account of "user-bidzina" is disabled
    # One of the two permissions is revoked while the account is off.
    Given the organization administrator of "org-a" is signed in
    When permission "crm.customer.update" is removed from role "$role" in "crm" of "org-a"
    Then the request answers HTTP 204
    When the account of "user-bidzina" is reactivated
    And a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"

  # ---- assignments ---------------------------------------------------------------------------------

  Scenario: One group may hold several assignments
    Given the organization administrator of "org-a" is signed in
    And a custom role "Reader" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$reader"
    And a custom role "Editor" exists in "crm" of "org-a" with permissions "crm.customer.update" as "$editor"
    And a group "Desk" exists in "crm" of "org-a" as "$group"
    And role "$reader" is assigned to group "$group" in "crm" of "org-a" as "$readAssignment"
    And role "$editor" is assigned to group "$group" in "crm" of "org-a" as "$editAssignment"
    And "user-bidzina" is a member of group "$group" in "crm" of "org-a"
    When group "$group" is read in "crm" of "org-a"
    Then the group holds roles "$reader, $editor"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "$readAssignment"
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "$editAssignment"

  Scenario: One role may be assigned to several groups
    Given the organization administrator of "org-a" is signed in
    And a custom role "Shared" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$role"
    And a group "Desk A" exists in "crm" of "org-a" as "$groupA"
    And a group "Desk B" exists in "crm" of "org-a" as "$groupB"
    And role "$role" is assigned to group "$groupA" in "crm" of "org-a" as "$assignmentA"
    And role "$role" is assigned to group "$groupB" in "crm" of "org-a" as "$assignmentB"
    And "user-bidzina" is a member of group "$groupA" in "crm" of "org-a"
    And "user-tamar" is a member of group "$groupB" in "crm" of "org-a"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "$assignmentA"
    When a gateway asks whether "user-tamar" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "$assignmentB"

  Scenario: The same role cannot be assigned to the same group twice
    Given the organization administrator of "org-a" is signed in
    And a custom role "Desk" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$role"
    And a group "Desk" exists in "crm" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "crm" of "org-a" as "$first"
    When role "$role" is assigned to group "$group" in "crm" of "org-a"
    Then the request is refused with HTTP 409
    And the message mentions "already assigned"
    When group "$group" is read in "crm" of "org-a"
    Then the group holds roles "$role"

  Scenario: A role of another product cannot be assigned to this group
    Given the organization administrator of "org-a" is signed in
    And a custom role "HR Desk" exists in "hr" of "org-a" with permissions "hr.employee.list" as "$hrRole"
    And a group "CRM Desk" exists in "crm" of "org-a" as "$crmGroup"
    When role "$hrRole" is assigned to group "$crmGroup" in "crm" of "org-a"
    Then the request is refused with HTTP 404
    When group "$crmGroup" is read in "crm" of "org-a"
    Then the group holds no roles

  Scenario: A role of another organization cannot be assigned to this group
    Given the organization administrator of "org-a" is signed in
    And a group "Desk" exists in "crm" of "org-a" as "$group"
    When role "role-b-crm-operator" is assigned to group "$group" in "crm" of "org-a"
    Then the request is refused with HTTP 404
    When group "$group" is read in "crm" of "org-a"
    Then the group holds no roles

  Scenario: Removing one assignment leaves access held through another
    Given the organization administrator of "org-a" is signed in
    And a custom role "Reader A" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$roleA"
    And a custom role "Reader B" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$roleB"
    And a group "Desk" exists in "crm" of "org-a" as "$group"
    And role "$roleA" is assigned to group "$group" in "crm" of "org-a" as "$assignmentA"
    And role "$roleB" is assigned to group "$group" in "crm" of "org-a" as "$assignmentB"
    And "user-bidzina" is a member of group "$group" in "crm" of "org-a"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "$assignmentA, $assignmentB"
    When role "$roleA" is unassigned from group "$group" in "crm" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "$assignmentB"

  Scenario: Deleting an assignment takes its scope rows with it
    Given the organization administrator of "org-a" is signed in
    And a custom role "Scoped" exists in "hr" of "org-a" with permissions "hr.employee.update" as "$role"
    And a group "Scoped" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "hr" of "org-a"
    And the scope of assignment "$assignment" is "DirectoryGroup" "dg-a-finance" in "org-a"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    When role "$role" is unassigned from group "$group" in "hr" of "org-a"
    Then the request answers HTTP 204
    # The scope rows went with the assignment: reading them back is a 404, not an orphan.
    When the scope of assignment "$assignment" in "org-a" is read
    Then the request is refused with HTTP 404
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    # Re-assigning the same role gives a fresh assignment, which reaches nobody until configured.
    When role "$role" is assigned to group "$group" in "hr" of "org-a" as "$second"
    Then the request answers HTTP 201
    When the scope of assignment "$second" in "org-a" is read
    Then the assignment reaches nothing
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"

  Scenario: Deleting a group takes its assignments and their scope rows with it
    Given the organization administrator of "org-a" is signed in
    And a custom role "Scoped" exists in "hr" of "org-a" with permissions "hr.employee.update" as "$role"
    And a group "Scoped" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "hr" of "org-a"
    And the scope of assignment "$assignment" is "DirectoryGroup" "dg-a-finance" in "org-a"
    When group "$group" is deleted in "hr" of "org-a"
    Then the request answers HTTP 204
    When the scope of assignment "$assignment" in "org-a" is read
    Then the request is refused with HTTP 404
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    # The role survives its group, as it always did.
    When role "$role" is read in "hr" of "org-a"
    Then the request succeeds
    And the role carries permissions "hr.employee.update"

  Scenario: An assignment cannot be addressed from another organization or product
    Given the organization administrator of "org-a" is signed in
    When the scope of assignment "assignment-b-hr-manager" in "org-a" is read
    Then the request is refused with HTTP 404
    When the scope of assignment "assignment-a-crm-operator" in "org-a" is read
    Then the request is refused with HTTP 404
    When the scope of assignment "assignment-does-not-exist" in "org-a" is read
    Then the request is refused with HTTP 404

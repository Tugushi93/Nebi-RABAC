Feature: The organization administrator lifecycle
  Administrative authority is not a separate kind of thing. It is an ordinary assignment reached
  through an ordinary organization membership, which means the membership lifecycle applies to it
  exactly as it applies to anyone else.

  Authority is proved by performing the writes, not by reading a list that says the writes would
  be allowed. A GET that succeeds only shows the directory can be read.

  # ---- the writes an administrator is actually for ------------------------------------------------

  Scenario Outline: An organization administrator performs every configuration write in <product>
    # Each enabled product of org-a, except the access product itself, which is refused to
    # organization administrators by design so that nobody can appoint themselves.
    Given the organization administrator of "org-a" is signed in

    # Create Group.
    When a group "Desk" is created in "<product>" of "org-a" as "$group"
    Then the request succeeds

    # Update Group.
    When group "$group" is renamed to "Front Desk" in "<product>" of "org-a"
    Then the request succeeds
    When group "$group" is read in "<product>" of "org-a"
    Then the group is named "Front Desk"

    # Create Custom Role.
    When a custom role "Desk Role" is created in "<product>" of "org-a" as "$role"
    Then the request succeeds

    # Add RolePermission.
    When permission "<permission>" is attached to role "$role" in "<product>" of "org-a"
    Then the request succeeds
    When role "$role" is read in "<product>" of "org-a"
    Then the role carries permissions "<permission>"

    # Create Assignment.
    When role "$role" is assigned to group "$group" in "<product>" of "org-a" as "$assignment"
    Then the request succeeds

    # Add GroupMembership.
    When "user-bidzina" is added to group "$group" in "<product>" of "org-a"
    Then the request succeeds
    When group "$group" is read in "<product>" of "org-a"
    Then the group has members "user-bidzina"

    # The writes took effect where it counts: the engine now allows what they configured.
    When a gateway asks whether "user-bidzina" may "<permission>" in "<product>" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"

    # Remove GroupMembership.
    Given the organization administrator of "org-a" is signed in
    When "user-bidzina" is removed from group "$group" in "<product>" of "org-a"
    Then the request succeeds
    When group "$group" is read in "<product>" of "org-a"
    Then the group has no members

    # Remove Assignment.
    When role "$role" is unassigned from group "$group" in "<product>" of "org-a"
    Then the request succeeds
    When group "$group" is read in "<product>" of "org-a"
    Then the group holds no roles

    When a gateway asks whether "user-bidzina" may "<permission>" in "<product>" of "org-a"
    Then access is denied
    And the reason is "no_grant"

    Examples:
      | product | permission          |
      | crm     | crm.customer.read   |
      | hr      | hr.profile.read     |
      | chat    | chat.message.read   |

  Scenario: An organization administrator configures an assignment scope in HR
    # The scope write, which only the scoped product has.
    Given the organization administrator of "org-a" is signed in
    And a custom role "Desk" exists in "hr" of "org-a" with permissions "hr.employee.update" as "$role"
    And a group "Desk" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "hr" of "org-a"

    When the scope of assignment "$assignment" is set to "DirectoryGroup" "dg-a-finance" in "org-a"
    Then the request succeeds
    When the scope of assignment "$assignment" in "org-a" is read
    Then the assignment reaches "DirectoryGroup" "dg-a-finance"

    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

    Given the organization administrator of "org-a" is signed in
    When the scope of assignment "$assignment" is set to "DirectoryGroup" "dg-a-engineering" in "org-a"
    Then the request succeeds
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is allowed

  # ---- the membership underneath the authority ----------------------------------------------------

  Scenario: Disabling an administrator's membership takes the authority with it
    # Keti administers org-a through mem-keti-a. Her authority is an assignment like any other, so
    # it is reached through the membership like any other.
    Given the organization administrator of "org-a" is signed in
    When a group "Before" is created in "crm" of "org-a" as "$before"
    Then the request succeeds

    When the membership of "user-keti" in "org-a" is disabled
    Then the account of "user-keti" is "Active"
    And the membership of "user-keti" in "org-a" is "Disabled"

    # Not a read: the write is attempted, and refused.
    Given "user-keti" is signed in
    When a group "During" is created in "crm" of "org-a"
    Then the request is refused with HTTP 403
    When a custom role "During" is created in "crm" of "org-a"
    Then the request is refused with HTTP 403
    When group "$before" is renamed to "Renamed" in "crm" of "org-a"
    Then the request is refused with HTTP 403
    When "user-bidzina" is added to group "$before" in "crm" of "org-a"
    Then the request is refused with HTTP 403
    # And the read is refused too, so nothing of the administrative surface survives.
    When the groups of "crm" in "org-a" are listed
    Then the request is refused with HTTP 403

    # Nothing she configured was deleted.
    Given the organization administrator of "org-b" is signed in
    When the membership of "user-keti" in "org-a" is reactivated
    Given "user-keti" is signed in
    When group "$before" is read in "crm" of "org-a"
    Then the request succeeds
    And the group is named "Before"
    When a group "After" is created in "crm" of "org-a"
    Then the request succeeds

  Scenario: Authority revoked while the membership was disabled does not come back with it
    Given the Platform Administrator is signed in
    When "user-bidzina" is appointed administrator of organization "org-a"
    Then the request succeeds
    Given "user-bidzina" is signed in
    When a group "Mine" is created in "crm" of "org-a"
    Then the request succeeds

    When the membership of "user-bidzina" in "org-a" is disabled
    Given "user-bidzina" is signed in
    When a group "Blocked" is created in "crm" of "org-a"
    Then the request is refused with HTTP 403

    # Revoked by the platform while the membership is off.
    Given the Platform Administrator is signed in
    When the administrator role of "user-bidzina" in organization "org-a" is revoked
    Then the request succeeds

    When the membership of "user-bidzina" in "org-a" is reactivated
    Then the membership of "user-bidzina" in "org-a" is "Active"
    # The membership is back. The authority is not, because it was taken away separately.
    Given "user-bidzina" is signed in
    When a group "Still blocked" is created in "crm" of "org-a"
    Then the request is refused with HTTP 403
    Given the Platform Administrator is signed in
    When the administrators of organization "org-a" are listed
    Then the administrators of the organization do not include "user-bidzina"

  Scenario: Revoked authority stays revoked until it is granted again
    Given the Platform Administrator is signed in
    When "user-bidzina" is appointed administrator of organization "org-a"
    Then the request succeeds
    When the administrator role of "user-bidzina" in organization "org-a" is revoked
    Then the request succeeds

    Given "user-bidzina" is signed in
    When a group "Nope" is created in "crm" of "org-a"
    Then the request is refused with HTTP 403

    # Only a fresh appointment restores it, and then the writes work again.
    Given the Platform Administrator is signed in
    When "user-bidzina" is appointed administrator of organization "org-a"
    Then the request succeeds
    Given "user-bidzina" is signed in
    When a group "Yes" is created in "crm" of "org-a" as "$group"
    Then the request succeeds
    When group "$group" is read in "crm" of "org-a"
    Then the group is named "Yes"

  # ---- an administrator of more than one organization ---------------------------------------------

  Scenario: An administrator of two organizations writes in both
    # Dato belongs to org-a and org-b, so he can hold the authority in both.
    Given the Platform Administrator is signed in
    When "user-dato" is appointed administrator of organization "org-a"
    Then the request succeeds
    When "user-dato" is appointed administrator of organization "org-b"
    Then the request succeeds

    # A session is opened in one organization. Writing in the other takes a session opened there.
    Given "user-dato" is signed in to "org-a"
    When a group "A side" is created in "crm" of "org-a" as "$aGroup"
    Then the request succeeds
    When a group "B side" is created in "crm" of "org-b"
    Then the request is refused with HTTP 403
    And the message mentions "organization org-b"
    Given "user-dato" is signed in to "org-b"
    When a group "B side" is created in "crm" of "org-b" as "$bGroup"
    Then the request succeeds
    # Each landed in its own organization and nowhere else.
    When the groups of "crm" in "org-b" are listed
    Then the listed groups include "$bGroup"
    And the listed groups do not include "$aGroup"
    Given "user-dato" is signed in to "org-a"
    When the groups of "crm" in "org-a" are listed
    Then the listed groups include "$aGroup"
    And the listed groups do not include "$bGroup"

  Scenario: Disabling one membership of a two-organization administrator leaves the other authority
    Given the Platform Administrator is signed in
    When "user-dato" is appointed administrator of organization "org-a"
    And "user-dato" is appointed administrator of organization "org-b"
    Then the request succeeds

    # Both sessions are opened before anything changes, and neither is reissued afterwards.
    Given "user-dato" is signed in to "org-a"
    And "user-dato" is signed in to "org-b"
    When the membership of "user-dato" in "org-a" is disabled
    Then the membership of "user-dato" in "org-b" is "Active"
    And the account of "user-dato" is "Active"

    Given "user-dato" is signed in to "org-a"
    When a group "Blocked" is created in "crm" of "org-a"
    Then the request is refused with HTTP 403
    # The other organization is a different membership and a different assignment.
    Given "user-dato" is signed in to "org-b"
    When a group "Allowed" is created in "crm" of "org-b" as "$group"
    Then the request succeeds
    When a custom role "B Role" is created in "crm" of "org-b" as "$role"
    Then the request succeeds
    When permission "crm.customer.read" is attached to role "$role" in "crm" of "org-b"
    Then the request succeeds
    When role "$role" is assigned to group "$group" in "crm" of "org-b"
    Then the request succeeds

    Given the Platform Administrator is signed in
    When the administrators of organization "org-b" are listed
    Then the administrators of the organization include "user-dato"

  Scenario: Reactivating the membership brings the administrator's own authority back
    Given the Platform Administrator is signed in
    When "user-dato" is appointed administrator of organization "org-a"
    Then the request succeeds
    # The session is opened while the membership is active, and kept throughout.
    Given "user-dato" is signed in to "org-a"
    When the membership of "user-dato" in "org-a" is disabled
    Given "user-dato" is signed in to "org-a"
    When a group "Blocked" is created in "crm" of "org-a"
    Then the request is refused with HTTP 403

    When the membership of "user-dato" in "org-a" is reactivated
    Given "user-dato" is signed in to "org-a"
    When a group "Allowed" is created in "crm" of "org-a" as "$group"
    Then the request succeeds
    When a custom role "A Role" is created in "crm" of "org-a" as "$role"
    Then the request succeeds
    When permission "crm.customer.read" is attached to role "$role" in "crm" of "org-a"
    Then the request succeeds
    When role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    Then the request succeeds
    When "user-bidzina" is added to group "$group" in "crm" of "org-a"
    Then the request succeeds
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"

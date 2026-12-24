Feature: The organization membership lifecycle
  Switching a membership off is not the same business operation as switching an account off.
  The account stays active, every other membership of the same user keeps working, and what
  changes is one OrganizationMembership.Status.

  These scenarios perform the transition rather than reading a row that was already off in the
  seed, and they check the three things that must NOT move with it: the account, the other
  memberships, and the configuration underneath.

  Membership is owned by the identity system — Access Management has no endpoint for it, and
  /groups/{id}/members is group membership, a different relationship. The transition is therefore
  made at the same boundary the account transitions use: the fixture reads the live configuration
  through the module's public read contract, changes the one row, and restarts the host on the
  result. Every decision below is answered by the real engine over real HTTP.

  # ---- BR-MEMBER-05: the transition, not a static state -------------------------------------------

  Scenario: Disabling one membership denies there and leaves the other organization working
    # user-dato is active in org-a and org-b and is a CRM Administrator in both. Both sides are
    # shown working first, so the denial afterwards is demonstrably caused by the transition.
    When a gateway asks whether "user-dato" may "crm.customer.update" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-crm-admin"
    When a gateway asks whether "user-dato" may "crm.customer.update" in "crm" of "org-b"
    Then access is allowed
    And access is granted through assignment "assignment-b-crm-admin"

    When the membership of "user-dato" in "org-a" is disabled

    # 7. Denied in org-a, and for the membership — not for the account and not for the grant.
    When a gateway asks whether "user-dato" may "crm.customer.update" in "crm" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"
    And no assignment is reported

    # 8. org-b is untouched.
    When a gateway asks whether "user-dato" may "crm.customer.update" in "crm" of "org-b"
    Then access is allowed
    And access is granted through assignment "assignment-b-crm-admin"

    # 9 and 10. The account is still active and so is the other membership.
    Then the account of "user-dato" is "Active"
    And the membership of "user-dato" in "org-a" is "Disabled"
    And the membership of "user-dato" in "org-b" is "Active"
    And "user-dato" holds exactly 2 organization memberships

    # 11. The org-b configuration beneath the user is exactly as it was.
    Given the organization administrator of "org-b" is signed in
    When group "grp-b-crm-admins" is read in "crm" of "org-b"
    Then the group has members "user-dato"
    And the group holds roles "role-b-crm-administrator"
    When the effective access of "user-dato" in "crm" of "org-b" is read
    Then the effective permissions are "crm.customer.list, crm.customer.read, crm.customer.create, crm.customer.update"

  Scenario: The org-a configuration survives the membership being switched off
    # Nothing is deleted. The group membership, the assignment and the role are all still there,
    # which is what makes reactivation a restoration rather than a rebuild.
    When the membership of "user-dato" in "org-a" is disabled
    Given the organization administrator of "org-a" is signed in
    When group "grp-a-crm-admins" is read in "crm" of "org-a"
    Then the request succeeds
    And the group has members "user-dato"
    And the group holds roles "role-a-crm-administrator"
    When role "role-a-crm-administrator" is read in "crm" of "org-a"
    Then the role carries permissions "crm.customer.list, crm.customer.read, crm.customer.create, crm.customer.update"

  # ---- BR-MEMBER-06 scenario A: reactivation restores what still exists ----------------------------

  Scenario: Reactivating a membership restores access the configuration still provides
    Given the organization administrator of "org-a" is signed in
    And a custom role "Desk" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$role"
    And a group "Desk" exists in "crm" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "crm" of "org-a"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"

    When the membership of "user-bidzina" in "org-a" is disabled
    And a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"
    Then the account of "user-bidzina" is "Active"

    When the membership of "user-bidzina" in "org-a" is reactivated
    And a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"
    Then the membership of "user-bidzina" in "org-a" is "Active"

  # ---- BR-MEMBER-06 scenario B: a removed permission does not come back ----------------------------

  Scenario: A permission removed while the membership was off stays removed
    Given the organization administrator of "org-a" is signed in
    And a custom role "Desk" exists in "crm" of "org-a" with permissions "crm.customer.read, crm.customer.update" as "$role"
    And a group "Desk" exists in "crm" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "crm" of "org-a"
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is allowed

    When the membership of "user-bidzina" in "org-a" is disabled
    Given the organization administrator of "org-a" is signed in
    When permission "crm.customer.update" is removed from role "$role" in "crm" of "org-a"
    Then the request answers HTTP 204

    When the membership of "user-bidzina" in "org-a" is reactivated
    # The revoked one stays revoked.
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    # The untouched one comes back.
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"

  # ---- BR-MEMBER-06 scenario C: a removed assignment does not come back ----------------------------

  Scenario: An assignment removed while the membership was off stays removed
    Given the organization administrator of "org-a" is signed in
    And a custom role "Desk" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$role"
    And a group "Desk" exists in "crm" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "crm" of "org-a"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed

    When the membership of "user-bidzina" in "org-a" is disabled
    Given the organization administrator of "org-a" is signed in
    When role "$role" is unassigned from group "$group" in "crm" of "org-a"
    Then the request answers HTTP 204

    When the membership of "user-bidzina" in "org-a" is reactivated
    And a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    And no assignment is reported
    # The membership itself is back; it is the assignment that is gone.
    Then the membership of "user-bidzina" in "org-a" is "Active"

  # ---- BR-MEMBER-06 scenario D: a removed group membership does not come back ----------------------

  Scenario: A group membership removed while the organization membership was off stays removed
    Given the organization administrator of "org-a" is signed in
    And a custom role "Desk" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$role"
    And a group "Desk" exists in "crm" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "crm" of "org-a"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed

    When the membership of "user-bidzina" in "org-a" is disabled
    Given the organization administrator of "org-a" is signed in
    When "user-bidzina" is removed from group "$group" in "crm" of "org-a"
    Then the request answers HTTP 204

    When the membership of "user-bidzina" in "org-a" is reactivated
    And a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    Given the organization administrator of "org-a" is signed in
    When group "$group" is read in "crm" of "org-a"
    Then the group has no members

  # ---- BR-MEMBER-06 scenario E: scope changed while the membership was off -------------------------

  Scenario: A reach moved while the membership was off is the reach that comes back
    Given the organization administrator of "org-a" is signed in
    And a custom role "Scoped" exists in "hr" of "org-a" with permissions "hr.employee.update" as "$role"
    And a group "Scoped" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "hr" of "org-a"
    And the scope of assignment "$assignment" is "DirectoryGroup" "dg-a-finance" in "org-a"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

    When the membership of "user-bidzina" in "org-a" is disabled
    Given the organization administrator of "org-a" is signed in
    When the scope of assignment "$assignment" is set to "DirectoryGroup" "dg-a-engineering" in "org-a"
    Then the request succeeds

    When the membership of "user-bidzina" in "org-a" is reactivated
    # Finance is gone, Engineering is there: reactivation restores the configuration as it now
    # stands, not as it stood when the membership was switched off.
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"

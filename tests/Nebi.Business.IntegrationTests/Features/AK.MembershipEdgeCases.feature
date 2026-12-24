Feature: Organization membership edge cases
  The combinations around one membership being switched off: several memberships at once, the
  account and the organization and the product moving underneath it, the same operation applied
  twice, and the two places a stale answer could survive a transition.

  As in AJ, the membership transition itself is made at the test fixture boundary, because no
  production operation exists for it. Everything asserted afterwards is read back through the real
  API, and every decision is answered by the real engine.

  # ---- several memberships ------------------------------------------------------------------------

  Scenario: A user holding three memberships keeps the other two when one is switched off
    Given the Platform Administrator is signed in
    When an organization named "Nebi Third" is created
    Then the request succeeds
    Given "user-dato" also belongs to "the organization"
    Then "user-dato" holds exactly 3 organization memberships

    When the membership of "user-dato" in "org-a" is disabled
    Then the membership of "user-dato" in "org-a" is "Disabled"
    And the membership of "user-dato" in "org-b" is "Active"
    And the membership of "user-dato" in "the organization" is "Active"
    And the account of "user-dato" is "Active"
    And "user-dato" holds exactly 3 organization memberships
    When a gateway asks whether "user-dato" may "crm.customer.list" in "crm" of "org-b"
    Then access is allowed

  Scenario: One active membership among two disabled ones still answers for itself
    Given the Platform Administrator is signed in
    When an organization named "Nebi Third" is created
    Given "user-dato" also belongs to "the organization"
    When the membership of "user-dato" in "org-a" is disabled
    And the membership of "user-dato" in "the organization" is disabled

    Then the membership of "user-dato" in "org-a" is "Disabled"
    And the membership of "user-dato" in "the organization" is "Disabled"
    And the membership of "user-dato" in "org-b" is "Active"
    And the account of "user-dato" is "Active"

    When a gateway asks whether "user-dato" may "crm.customer.list" in "crm" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"
    When a gateway asks whether "user-dato" may "crm.customer.list" in "crm" of "org-b"
    Then access is allowed
    And access is granted through assignment "assignment-b-crm-admin"

  Scenario: Several group memberships hanging from one organization membership go together
    # mem-dato-a carries two group memberships in CRM: Administrators and Operators. They are one
    # membership worth of access, so they move as one.
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-dato" in "crm" of "org-a" is read
    Then the effective access reports 2 assignments

    When the membership of "user-dato" in "org-a" is disabled
    And a gateway asks whether "user-dato" may "crm.customer.update" in "crm" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"
    When a gateway asks whether "user-dato" may "crm.customer.list" in "crm" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"

    When the membership of "user-dato" in "org-a" is reactivated
    And a gateway asks whether "user-dato" may "crm.customer.update" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-crm-admin"
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-dato" in "crm" of "org-a" is read
    Then the effective access reports 2 assignments

  Scenario: Different roles in different organizations are switched off independently
    # Giorgi is an HR Viewer in org-a. He is given CRM Administrator in org-b, a different role in
    # a different product, so the two cannot be confused for one another.
    Given the organization administrator of "org-b" is signed in
    And "user-giorgi" is a member of group "grp-b-crm-admins" in "crm" of "org-b"
    When a gateway asks whether "user-giorgi" may "hr.employee.list" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-giorgi" may "crm.customer.create" in "crm" of "org-b"
    Then access is allowed

    When the membership of "user-giorgi" in "org-a" is disabled
    And a gateway asks whether "user-giorgi" may "hr.employee.list" in "hr" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"
    When a gateway asks whether "user-giorgi" may "crm.customer.create" in "crm" of "org-b"
    Then access is allowed
    And access is granted through assignment "assignment-b-crm-admin"

  Scenario: The same permission key held in two organizations is answered per organization
    # crm.customer.update is literally the same key in both. What differs is the membership it is
    # reached through, which is the only thing the transition touches.
    When a gateway asks whether "user-dato" may "crm.customer.update" in "crm" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-dato" may "crm.customer.update" in "crm" of "org-b"
    Then access is allowed

    When the membership of "user-dato" in "org-b" is disabled
    And a gateway asks whether "user-dato" may "crm.customer.update" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-crm-admin"
    When a gateway asks whether "user-dato" may "crm.customer.update" in "crm" of "org-b"
    Then access is denied
    And the reason is "organization_not_a_member"

  # ---- the account and the membership moving separately -------------------------------------------

  Scenario: A membership switched off while the account stays active denies for the membership
    When the membership of "user-dato" in "org-a" is disabled
    Then the account of "user-dato" is "Active"
    When a gateway asks whether "user-dato" may "crm.customer.list" in "crm" of "org-a"
    Then access is denied
    # Not user_disabled: the account is not what changed.
    And the reason is "organization_not_a_member"

  Scenario: An account switched off while the membership stays active denies for the account
    When the account of "user-dato" is disabled
    Then the membership of "user-dato" in "org-a" is "Active"
    And the membership of "user-dato" in "org-b" is "Active"
    When a gateway asks whether "user-dato" may "crm.customer.list" in "crm" of "org-a"
    Then access is denied
    And the reason is "user_disabled"
    When a gateway asks whether "user-dato" may "crm.customer.list" in "crm" of "org-b"
    Then access is denied
    And the reason is "user_disabled"

  Scenario: Reactivating the account does not reactivate a membership that was switched off
    When the account of "user-dato" is disabled
    And the membership of "user-dato" in "org-a" is disabled
    And the account of "user-dato" is reactivated
    Then the account of "user-dato" is "Active"
    And the membership of "user-dato" in "org-a" is "Disabled"
    And the membership of "user-dato" in "org-b" is "Active"

    When a gateway asks whether "user-dato" may "crm.customer.list" in "crm" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"
    # The other organization comes back with the account, because nothing there was switched off.
    When a gateway asks whether "user-dato" may "crm.customer.list" in "crm" of "org-b"
    Then access is allowed

  # ---- the organization and the product moving underneath -----------------------------------------

  Scenario: Disabling the organization denies before the membership is even consulted
    Given the Platform Administrator is signed in
    When organization "org-a" is deactivated
    Then the request succeeds
    And the membership of "user-dato" in "org-a" is "Active"
    When a gateway asks whether "user-dato" may "crm.customer.list" in "crm" of "org-a"
    Then access is denied
    And the reason is "organization_disabled"
    When a gateway asks whether "user-dato" may "crm.customer.list" in "crm" of "org-b"
    Then access is allowed

  Scenario: Disabling a product for the organization denies without touching the membership
    Given the Platform Administrator is signed in
    When product "crm" is disabled for organization "org-a"
    Then the request succeeds
    And the membership of "user-dato" in "org-a" is "Active"
    When a gateway asks whether "user-dato" may "crm.customer.list" in "crm" of "org-a"
    Then access is denied
    And the reason is "product_not_enabled_for_organization"

  Scenario: Re-enabling a product while the membership is still off leaves the membership deciding
    Given the Platform Administrator is signed in
    When product "crm" is disabled for organization "org-a"
    And the membership of "user-dato" in "org-a" is disabled
    Given the Platform Administrator is signed in
    When product "crm" is enabled for organization "org-a"
    Then the request succeeds

    # The product is healthy again; the membership is not. Membership is asked first, so that is
    # the answer a gateway operator sees.
    When a gateway asks whether "user-dato" may "crm.customer.list" in "crm" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"

    When the membership of "user-dato" in "org-a" is reactivated
    And a gateway asks whether "user-dato" may "crm.customer.list" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-crm-admin"

  # ---- the same operation twice -------------------------------------------------------------------

  Scenario: Disabling a membership that is already disabled changes nothing
    When the membership of "user-dato" in "org-a" is disabled
    And the membership of "user-dato" in "org-a" is disabled
    Then the membership of "user-dato" in "org-a" is "Disabled"
    And the membership of "user-dato" in "org-b" is "Active"
    And the account of "user-dato" is "Active"
    And "user-dato" holds exactly 2 organization memberships
    When a gateway asks whether "user-dato" may "crm.customer.list" in "crm" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"

  Scenario: Reactivating a membership that is already active changes nothing
    When the membership of "user-dato" in "org-a" is disabled
    And the membership of "user-dato" in "org-a" is reactivated
    And the membership of "user-dato" in "org-a" is reactivated
    Then the membership of "user-dato" in "org-a" is "Active"
    And "user-dato" holds exactly 2 organization memberships
    When a gateway asks whether "user-dato" may "crm.customer.update" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-crm-admin"
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-dato" in "crm" of "org-a" is read
    Then the effective access reports 2 assignments

  # ---- removal and recreation ---------------------------------------------------------------------

  Scenario: Recreating a removed membership restores the membership and nothing that hung from it
    # There is no production operation that removes a membership, and the model will not publish a
    # group membership whose organization membership is gone, so removal can only take the group
    # memberships with it. That is what makes recreation different from reactivation: reactivation
    # leaves the chain intact, removal does not.
    Given the organization administrator of "org-a" is signed in
    And a custom role "Desk" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$role"
    And a group "Desk" exists in "crm" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "crm" of "org-a"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed

    When the membership of "user-bidzina" in "org-a" is removed
    Then "user-bidzina" holds exactly 0 organization memberships
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"

    Given "user-bidzina" also belongs to "org-a"
    Then the membership of "user-bidzina" in "org-a" is "Active"
    And "user-bidzina" holds exactly 1 organization memberships
    # The membership is back; the group membership that was removed with it is not.
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    Given the organization administrator of "org-a" is signed in
    When group "$group" is read in "crm" of "org-a"
    Then the group has no members
    # The group, the role and the assignment themselves survived.
    And the group holds roles "$role"

  # ---- nothing stale survives the transition ------------------------------------------------------

  Scenario: Repeated decisions always reflect the membership as it stands now
    # Asked twice at each state, so an answer produced once and reused would show up as a wrong
    # second answer rather than passing unnoticed.
    When a gateway asks whether "user-dato" may "crm.customer.update" in "crm" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-dato" may "crm.customer.update" in "crm" of "org-a"
    Then access is allowed

    When the membership of "user-dato" in "org-a" is disabled
    And a gateway asks whether "user-dato" may "crm.customer.update" in "crm" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"
    When a gateway asks whether "user-dato" may "crm.customer.update" in "crm" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"

    When the membership of "user-dato" in "org-a" is reactivated
    And a gateway asks whether "user-dato" may "crm.customer.update" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-crm-admin"
    When a gateway asks whether "user-dato" may "crm.customer.update" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-crm-admin"

  Scenario: The summary separates what is configured from what is currently effective
    # OPEN-01, resolved. The summary no longer answers two questions with one list: it reports
    # what the configuration grants and what of that is currently usable, separately, so neither
    # can be mistaken for the other.
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-dato" in "crm" of "org-a" is read
    Then the request succeeds
    And the effective access reason is "allowed"
    And the configured permissions are "crm.customer.list, crm.customer.read, crm.customer.create, crm.customer.update"
    And the effective permissions are "crm.customer.list, crm.customer.read, crm.customer.create, crm.customer.update"
    And the effective permissions are a subset of the configured permissions
    And the reported user status is "Active"
    And the reported membership status is "Active"
    And the reported organization status is "Active"
    And the reported product status is "Active"
    And the product is reported as enabled

    When the membership of "user-dato" in "org-a" is disabled
    And a gateway asks whether "user-dato" may "crm.customer.update" in "crm" of "org-a"
    Then access is denied
    And the reason is "organization_not_a_member"

    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-dato" in "crm" of "org-a" is read
    Then the request succeeds
    # The reason moves with the membership...
    And the effective access reason is "organization_not_a_member"
    And the reported membership status is "Disabled"
    # ...the account did not...
    And the reported user status is "Active"
    # ...and the configuration underneath did not either, which is the reason reactivation can
    # restore anything at all.
    And the configured permissions are "crm.customer.list, crm.customer.read, crm.customer.create, crm.customer.update"
    And the effective access reports 2 assignments
    # What did move is what is usable: nothing, and every configured key says why.
    And no effective permissions are held
    And permission "crm.customer.update" is configured but not effective because "organization_not_a_member"
    And the effective permissions are a subset of the configured permissions

    When the membership of "user-dato" in "org-a" is reactivated
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-dato" in "crm" of "org-a" is read
    Then the effective access reason is "allowed"
    And the configured permissions are "crm.customer.list, crm.customer.read, crm.customer.create, crm.customer.update"
    And the effective permissions are "crm.customer.list, crm.customer.read, crm.customer.create, crm.customer.update"

  Scenario: A disabled account reports its state through the summary reason as well
    # The account half of the same contract, asserted on the reason the existing tests do not
    # cover: X.StatesAndTransitions pins the permission list for user-ana but never the reason,
    # so nothing today would notice if the reason stopped distinguishing the two gates.
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-ana" in "hr" of "org-a" is read
    Then the request succeeds
    And the effective access reason is "user_disabled"
    And the reported user status is "Disabled"
    # Disabling the account deleted none of her configuration...
    And the configured permissions are "hr.profile.read, hr.employee.list, hr.employee.read, hr.employee.update, hr.vacation.approve, hr.report.read"
    # ...and made all of it unusable.
    And no effective permissions are held
    When a gateway asks whether "user-ana" may "hr.employee.list" in "hr" of "org-a"
    Then access is denied
    And the reason is "user_disabled"

  Scenario: A user who is simply not a member is told apart from one who holds nothing
    # Three states that all show an administrator an empty-looking answer, separated by the reason.
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the request succeeds
    # An active member who has been put in no group at all.
    And the effective access reason is "allowed"
    And no permissions are held

    When the membership of "user-bidzina" in "org-a" is disabled
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the effective access reason is "organization_not_a_member"
    And no permissions are held

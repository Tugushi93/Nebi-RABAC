Feature: Disabling and reactivating a user account
  An account switched off in the identity system denies every decision, however complete the
  access configured beneath it. Switching it back on restores exactly what was there — and
  nothing that was taken away in the meantime.

  Account status is not administered through this API, so the scenarios below change it the way
  the identity system would: the fixture carries the whole live configuration into a freshly
  started application with that one row changed. Everything configured up to that point survives,
  and every decision is answered by the real engine over real HTTP.

  Scenario: Standard RBAC access survives being switched off and on again
    Given the organization administrator of "org-a" is signed in
    And a custom role "Desk" exists in "crm" of "org-a" with permissions "crm.customer.read, crm.customer.update" as "$role"
    And a group "Desk" exists in "crm" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "crm" of "org-a"

    # 3. Allowed, through the assignment just built.
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"

    # 4 and 5. The account goes off. Everything beneath it is irrelevant from here.
    When the account of "user-bidzina" is disabled
    And a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "user_disabled"
    And no assignment is reported
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is denied
    And the reason is "user_disabled"

    # 6. The configuration is intact — the account was switched off, not the access.
    Given the organization administrator of "org-a" is signed in
    When group "$group" is read in "crm" of "org-a"
    Then the group has members "user-bidzina"
    And the group holds roles "$role"
    When role "$role" is read in "crm" of "org-a"
    Then the role carries permissions "crm.customer.read, crm.customer.update"
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    # The configuration is intact: this is what will come back when the account does.
    Then the configured permissions are "crm.customer.read, crm.customer.update"
    # And none of it works while the account is off.
    And no effective permissions are held
    And the effective access reason is "user_disabled"
    And the reported user status is "Disabled"
    And the reported membership status is "Active"

    # 7 and 8. Back on, and the access is exactly what it was.
    When the account of "user-bidzina" is reactivated
    And a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is allowed

  Scenario: HR scoped access survives being switched off and on again, reach included
    Given the organization administrator of "org-a" is signed in
    And a custom role "Scoped" exists in "hr" of "org-a" with permissions "hr.employee.update" as "$role"
    And a group "Scoped" exists in "hr" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "hr" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "hr" of "org-a"
    And the scope of assignment "$assignment" in "org-a" is:
      | Kind           | Value        |
      | DirectoryGroup | dg-a-finance |
      | Person         | emp-a-it-1   |
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

    When the account of "user-bidzina" is disabled
    And a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "user_disabled"
    # Checked before the scope, so a target inside the reach is refused for the account, not the reach.
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "user_disabled"

    # The reach survives untouched.
    Given the organization administrator of "org-a" is signed in
    When the scope of assignment "$assignment" in "org-a" is read
    Then the assignment has exactly the scopes:
      | Kind           | Value        |
      | DirectoryGroup | dg-a-finance |
      | Person         | emp-a-it-1   |

    When the account of "user-bidzina" is reactivated
    And a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is allowed
    # And still exactly as narrow as before.
    When a gateway asks whether "user-bidzina" may "hr.employee.update" on "Person" "emp-a-eng-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: Reactivation does not restore a permission revoked while the account was off
    Given the organization administrator of "org-a" is signed in
    And a custom role "Desk" exists in "crm" of "org-a" with permissions "crm.customer.read, crm.customer.update" as "$role"
    And a group "Desk" exists in "crm" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "crm" of "org-a"
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is allowed

    When the account of "user-bidzina" is disabled
    # The administrator revokes one of the two permissions while the account is off.
    Given the organization administrator of "org-a" is signed in
    When permission "crm.customer.update" is removed from role "$role" in "crm" of "org-a"
    Then the request answers HTTP 204

    When the account of "user-bidzina" is reactivated
    And a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"

  Scenario: Reactivation does not restore a membership removed while the account was off
    Given the organization administrator of "org-a" is signed in
    And a custom role "Desk" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$role"
    And a group "Desk" exists in "crm" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "crm" of "org-a"
    When the account of "user-bidzina" is disabled
    Given the organization administrator of "org-a" is signed in
    When "user-bidzina" is removed from group "$group" in "crm" of "org-a"
    Then the request answers HTTP 204
    When the account of "user-bidzina" is reactivated
    And a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    And no assignment is reported

  Scenario: Switching one account off leaves everybody else alone
    Given the organization administrator of "org-a" is signed in
    And a custom role "Desk" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$role"
    And a group "Desk" exists in "crm" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "crm" of "org-a"
    And "user-tamar" is a member of group "$group" in "crm" of "org-a"
    When the account of "user-bidzina" is disabled
    And a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "user_disabled"
    When a gateway asks whether "user-tamar" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"
    # Seeded users of the same organization are unaffected too.
    When a gateway asks whether "user-nino" may "crm.customer.list" in "crm" of "org-a"
    Then access is allowed

  Scenario: A disabled account cannot be added to a group, and can be once it is back
    Given the organization administrator of "org-a" is signed in
    And a group "Desk" exists in "crm" of "org-a" as "$group"
    When the account of "user-bidzina" is disabled
    Given the organization administrator of "org-a" is signed in
    When "user-bidzina" is added to group "$group" in "crm" of "org-a"
    Then the request is refused with HTTP 400
    And the message mentions "cannot be added"
    When the account of "user-bidzina" is reactivated
    Given the organization administrator of "org-a" is signed in
    When "user-bidzina" is added to group "$group" in "crm" of "org-a"
    Then the request answers HTTP 204
    When group "$group" is read in "crm" of "org-a"
    Then the group has members "user-bidzina"

  Scenario: A seeded disabled account behaves the same way when it is switched back on
    # user-ana is seeded Disabled and holds a complete, scoped HR Manager assignment.
    When a gateway asks whether "user-ana" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "user_disabled"
    When the account of "user-ana" is reactivated
    And a gateway asks whether "user-ana" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-hr-dormant"
    When a gateway asks whether "user-ana" may "hr.employee.update" on "Person" "emp-a-it-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When the account of "user-ana" is disabled
    And a gateway asks whether "user-ana" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then access is denied
    And the reason is "user_disabled"

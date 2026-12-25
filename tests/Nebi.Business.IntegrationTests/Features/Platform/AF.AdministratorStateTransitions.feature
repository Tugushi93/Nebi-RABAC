Feature: Disabling and reactivating an administrator
  Administrative authority is held the same way as any other access, so an administrator whose
  account is switched off holds nothing — reads and writes alike.

  The appointment itself survives. Switching the account back on restores the authority that was
  still there; it does not restore authority that was explicitly revoked in the meantime.

  Scenario: A disabled Organization Administrator can neither read nor change anything
    Given the organization administrator of "org-a" is signed in
    When the roles of "crm" in "org-a" are listed
    Then the request succeeds

    When the account of "user-keti" is disabled
    Given "user-keti" is signed in
    # Reads.
    When the roles of "crm" in "org-a" are listed
    Then the request is refused with HTTP 403
    When the groups of "crm" in "org-a" are listed
    Then the request is refused with HTTP 403
    When the audit of "crm" in "org-a" is read
    Then the request is refused with HTTP 403
    # Writes.
    When a group "While disabled" is created in "crm" of "org-a"
    Then the request is refused with HTTP 403
    When a custom role "While disabled" is created in "crm" of "org-a"
    Then the request is refused with HTTP 403
    When permission "crm.customer.create" is attached to role "role-a-crm-operator" in "crm" of "org-a"
    Then the request is refused with HTTP 403
    When the scope of assignment "assignment-a-hr-manager" is set to "DirectoryGroup" "dg-a-it" in "org-a"
    Then the request is refused with HTTP 403

    # Nothing happened while they were refused.
    Given the Platform Administrator is signed in
    When the groups of "crm" in "org-a" are listed
    Then the listed groups include "grp-a-crm-admins"
    When role "role-a-crm-operator" is read in "crm" of "org-a"
    Then the role carries permissions "crm.customer.list, crm.customer.read"
    When the scope of assignment "assignment-a-hr-manager" in "org-a" is read
    Then the assignment has exactly the scopes:
      | Kind           | Value        |
      | DirectoryGroup | dg-a-finance |

  Scenario: The appointment survives the account being switched off
    When the account of "user-keti" is disabled
    Given the Platform Administrator is signed in
    When the administrators of organization "org-a" are listed
    Then the request succeeds
    And the administrators of the organization include "user-keti"
    # The authority is held through an ordinary group and assignment, which are still there: the
    # engine refuses the account, not the configuration, and says so.
    When a gateway asks whether "user-keti" may "access.group.manage" in "access" of "org-a"
    Then access is denied
    And the reason is "user_disabled"
    # Switching the account back on is all it takes; nobody appoints her again.
    When the account of "user-keti" is reactivated
    Given "user-keti" is signed in
    When a group "Back at work" is created in "crm" of "org-a"
    Then the request answers HTTP 201

  Scenario: Reactivating the account restores the administrative authority
    Given the organization administrator of "org-a" is signed in
    And a group "Before" exists in "crm" of "org-a" as "$before"
    When the account of "user-keti" is disabled
    Given "user-keti" is signed in
    When a group "During" is created in "crm" of "org-a"
    Then the request is refused with HTTP 403
    When the account of "user-keti" is reactivated
    Given "user-keti" is signed in
    When a group "After" is created in "crm" of "org-a" as "$after"
    Then the request answers HTTP 201
    When the groups of "crm" in "org-a" are listed
    Then the listed groups include "$before"
    And the listed groups include "$after"
    And no listed group is named "During"

  Scenario: Authority revoked while the account was off is not restored by reactivation
    Given the Platform Administrator is signed in
    And "user-tamar" is appointed administrator of organization "org-a"
    And "user-tamar" is signed in
    When a group "Before revocation" is created in "crm" of "org-a"
    Then the request answers HTTP 201

    When the account of "user-tamar" is disabled
    Given the Platform Administrator is signed in
    When the administrator role of "user-tamar" in organization "org-a" is revoked
    Then the request answers HTTP 204

    When the account of "user-tamar" is reactivated
    Given "user-tamar" is signed in
    When a group "After reactivation" is created in "crm" of "org-a"
    Then the request is refused with HTTP 403
    And the message mentions "access.group.manage"
    Given the Platform Administrator is signed in
    When the administrators of organization "org-a" are listed
    Then the administrators of the organization do not include "user-tamar"
    And the administrators of the organization include "user-keti"

  Scenario: A disabled Platform Administrator holds no platform authority
    Given the Platform Administrator is signed in
    When the organizations are listed
    Then the request succeeds

    When the account of "user-platform" is disabled
    Given "user-platform" is signed in
    When an organization named "While disabled" is created
    Then the request is refused with HTTP 403
    When product "chat" is enabled for organization "org-b"
    Then the request is refused with HTTP 403
    When "user-tamar" is appointed administrator of organization "org-a"
    Then the request is refused with HTTP 403
    # Platform authority is also what lets them reach another organization's configuration.
    When the roles of "crm" in "org-b" are listed
    Then the request is refused with HTTP 403
    # And none of the refused writes left anything behind.
    Given the account of "user-platform" is reactivated
    And the Platform Administrator is signed in
    When the organizations are listed
    Then exactly 3 organizations are listed
    When the administrators of organization "org-a" are listed
    Then the administrators of the organization do not include "user-tamar"

  Scenario: Reactivating the Platform Administrator restores platform authority
    # The session is opened first and never reissued: the account state alone decides.
    Given the Platform Administrator is signed in
    When the account of "user-platform" is disabled
    Given "user-platform" is signed in
    When an organization named "While disabled" is created
    Then the request is refused with HTTP 403
    When the account of "user-platform" is reactivated
    Given "user-platform" is signed in
    When an organization named "After reactivation" is created
    Then the request answers HTTP 201
    When the organizations are listed
    Then the organization list includes "the organization"
    And exactly 4 organizations are listed

  Scenario: A disabled administrator is denied the administrative permission itself
    # The control plane is protected by the data plane: the guard asks the decision engine, and
    # the engine refuses a disabled account before it looks at any assignment.
    When a gateway asks whether "user-keti" may "access.group.manage" in "access" of "org-a"
    Then access is allowed
    When the account of "user-keti" is disabled
    And a gateway asks whether "user-keti" may "access.group.manage" in "access" of "org-a"
    Then access is denied
    And the reason is "user_disabled"
    And no assignment is reported
    When the account of "user-keti" is reactivated
    And a gateway asks whether "user-keti" may "access.group.manage" in "access" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-access-manager"

  Scenario: One administrator being switched off does not affect another organization's
    Given the Platform Administrator is signed in
    And "user-tamar" is appointed administrator of organization "org-a"
    When the account of "user-keti" is disabled
    Given "user-tamar" is signed in
    When a group "Still working" is created in "crm" of "org-a"
    Then the request answers HTTP 201
    Given the organization administrator of "org-b" is signed in
    When the roles of "crm" in "org-b" are listed
    Then the request succeeds

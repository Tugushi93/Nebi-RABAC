Feature: A role shared by two groups
  One role may be handed to several groups. The role is shared; the assignments are not.

  Editing the role reaches everybody who holds it, which is the point of sharing one. Editing an
  assignment — or a membership — reaches only the group it belongs to, which is what keeps one
  desk's change from becoming another desk's surprise.

  Background:
    Given the organization administrator of "org-a" is signed in
    And a custom role "Shared Desk" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$role"
    And a group "Desk A" exists in "crm" of "org-a" as "$deskA"
    And a group "Desk B" exists in "crm" of "org-a" as "$deskB"
    And role "$role" is assigned to group "$deskA" in "crm" of "org-a" as "$assignmentA"
    And role "$role" is assigned to group "$deskB" in "crm" of "org-a" as "$assignmentB"
    And "user-bidzina" is a member of group "$deskA" in "crm" of "org-a"
    And "user-tamar" is a member of group "$deskB" in "crm" of "org-a"

  Scenario: Both users inherit the permissions of the shared role, each through their own assignment
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "$assignmentA"
    When a gateway asks whether "user-tamar" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "$assignmentB"

  Scenario: Adding a permission to the shared role reaches both groups
    When permission "crm.customer.update" is attached to role "$role" in "crm" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignmentA"
    When a gateway asks whether "user-tamar" may "crm.customer.update" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignmentB"

  Scenario: Removing a permission from the shared role reaches both groups
    When permission "crm.customer.read" is removed from role "$role" in "crm" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When a gateway asks whether "user-tamar" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"

  Scenario: Unassigning the role from one group leaves the other group untouched
    When role "$role" is unassigned from group "$deskA" in "crm" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When a gateway asks whether "user-tamar" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "$assignmentB"
    When group "$deskB" is read in "crm" of "org-a"
    Then the group holds roles "$role"

  Scenario: Removing a user from one group leaves the members of the other alone
    When "user-bidzina" is removed from group "$deskA" in "crm" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    When a gateway asks whether "user-tamar" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    When group "$deskB" is read in "crm" of "org-a"
    Then the group has members "user-tamar"

  Scenario: Deleting one group leaves the shared role and the other group intact
    When group "$deskA" is deleted in "crm" of "org-a"
    Then the request answers HTTP 204
    When role "$role" is read in "crm" of "org-a"
    Then the request succeeds
    And the role carries permissions "crm.customer.read"
    When a gateway asks whether "user-tamar" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "$assignmentB"

  Scenario: A user in both groups holds the permission through both assignments
    Given "user-tamar" is a member of group "$deskA" in "crm" of "org-a"
    When a gateway asks whether "user-tamar" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "$assignmentA, $assignmentB"
    When role "$role" is unassigned from group "$deskA" in "crm" of "org-a"
    And a gateway asks whether "user-tamar" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "$assignmentB"

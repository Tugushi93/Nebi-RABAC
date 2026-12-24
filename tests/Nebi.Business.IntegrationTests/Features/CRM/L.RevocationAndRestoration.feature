Feature: Revocation and restoration
  Every link in the chain can be broken, and breaking any one of them denies on the very next
  decision. Restoring it allows again.

  Each scenario checks the decision and the stored configuration after the change, because a
  revocation that only looks right in one of the two is not a revocation.

  Background:
    Given the organization administrator of "org-a" is signed in
    And a custom role "Desk" exists in "crm" of "org-a" with permissions "crm.customer.read, crm.customer.update" as "$role"
    And a group "Desk" exists in "crm" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "crm" of "org-a"

  Scenario: Removing one permission from a role leaves the others in force
    When permission "crm.customer.update" is removed from role "$role" in "crm" of "org-a"
    Then the request answers HTTP 204
    When role "$role" is read in "crm" of "org-a"
    Then the role carries permissions "crm.customer.read"
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the effective permissions are "crm.customer.read"

  Scenario: Removing every permission leaves a role that grants nothing
    When permission "crm.customer.read" is removed from role "$role" in "crm" of "org-a"
    And permission "crm.customer.update" is removed from role "$role" in "crm" of "org-a"
    Then the request answers HTTP 204
    When role "$role" is read in "crm" of "org-a"
    Then the role carries no permissions
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then no permissions are held
    And the effective access reports 1 assignment
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    And no assignment is reported

  Scenario: Removing the role from the group revokes everything it carried
    When role "$role" is unassigned from group "$group" in "crm" of "org-a"
    Then the request answers HTTP 204
    When group "$group" is read in "crm" of "org-a"
    Then the group holds no roles
    And the group has members "user-bidzina"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then nothing is held

  Scenario: Removing the user from the group revokes their access and nobody else's
    Given "user-nino" is a member of group "$group" in "crm" of "org-a"
    When "user-bidzina" is removed from group "$group" in "crm" of "org-a"
    Then the request answers HTTP 204
    When group "$group" is read in "crm" of "org-a"
    Then the group has members "user-nino"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When a gateway asks whether "user-nino" may "crm.customer.update" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"

  Scenario: Deleting the group revokes the access it carried
    When group "$group" is deleted in "crm" of "org-a"
    Then the request answers HTTP 204
    When group "$group" is read in "crm" of "org-a"
    Then the request is refused with HTTP 404
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    And no assignment is reported
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then nothing is held
    # The role outlives the group that held it.
    When role "$role" is read in "crm" of "org-a"
    Then the request succeeds
    And the role carries permissions "crm.customer.read, crm.customer.update"

  Scenario: Every removed relationship can be restored
    When permission "crm.customer.read" is removed from role "$role" in "crm" of "org-a"
    And a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    When permission "crm.customer.read" is attached to role "$role" in "crm" of "org-a"
    And a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed

    When "user-bidzina" is removed from group "$group" in "crm" of "org-a"
    And a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    When "user-bidzina" is added to group "$group" in "crm" of "org-a"
    And a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed

    When role "$role" is unassigned from group "$group" in "crm" of "org-a"
    And a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    When role "$role" is assigned to group "$group" in "crm" of "org-a" as "$second"
    And a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "$second"

  Scenario: A permission held through two assignments survives losing one of them
    Given a custom role "Second Desk" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$secondRole"
    And a group "Second Desk" exists in "crm" of "org-a" as "$secondGroup"
    And role "$secondRole" is assigned to group "$secondGroup" in "crm" of "org-a" as "$secondAssignment"
    And "user-bidzina" is a member of group "$secondGroup" in "crm" of "org-a"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "$assignment, $secondAssignment"

    # One of the two goes. The permission is still held through the other.
    When role "$secondRole" is unassigned from group "$secondGroup" in "crm" of "org-a"
    And a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "$assignment"

    # The last one goes. Now there is nothing.
    When "user-bidzina" is removed from group "$group" in "crm" of "org-a"
    And a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    And no assignment is reported

    # Restoring either one restores the access.
    When role "$secondRole" is assigned to group "$secondGroup" in "crm" of "org-a" as "$restored"
    And a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "$restored"

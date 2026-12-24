Feature: Permission inheritance
  A user holds a product permission because a group they belong to carries a role that carries
  it. Every link in that chain is necessary, and nothing else grants anything.

  These scenarios build each shape of the chain through the real API and check both halves of the
  answer: what the decision engine says, and what the effective-access read says. The two must
  agree, and the effective set must be the union of what the user holds — with no duplicates,
  however many roles happen to carry the same key.

  Background:
    Given the organization administrator of "org-a" is signed in

  Scenario: A user in no group holds nothing
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the request succeeds
    And nothing is held
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    And no assignment is reported

  Scenario: A user in a group that carries no role holds nothing
    Given a group "Empty" exists in "crm" of "org-a" as "$group"
    And "user-bidzina" is a member of group "$group" in "crm" of "org-a"
    When group "$group" is read in "crm" of "org-a"
    Then the request succeeds
    And the group has members "user-bidzina"
    And the group holds no roles
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then nothing is held
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"

  Scenario: A group carrying a role with no permissions grants nothing
    Given a custom role "Hollow" exists in "crm" of "org-a" as "$role"
    And a group "Hollow holders" exists in "crm" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "crm" of "org-a"
    When role "$role" is read in "crm" of "org-a"
    Then the role carries no permissions
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    And no assignment is reported
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then no permissions are held
    And the effective access reports 1 assignment

  Scenario: A role with one permission grants exactly that permission
    Given a custom role "Reader" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$role"
    And a group "Readers" exists in "crm" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "crm" of "org-a"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And the reason is "allowed"
    And access is granted through assignment "$assignment"
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the effective permissions are "crm.customer.read"

  Scenario: A role with several permissions grants all of them and nothing else
    Given a custom role "Editor" exists in "crm" of "org-a" with permissions "crm.customer.read, crm.customer.create, crm.customer.update" as "$role"
    And a group "Editors" exists in "crm" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "crm" of "org-a"
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the effective permissions are "crm.customer.read, crm.customer.create, crm.customer.update"
    When a gateway asks whether "user-bidzina" may "crm.customer.list" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"

  Scenario: One group holding two roles grants the union of both
    Given a custom role "Reader" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$reader"
    And a custom role "Creator" exists in "crm" of "org-a" with permissions "crm.customer.create" as "$creator"
    And a group "Desk" exists in "crm" of "org-a" as "$group"
    And role "$reader" is assigned to group "$group" in "crm" of "org-a" as "$readAssignment"
    And role "$creator" is assigned to group "$group" in "crm" of "org-a" as "$createAssignment"
    And "user-bidzina" is a member of group "$group" in "crm" of "org-a"
    When group "$group" is read in "crm" of "org-a"
    Then the group holds roles "$reader, $creator"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "$readAssignment"
    When a gateway asks whether "user-bidzina" may "crm.customer.create" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "$createAssignment"
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the effective permissions are "crm.customer.read, crm.customer.create"

  Scenario: Two groups with different roles grant the union of both
    Given a custom role "Reader" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$reader"
    And a custom role "Creator" exists in "crm" of "org-a" with permissions "crm.customer.create" as "$creator"
    And a group "Readers" exists in "crm" of "org-a" as "$readers"
    And a group "Creators" exists in "crm" of "org-a" as "$creators"
    And role "$reader" is assigned to group "$readers" in "crm" of "org-a" as "$readAssignment"
    And role "$creator" is assigned to group "$creators" in "crm" of "org-a" as "$createAssignment"
    And "user-bidzina" is a member of group "$readers" in "crm" of "org-a"
    And "user-bidzina" is a member of group "$creators" in "crm" of "org-a"
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the effective permissions are "crm.customer.read, crm.customer.create"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "$readAssignment"

  Scenario: Two groups sharing one role report both assignments and no duplicate permission
    # The same role assigned twice is two assignments. Both carry the permission, so both are reported
    # — and the effective permission set still names the key once.
    Given a custom role "Reader" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$role"
    And a group "Desk A" exists in "crm" of "org-a" as "$deskA"
    And a group "Desk B" exists in "crm" of "org-a" as "$deskB"
    And role "$role" is assigned to group "$deskA" in "crm" of "org-a" as "$assignmentA"
    And role "$role" is assigned to group "$deskB" in "crm" of "org-a" as "$assignmentB"
    And "user-bidzina" is a member of group "$deskA" in "crm" of "org-a"
    And "user-bidzina" is a member of group "$deskB" in "crm" of "org-a"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "$assignmentA, $assignmentB"
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the effective permissions are "crm.customer.read"

  Scenario: Two roles carrying the same permission report both assignments without duplicating it
    Given a custom role "Reader" exists in "crm" of "org-a" with permissions "crm.customer.read" as "$reader"
    And a custom role "Senior Reader" exists in "crm" of "org-a" with permissions "crm.customer.read, crm.customer.list" as "$senior"
    And a group "Desk" exists in "crm" of "org-a" as "$group"
    And role "$reader" is assigned to group "$group" in "crm" of "org-a" as "$readAssignment"
    And role "$senior" is assigned to group "$group" in "crm" of "org-a" as "$seniorAssignment"
    And "user-bidzina" is a member of group "$group" in "crm" of "org-a"
    When a gateway asks whether "user-bidzina" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "$readAssignment, $seniorAssignment"
    When a gateway asks whether "user-bidzina" may "crm.customer.list" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "$seniorAssignment"
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the effective permissions are "crm.customer.read, crm.customer.list"

  Scenario: Overlapping permission sets produce a union, not a multiset
    Given a custom role "Left" exists in "crm" of "org-a" with permissions "crm.customer.read, crm.customer.list" as "$left"
    And a custom role "Right" exists in "crm" of "org-a" with permissions "crm.customer.list, crm.customer.create" as "$right"
    And a group "Overlap" exists in "crm" of "org-a" as "$group"
    And role "$left" is assigned to group "$group" in "crm" of "org-a" as "$leftAssignment"
    And role "$right" is assigned to group "$group" in "crm" of "org-a" as "$rightAssignment"
    And "user-bidzina" is a member of group "$group" in "crm" of "org-a"
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then the effective permissions are "crm.customer.read, crm.customer.list, crm.customer.create"
    When a gateway asks whether "user-bidzina" may "crm.customer.list" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "$leftAssignment, $rightAssignment"

  Scenario: A permission carried by no assigned role is denied however much else the user holds
    Given a custom role "Reader" exists in "crm" of "org-a" with permissions "crm.customer.read, crm.customer.list" as "$role"
    And a group "Readers" exists in "crm" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "crm" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "crm" of "org-a"
    When a gateway asks whether "user-bidzina" may "crm.customer.update" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    And no assignment is reported

  Scenario: Membership of a group in another product grants nothing in this one
    # The group, the role and the permission all exist — in chat. The question is asked in crm.
    Given a custom role "Chat Reader" exists in "chat" of "org-a" with permissions "chat.message.read" as "$role"
    And a group "Chat Desk" exists in "chat" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "chat" of "org-a" as "$assignment"
    And "user-bidzina" is a member of group "$group" in "chat" of "org-a"
    When a gateway asks whether "user-bidzina" may "chat.message.read" in "chat" of "org-a"
    Then access is allowed
    When the effective access of "user-bidzina" in "crm" of "org-a" is read
    Then nothing is held

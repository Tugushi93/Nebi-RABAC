Feature: Tikito brand matrix
  The brand cases of the Tikito requirement, over the brand layout it names: the platform gives
  Organization A four brands (Brand 1 to Brand 4) and Organization B two (Brand 5 and Brand 6),
  beside the brands each already has. One operator is a member of both organizations. Every case
  is asked through the real decision, the real collection resolution and the real administrative
  read, and the three must agree.

  Background:
    Given the Platform Administrator is signed in
    And a brand "Brand 1" exists in organization "org-a" for products "tikito, hr" as "$brand1"
    And a brand "Brand 2" exists in organization "org-a" for products "tikito, hr" as "$brand2"
    And a brand "Brand 3" exists in organization "org-a" for products "tikito" as "$brand3"
    And a brand "Brand 4" exists in organization "org-a" for products "tikito" as "$brand4"
    And a brand "Brand 5" exists in organization "org-b" for products "tikito" as "$brand5"
    And a brand "Brand 6" exists in organization "org-b" for products "tikito" as "$brand6"
    Given the organization administrator of "org-a" is signed in
    And a custom role "Matrix operator" exists in "tikito" of "org-a" with permissions "tikito.ticket.list, tikito.ticket.read, tikito.ticket.update, tikito.report.read" as "$role"
    And a group "Matrix operators" exists in "tikito" of "org-a" as "$group"
    And role "$role" is assigned to group "$group" in "tikito" of "org-a" as "$assignment"
    And "user-dato" is a member of group "$group" in "tikito" of "org-a"

  Scenario: The operator with Brand 1 only
    When the scope of assignment "$assignment" is set to "Brand" "$brand1" in "tikito" of "org-a"
    Then the request succeeds
    When a gateway asks whether "user-dato" may "tikito.ticket.read" on "Brand" "$brand1" in "tikito" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"
    When a gateway asks whether "user-dato" may "tikito.ticket.read" on "Brand" "$brand2" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a gateway asks whether "user-dato" may "tikito.ticket.read" on "Brand" "$brand5" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a product service resolves the scope of "user-dato" for "tikito.ticket.list" in "tikito" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the brands "$brand1"
    And the scope was collected from assignments "$assignment"
    When the effective access of "user-dato" in "tikito" of "org-a" is read
    Then the effective permissions include "tikito.ticket.read"
    And the effective permissions include "tikito.ticket.list"

  Scenario: The operator with Brand 1 and Brand 2, and a Brand 3 that is not theirs
    When the scope of assignment "$assignment" in "tikito" of "org-a" is set to:
      | Kind  | Value   |
      | Brand | $brand1 |
      | Brand | $brand2 |
    Then the request succeeds
    When a gateway asks whether "user-dato" may "tikito.ticket.update" on "Brand" "$brand1" in "tikito" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-dato" may "tikito.ticket.update" on "Brand" "$brand2" in "tikito" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-dato" may "tikito.ticket.update" on "Brand" "$brand3" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a product service resolves the scope of "user-dato" for "tikito.ticket.update" in "tikito" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the brands "$brand1, $brand2"
    And the scope does not cover all brands of the organization

  Scenario: The operator with every brand of Organization A reaches Brands 1 to 4 and none of Organization B
    When the scope of assignment "$assignment" is set to "AllBrandsOfOrganization" "-" in "tikito" of "org-a"
    Then the request succeeds
    When a gateway asks whether "user-dato" may "tikito.ticket.read" on "Brand" "$brand1" in "tikito" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-dato" may "tikito.ticket.read" on "Brand" "$brand4" in "tikito" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-dato" may "tikito.ticket.read" on "Brand" "$brand5" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a gateway asks whether "user-dato" may "tikito.ticket.read" on "Brand" "$brand6" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a product service resolves the scope of "user-dato" for "tikito.ticket.list" in "tikito" of "org-a"
    Then the scope is unrestricted
    And the scope covers all brands of the organization
    And the scope lists exactly the brands "brand-a-1, brand-a-2, $brand1, $brand2, $brand3, $brand4"
    # Organization B's brands under Organization B: the operator is a member there and holds nothing.
    When a gateway asks whether "user-dato" may "tikito.ticket.read" on "Brand" "$brand5" in "tikito" of "org-b"
    Then access is denied
    And the reason is "no_grant"
    When a product service resolves the scope of "user-dato" for "tikito.ticket.list" in "tikito" of "org-b"
    Then the scope is denied
    And the scope reason is "no_grant"

  Scenario: A reach over Brand 5 in Organization B is decided in B and never in A
    When the scope of assignment "$assignment" is set to "Brand" "$brand1" in "tikito" of "org-a"
    Then the request succeeds
    Given the organization administrator of "org-b" is signed in
    And a custom role "Matrix operator B" exists in "tikito" of "org-b" with permissions "tikito.ticket.update" as "$roleB"
    And a group "Matrix operators B" exists in "tikito" of "org-b" as "$groupB"
    And role "$roleB" is assigned to group "$groupB" in "tikito" of "org-b" as "$assignmentB"
    And "user-dato" is a member of group "$groupB" in "tikito" of "org-b"
    When the scope of assignment "$assignmentB" is set to "Brand" "$brand5" in "tikito" of "org-b"
    Then the request succeeds
    When a gateway asks whether "user-dato" may "tikito.ticket.update" on "Brand" "$brand5" in "tikito" of "org-b"
    Then access is allowed
    And access is granted through assignment "$assignmentB"
    When a gateway asks whether "user-dato" may "tikito.ticket.update" on "Brand" "$brand6" in "tikito" of "org-b"
    Then access is denied
    And the reason is "target_outside_scope"
    When a gateway asks whether "user-dato" may "tikito.ticket.update" on "Brand" "$brand1" in "tikito" of "org-b"
    Then access is denied
    And the reason is "target_outside_scope"
    When a gateway asks whether "user-dato" may "tikito.ticket.update" on "Brand" "$brand5" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a product service resolves the scope of "user-dato" for "tikito.ticket.update" in "tikito" of "org-b"
    Then the scope lists exactly the brands "$brand5"
    When a product service resolves the scope of "user-dato" for "tikito.ticket.update" in "tikito" of "org-a"
    Then the scope lists exactly the brands "$brand1"
    # Organization A's brand cannot even be named as a reach in Organization B.
    When the scope of assignment "$assignmentB" is set to "Brand" "$brand1" in "tikito" of "org-b"
    Then the request is refused with HTTP 400

  Scenario: A disabled brand is unavailable at once, under an explicit row and under the wildcard, and the read says why
    When the scope of assignment "$assignment" in "tikito" of "org-a" is set to:
      | Kind  | Value   |
      | Brand | $brand1 |
      | Brand | $brand2 |
    Then the request succeeds
    Given the Platform Administrator is signed in
    When brand "$brand2" is disabled in organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-dato" may "tikito.ticket.read" on "Brand" "$brand2" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_unavailable"
    When a gateway asks whether "user-dato" may "tikito.ticket.read" on "Brand" "$brand1" in "tikito" of "org-a"
    Then access is allowed
    When a product service resolves the scope of "user-dato" for "tikito.ticket.list" in "tikito" of "org-a"
    Then the scope lists exactly the brands "$brand1"
    # The platform revoked the row that named the disabled brand; Brand 1 keeps the key effective.
    Given the organization administrator of "org-a" is signed in
    When the scope of assignment "$assignment" in "tikito" of "org-a" is read
    Then the assignment has exactly the scopes:
      | Kind  | Value   |
      | Brand | $brand1 |
    When the effective access of "user-dato" in "tikito" of "org-a" is read
    Then the effective permissions include "tikito.ticket.read"
    # The same under the wildcard: the disabled brand drops out of the listing and is refused per target.
    When the scope of assignment "$assignment" is set to "AllBrandsOfOrganization" "-" in "tikito" of "org-a"
    Then the request succeeds
    When a product service resolves the scope of "user-dato" for "tikito.ticket.list" in "tikito" of "org-a"
    Then the scope is unrestricted
    And the scope lists exactly the brands "brand-a-1, brand-a-2, $brand1, $brand3, $brand4"
    When a gateway asks whether "user-dato" may "tikito.ticket.read" on "Brand" "$brand2" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_unavailable"

  Scenario: Withdrawing the only named brand revokes the row, and reactivation is conservative
    When the scope of assignment "$assignment" is set to "Brand" "$brand3" in "tikito" of "org-a"
    Then the request succeeds
    When the effective access of "user-dato" in "tikito" of "org-a" is read
    Then the effective permissions are "tikito.report.read, tikito.ticket.list, tikito.ticket.read, tikito.ticket.update"
    Given the Platform Administrator is signed in
    When brand "$brand3" is withdrawn from "tikito" in organization "org-a"
    Then the request succeeds
    # Unavailable per target; the row that named it is gone, so the collection and the read say "no reach".
    When a gateway asks whether "user-dato" may "tikito.ticket.read" on "Brand" "$brand3" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_unavailable"
    When a product service resolves the scope of "user-dato" for "tikito.ticket.list" in "tikito" of "org-a"
    Then the scope is denied
    And the scope reason is "no_scope_row"
    Given the organization administrator of "org-a" is signed in
    When the scope of assignment "$assignment" in "tikito" of "org-a" is read
    Then the assignment reaches nothing
    When the effective access of "user-dato" in "tikito" of "org-a" is read
    Then the configured permissions are "tikito.report.read, tikito.ticket.list, tikito.ticket.read, tikito.ticket.update"
    And the effective permissions are "tikito.report.read"
    And permission "tikito.ticket.read" is configured but not effective because "no_scope_row"
    And permission "tikito.ticket.list" is configured but not effective because "no_scope_row"
    # Given back to Tikito: the revoked row does not return; an administrator names it again.
    Given the Platform Administrator is signed in
    When brand "$brand3" is made available to "tikito" in organization "org-a"
    Then the request succeeds
    When a gateway asks whether "user-dato" may "tikito.ticket.read" on "Brand" "$brand3" in "tikito" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"
    Given the organization administrator of "org-a" is signed in
    When the scope of assignment "$assignment" is set to "Brand" "$brand3" in "tikito" of "org-a"
    Then the request succeeds
    When a gateway asks whether "user-dato" may "tikito.ticket.read" on "Brand" "$brand3" in "tikito" of "org-a"
    Then access is allowed
    When the effective access of "user-dato" in "tikito" of "org-a" is read
    Then the effective permissions are "tikito.report.read, tikito.ticket.list, tikito.ticket.read, tikito.ticket.update"

  Scenario: A wildcard over no available brand is configured but not effective, and the read names the brand as the reason
    # Organization B has brand-b-1, Brand 5 and Brand 6 in Tikito. The wildcard survives every withdrawal.
    Given the organization administrator of "org-b" is signed in
    And a custom role "Matrix wildcard B" exists in "tikito" of "org-b" with permissions "tikito.ticket.list, tikito.ticket.read" as "$roleB"
    And a group "Matrix wildcard B" exists in "tikito" of "org-b" as "$groupB"
    And role "$roleB" is assigned to group "$groupB" in "tikito" of "org-b" as "$assignmentB"
    And "user-dato" is a member of group "$groupB" in "tikito" of "org-b"
    And the scope of assignment "$assignmentB" is "AllBrandsOfOrganization" "-" in "tikito" of "org-b"
    When a product service resolves the scope of "user-dato" for "tikito.ticket.list" in "tikito" of "org-b"
    Then the scope is unrestricted
    And the scope lists exactly the brands "brand-b-1, $brand5, $brand6"
    When the effective access of "user-dato" in "tikito" of "org-b" is read
    Then the effective permissions are "tikito.ticket.list, tikito.ticket.read"
    Given the Platform Administrator is signed in
    When brand "brand-b-1" is withdrawn from "tikito" in organization "org-b"
    Then the request succeeds
    When brand "$brand5" is withdrawn from "tikito" in organization "org-b"
    Then the request succeeds
    When brand "$brand6" is disabled in organization "org-b"
    Then the request succeeds
    # Nothing is eligible: the listing is restricted over nothing, never unrestricted; every brand is unavailable.
    When a product service resolves the scope of "user-dato" for "tikito.ticket.list" in "tikito" of "org-b"
    Then the scope is restricted
    And the scope lists no brands
    And the scope covers all brands of the organization
    When a gateway asks whether "user-dato" may "tikito.ticket.read" on "Brand" "$brand5" in "tikito" of "org-b"
    Then access is denied
    And the reason is "target_unavailable"
    When a gateway asks whether "user-dato" may "tikito.ticket.read" on "Brand" "$brand6" in "tikito" of "org-b"
    Then access is denied
    And the reason is "target_unavailable"
    Given the organization administrator of "org-b" is signed in
    When the scope of assignment "$assignmentB" in "tikito" of "org-b" is read
    Then the assignment reaches "AllBrandsOfOrganization" "-"
    When the effective access of "user-dato" in "tikito" of "org-b" is read
    Then the configured permissions are "tikito.ticket.list, tikito.ticket.read"
    And no effective permissions are held
    And permission "tikito.ticket.list" is configured but not effective because "target_unavailable"
    And permission "tikito.ticket.read" is configured but not effective because "target_unavailable"
    # One brand given back: the wildcard reaches it at once, and the key is effective again.
    Given the Platform Administrator is signed in
    When brand "$brand5" is made available to "tikito" in organization "org-b"
    Then the request succeeds
    When a gateway asks whether "user-dato" may "tikito.ticket.read" on "Brand" "$brand5" in "tikito" of "org-b"
    Then access is allowed
    And access is granted through assignment "$assignmentB"
    When a product service resolves the scope of "user-dato" for "tikito.ticket.list" in "tikito" of "org-b"
    Then the scope is unrestricted
    And the scope lists exactly the brands "$brand5"
    Given the organization administrator of "org-b" is signed in
    When the effective access of "user-dato" in "tikito" of "org-b" is read
    Then the effective permissions are "tikito.ticket.list, tikito.ticket.read"

  Scenario: A brand that HR has and Tikito was never given is unavailable to Tikito and a reach in HR
    Given the Platform Administrator is signed in
    And a brand "HR only" exists in organization "org-a" for products "hr" as "$hrOnly"
    Given the organization administrator of "org-a" is signed in
    When the scope of assignment "$assignment" is set to "AllBrandsOfOrganization" "-" in "tikito" of "org-a"
    Then the request succeeds
    When a gateway asks whether "user-dato" may "tikito.ticket.read" on "Brand" "$hrOnly" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_unavailable"
    When the available brands of "tikito" in "org-a" are listed
    Then brand "$hrOnly" is listed as not available
    And brand "$brand1" is listed as available
    When the scope of assignment "$assignment" is set to "Brand" "$hrOnly" in "tikito" of "org-a"
    Then the request is refused with HTTP 400
    # HR reaches it through HR's own brand key and HR's own assignment.
    Given a custom role "HR brand desk" exists in "hr" of "org-a" with permissions "hr.brand-report.read" as "$hrRole"
    And a group "HR brand desk" exists in "hr" of "org-a" as "$hrGroup"
    And role "$hrRole" is assigned to group "$hrGroup" in "hr" of "org-a" as "$hrAssignment"
    And "user-dato" is a member of group "$hrGroup" in "hr" of "org-a"
    And the scope of assignment "$hrAssignment" is "Brand" "$hrOnly" in "hr" of "org-a"
    When a gateway asks whether "user-dato" may "hr.brand-report.read" on "Brand" "$hrOnly" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "$hrAssignment"
    When a gateway asks whether "user-dato" may "hr.brand-report.read" on "Brand" "$brand1" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"

  Scenario: A brand created later is in reach of the wildcard and not of an explicit row
    When the scope of assignment "$assignment" is set to "Brand" "$brand1" in "tikito" of "org-a"
    Then the request succeeds
    Given the Platform Administrator is signed in
    When a brand "Brand 7" is created in organization "org-a" for products "tikito" as "$brand7"
    Then the request answers HTTP 201
    When a gateway asks whether "user-dato" may "tikito.ticket.read" on "Brand" "$brand7" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    Given the organization administrator of "org-a" is signed in
    When the scope of assignment "$assignment" is set to "AllBrandsOfOrganization" "-" in "tikito" of "org-a"
    Then the request succeeds
    When a gateway asks whether "user-dato" may "tikito.ticket.read" on "Brand" "$brand7" in "tikito" of "org-a"
    Then access is allowed
    When a product service resolves the scope of "user-dato" for "tikito.ticket.list" in "tikito" of "org-a"
    Then the scope lists exactly the brands "brand-a-1, brand-a-2, $brand1, $brand2, $brand3, $brand4, $brand7"

  Scenario: The listing never exceeds the assignment: every brand it names is allowed and every other is not
    # Giorgi already holds the seeded operator assignment over brand-a-1; this assignment adds Brand 1 and Brand 4.
    Given "user-giorgi" is a member of group "$group" in "tikito" of "org-a"
    When the scope of assignment "$assignment" in "tikito" of "org-a" is set to:
      | Kind  | Value   |
      | Brand | $brand1 |
      | Brand | $brand4 |
    Then the request succeeds
    When a product service resolves the scope of "user-giorgi" for "tikito.ticket.read" in "tikito" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the brands "brand-a-1, $brand1, $brand4"
    And the scope was collected from assignments "assignment-a-tikito-operator, $assignment"
    When a gateway asks whether "user-giorgi" may "tikito.ticket.read" on "Brand" "$brand1" in "tikito" of "org-a"
    Then access is allowed
    And access is granted through assignment "$assignment"
    When a gateway asks whether "user-giorgi" may "tikito.ticket.read" on "Brand" "$brand4" in "tikito" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-giorgi" may "tikito.ticket.read" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-tikito-operator"
    When a gateway asks whether "user-giorgi" may "tikito.ticket.read" on "Brand" "$brand2" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a gateway asks whether "user-giorgi" may "tikito.ticket.read" on "Brand" "$brand3" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a gateway asks whether "user-giorgi" may "tikito.ticket.read" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    # A key only the new assignment carries is reached through the new rows only; the seeded brand is not borrowed.
    When a product service resolves the scope of "user-giorgi" for "tikito.report.read" in "tikito" of "org-a"
    Then the scope is unscoped
    When a gateway asks whether "user-giorgi" may "tikito.ticket.close" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "no_grant"

Feature: Custom roles
  An administrator builds a Custom Role from the permission catalog of one product, inside one
  organization.

  The same role name may exist in two organizations without producing shared behaviour, because
  a role belongs to exactly one organization and one product.

  Background:
    Given the organization administrator of "org-a" is signed in

  Scenario: A Custom Role starts empty and belongs to one organization and product
    When a custom role "Sales Lead" is created in "crm" of "org-a"
    Then the request answers HTTP 201
    And the role is a "Custom" role
    And the role belongs to organization "org-a"
    And the role carries no permissions

  Scenario: A Custom Role can be created with permissions from the product catalog
    When a custom role "Sales Lead" is created in "crm" of "org-a" with permissions "crm.customer.read, crm.customer.create"
    Then the request answers HTTP 201
    And the role carries permissions "crm.customer.read, crm.customer.create"

  Scenario: Permissions can be added and removed
    Given a custom role "Sales Lead" exists in "crm" of "org-a"
    When permission "crm.customer.update" is attached to role "the role" in "crm" of "org-a"
    Then the request answers HTTP 204
    When role "the role" is read in "crm" of "org-a"
    Then the role carries permissions "crm.customer.update"
    When permission "crm.customer.update" is removed from role "the role" in "crm" of "org-a"
    Then the request answers HTTP 204
    When role "the role" is read in "crm" of "org-a"
    Then the role carries no permissions

  Scenario: A Custom Role can be renamed
    Given a custom role "Sales Lead" exists in "crm" of "org-a"
    When role "the role" is renamed to "Senior Sales Lead" in "crm" of "org-a"
    Then the request succeeds
    When role "the role" is read in "crm" of "org-a"
    Then the request succeeds
    And the role is named "Senior Sales Lead"
    And the role is a "Custom" role

  Scenario: A Custom Role can be deleted once no group holds it
    Given a custom role "Sales Lead" exists in "crm" of "org-a"
    And a group "Sales" exists in "crm" of "org-a"
    And role "the role" is assigned to group "the group" in "crm" of "org-a"
    When role "the role" is deleted in "crm" of "org-a"
    Then the request is refused with HTTP 409
    And the message mentions "still assigned to"
    When role "the role" is unassigned from group "the group" in "crm" of "org-a"
    Then the request answers HTTP 204
    When role "the role" is deleted in "crm" of "org-a"
    Then the request answers HTTP 204

  Scenario: A permission of another product cannot be attached
    Given a custom role "Sales Lead" exists in "crm" of "org-a"
    When permission "hr.employee.read" is attached to role "the role" in "crm" of "org-a"
    Then the request is refused with HTTP 400
    And the message mentions "belongs to product hr"

  Scenario: An invented permission key cannot be attached
    # Neither administrative tier can mint a key: an invented one is a key no product checks.
    Given a custom role "Sales Lead" exists in "crm" of "org-a"
    When permission "crm.customer.teleport" is attached to role "the role" in "crm" of "org-a"
    Then the request is refused with HTTP 404
    When role "the role" is read in "crm" of "org-a"
    Then the role carries no permissions
    When the permission catalog of "crm" in "org-a" is listed
    Then the permission catalog does not contain "crm.customer.teleport"

  Scenario: A role of another organization cannot be read
    When role "role-b-crm-administrator" is read in "crm" of "org-a"
    Then the request is refused with HTTP 404
    And the message mentions "role-b-crm-administrator"

  Scenario: A role of another organization cannot be modified
    When permission "crm.customer.list" is attached to role "role-b-crm-administrator" in "crm" of "org-a"
    Then the request is refused with HTTP 404
    # And the refusal changed nothing: read from its own organization, the role is as it was.
    Given the organization administrator of "org-b" is signed in
    When role "role-b-crm-administrator" is read in "crm" of "org-b"
    Then the role carries permissions "crm.customer.list, crm.customer.read, crm.customer.create, crm.customer.update"

  Scenario: A role of another organization is not even listed
    When the roles of "crm" in "org-a" are listed
    Then the request succeeds
    And the listed roles include "role-a-crm-administrator"
    And the listed roles do not include "role-b-crm-administrator"
    And every listed role belongs to organization "org-a"

  Scenario: The same role name exists independently in two organizations
    # Both organizations seed a Custom "Sales Manager" with different permission sets.
    When role "role-a-crm-sales-manager" is read in "crm" of "org-a"
    Then the role carries permissions "crm.customer.read, crm.customer.create, crm.customer.update"
    Given the organization administrator of "org-b" is signed in
    When role "role-b-crm-sales-manager" is read in "crm" of "org-b"
    Then the role carries permissions "crm.customer.list, crm.customer.read"

  Scenario: A role of another product is not addressable
    When role "role-a-hr-manager" is read in "crm" of "org-a"
    Then the request is refused with HTTP 404

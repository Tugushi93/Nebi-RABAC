Feature: The Extended development dataset over the real HTTP APIs
  The Extended seed profile is what a developer sees in Swagger and what the React Access Manager
  will be tested against: six organizations, more than two hundred people, thirty brands, five
  products. These scenarios start the host on the Extended profile (@extended-seed) and verify the
  representative users and the organization matrix through the same endpoints a client uses. The
  last scenario shows that the automated suite's own default is still the Minimal fixture.

  @extended-seed
  Scenario: The Extended profile is what the host serves: the people, the organizations and the brands are there
    When the development users are listed
    Then the request succeeds
    And at least 200 development users are listed
    And development user "user-keti" is listed with status "Active"
    And development user "user-elene-japaridze" is listed with status "Active"
    And development user "user-badri-lomtadze" is listed with status "Disabled"
    And development user "user-emre-yilmaz" may select organization "org-tr" for products "access-management, chat, crm, hr, tikito"
    And development user "user-leyla-mammadova" may select organization "org-az" for products "access-management, chat, crm, tikito"
    And development user "user-armen-sargsyan" may select organization "org-am" for products "access-management, chat, hr"
    And development user "user-lika-chanturia" may not select organization "org-b"
    Given the Platform Administrator is signed in
    When the organizations are listed
    Then exactly 6 organizations are listed
    And the organization list includes "org-am"
    And the organization list includes "org-az"
    And the organization list includes "org-tr"
    When the brands of organization "org-az" are listed
    Then the listed brands include "brand-az-1"
    And the listed brands include "brand-az-8"
    When the brands of "tikito" in organization "org-a" are listed by the platform
    Then brand "brand-a-7" is listed as not available
    And brand "brand-a-3" is listed as available
    And brand "brand-a-9" is listed as not available

  @extended-seed
  Scenario: Scenario A holds something in all four products of org-a and nothing crosswise
    When a gateway asks whether "user-elene-japaridze" may "hr.vacation.approve" on "Person" "emp-a-payroll-3" in "hr" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-finance-managers-extended"
    When a gateway asks whether "user-elene-japaridze" may "hr.vacation.approve" on "Person" "emp-a-backend-2" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a product service resolves the scope of "user-elene-japaridze" for "tikito.ticket.list" in "tikito" of "org-a"
    Then the scope is restricted
    And the scope lists exactly the brands "brand-a-1, brand-a-2"
    When a gateway asks whether "user-elene-japaridze" may "chat.message.send" in "chat" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-elene-japaridze" may "chat.message.read" in "chat" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When a gateway asks whether "user-elene-japaridze" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-elene-japaridze" may "crm.customer.update" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"

  @extended-seed
  Scenario: Scenarios B and C — one person, two organizations, two different kinds of access
    When a product service resolves the scope of "user-irakli-maisuradze" for "hr.employee.update" in "hr" of "org-a"
    Then the scope is unrestricted
    And the scope covers everyone in the organization
    When a product service resolves the scope of "user-irakli-maisuradze" for "hr.employee.read" in "hr" of "org-b"
    Then the scope is restricted
    And the scope lists exactly the persons "emp-b-engineering-2"
    When a gateway asks whether "user-irakli-maisuradze" may "hr.employee.update" on "Person" "emp-b-engineering-1" in "hr" of "org-b"
    Then access is denied
    And the reason is "no_grant"
    When a gateway asks whether "user-sopho-tsereteli" may "tikito.ticket.assign" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-sopho-tsereteli" may "crm.customer.update" in "crm" of "org-b"
    Then access is allowed
    When a gateway asks whether "user-sopho-tsereteli" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"
    When a gateway asks whether "user-sopho-tsereteli" may "tikito.ticket.read" on "Brand" "brand-b-1" in "tikito" of "org-b"
    Then access is denied
    And the reason is "no_grant"

  @extended-seed
  Scenario: Scenario D — different reaches per key in HR and in Tikito
    When a gateway asks whether "user-nika-gelovani" may "hr.employee.read" on "Person" "emp-a-accounting-3" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-nika-gelovani" may "hr.employee.update" on "Person" "emp-a-accounting-3" in "hr" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a gateway asks whether "user-nika-gelovani" may "hr.employee.update" on "Person" "emp-a-frontend-2" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-nika-gelovani" may "tikito.ticket.read" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-nika-gelovani" may "tikito.ticket.close" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a gateway asks whether "user-nika-gelovani" may "tikito.ticket.close" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is allowed
    When a product service resolves the scope of "user-nika-gelovani" for "tikito.ticket.read" in "tikito" of "org-a"
    Then the scope lists exactly the brands "brand-a-1"

  @extended-seed
  Scenario: Scenarios E, F and G — nothing held, disabled account, disabled membership
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-teona-khutsishvili" in "hr" of "org-a" is read
    Then nothing is held
    When the effective access of "user-teona-khutsishvili" in "crm" of "org-a" is read
    Then nothing is held
    When the effective access of "user-badri-lomtadze" in "hr" of "org-a" is read
    Then the configured permissions include "hr.employee.read"
    And no effective permissions are held
    And the effective access reason is "user_disabled"
    When a development token is requested for "user-badri-lomtadze" in "org-a" for product "hr"
    Then the token is refused with reason "user_disabled"
    When a gateway asks whether "user-lika-chanturia" may "hr.employee.read" on "Person" "emp-a-administration-2" in "hr" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-lika-chanturia" may "hr.employee.read" on "Person" "emp-b-sales-2" in "hr" of "org-b"
    Then access is denied
    And the reason is "organization_not_a_member"
    When a development token is requested for "user-lika-chanturia" in "org-b" for product "hr"
    Then the token is refused with reason "organization_not_a_member"

  @extended-seed
  Scenario: Scenario H — one key through two independent assignments, and removing one keeps the access
    When a gateway asks whether "user-otar-gigauri" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And the assignments considered were "assignment-a-customer-readers-second, assignment-a-customer-viewers"
    Given the organization administrator of "org-a" is signed in
    When role "role-a-crm-customer-viewer" is unassigned from group "grp-a-customer-readers-second" in "crm" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-otar-gigauri" may "crm.customer.read" in "crm" of "org-a"
    Then access is allowed
    And access is granted through assignment "assignment-a-customer-viewers"
    When role "role-a-crm-customer-viewer" is unassigned from group "grp-a-customer-viewers" in "crm" of "org-a"
    Then the request answers HTTP 204
    When a gateway asks whether "user-otar-gigauri" may "crm.customer.read" in "crm" of "org-a"
    Then access is denied
    And the reason is "no_grant"

  @extended-seed
  Scenario: The organization and product matrix — enabled, disabled and missing subscriptions, and the disabled organization
    Given the organization administrator of "org-az" is signed in as "user-leyla-mammadova"
    When the access management context is read
    Then the context lists exactly the products "chat, crm, tikito"
    Given the organization administrator of "org-am" is signed in as "user-armen-sargsyan"
    When the access management context is read
    Then the context lists exactly the products "chat, hr"
    Given the organization administrator of "org-tr" is signed in as "user-emre-yilmaz"
    When the access management context is read
    Then the context lists exactly the products "chat, crm, hr, tikito"
    # Nebi Azerbaijan's HR is a disabled subscription (retained roles), Nebi Armenia's Tikito a missing one.
    When a gateway asks whether "user-leyla-mammadova" may "hr.profile.read" in "hr" of "org-az"
    Then access is denied
    And the reason is "product_not_enabled_for_organization"
    When a gateway asks whether "user-armen-sargsyan" may "tikito.report.read" in "tikito" of "org-am"
    Then access is denied
    And the reason is "product_not_enabled_for_organization"
    When a gateway asks whether "user-pierre-dubois" may "chat.message.read" in "chat" of "org-b"
    Then access is denied
    And the reason is "product_not_enabled_for_organization"
    # The disabled organization keeps its configuration and refuses everything.
    When a gateway asks whether "user-nukri-metreveli" may "hr.profile.read" in "hr" of "org-c"
    Then access is denied
    And the reason is "organization_disabled"
    When a development token is requested for "user-nukri-metreveli" in "org-c" for product "hr"
    Then the token is refused with reason "organization_disabled"
    Given the Platform Administrator is signed in
    When the effective access of "user-nukri-metreveli" in "hr" of "org-c" is read
    Then the request succeeds
    And the configured permissions include "hr.employee.update"
    And no effective permissions are held
    And the effective access reason is "organization_disabled"

  @extended-seed
  Scenario: Tikito brand cases of the Extended dataset through HTTP
    # The critical same-assignment case is seeded: Rati reads brand-a-1 and deletes brand-a-2.
    When a gateway asks whether "user-rati-mikeladze" may "tikito.ticket.read" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is allowed
    When a gateway asks whether "user-rati-mikeladze" may "tikito.ticket.read" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a gateway asks whether "user-rati-mikeladze" may "tikito.ticket.delete" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_outside_scope"
    When a gateway asks whether "user-rati-mikeladze" may "tikito.ticket.delete" on "Brand" "brand-a-2" in "tikito" of "org-a"
    Then access is allowed
    # A retained row over a disabled brand, a brand withdrawn from Tikito, a brand Tikito never had.
    When a gateway asks whether "user-mate-tabatadze" may "tikito.ticket.update" on "Brand" "brand-a-6" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_unavailable"
    When a gateway asks whether "user-lasha-kobakhidze" may "tikito.ticket.read" on "Brand" "brand-a-7" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_unavailable"
    When a gateway asks whether "user-lasha-kobakhidze" may "tikito.ticket.read" on "Brand" "brand-a-9" in "tikito" of "org-a"
    Then access is denied
    And the reason is "target_unavailable"
    When a product service resolves the scope of "user-lasha-kobakhidze" for "tikito.ticket.list" in "tikito" of "org-a"
    Then the scope is unrestricted
    And the scope lists exactly the brands "brand-a-1, brand-a-2, brand-a-3, brand-a-4, brand-a-5"
    # Configured brand permissions without a reach.
    When a gateway asks whether "user-beka-kiknadze" may "tikito.ticket.read" on "Brand" "brand-a-1" in "tikito" of "org-a"
    Then access is denied
    And the reason is "no_scope_row"
    Given the organization administrator of "org-a" is signed in
    When the effective access of "user-beka-kiknadze" in "tikito" of "org-a" is read
    Then the configured permissions include "tikito.ticket.update"
    And permission "tikito.ticket.update" is configured but not effective because "no_scope_row"

  Scenario: Without the tag the suite runs on the Minimal fixture
    When the development users are listed
    Then the request succeeds
    And at most 20 development users are listed
    And development user "user-elene-japaridze" is not listed
    Given the Platform Administrator is signed in
    When the organizations are listed
    Then exactly 3 organizations are listed

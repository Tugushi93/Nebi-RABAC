Feature: The collection scope endpoint is protected exactly like the decision endpoint
  POST /authz/resolve-scope answers the same callers as POST /authz/decide: product services, out
  of process. Where a service credential is configured, both require it; a rejected peer gets
  HTTP 401 and no reach, which a service reads as a dependency failure and never as "list
  everything". Nothing in a user token is consulted by either endpoint.

  @service-token
  Scenario: Where a service credential is configured, the scope endpoint requires it
    When a product service resolves the scope of "user-nino" for "hr.employee.update" in "hr" of "org-a"
    Then the scope endpoint answers HTTP 401
    And no scope is offered

  @service-token
  Scenario: The configured service credential is accepted by the scope endpoint
    When a product service resolves with the service token "scenario-gateway-token" the scope of "user-nino" for "hr.employee.update" in "hr" of "org-a"
    Then the scope endpoint answers HTTP 200
    And the scope is restricted
    And the scope lists exactly the directory groups "dg-a-finance"

  @service-token
  Scenario: A wrong service credential is refused by the scope endpoint
    When a product service resolves with the service token "not-the-gateway-token" the scope of "user-nino" for "hr.employee.update" in "hr" of "org-a"
    Then the scope endpoint answers HTTP 401
    And no scope is offered

  @service-token
  Scenario: One credential guards both endpoints, and a refusal on one is a refusal on the other
    When a gateway asks whether "user-nino" may "hr.employee.update" on "Person" "emp-a-finance-1" in "hr" of "org-a"
    Then the decision endpoint answers HTTP 401
    And no verdict is offered
    When a product service resolves the scope of "user-nino" for "hr.employee.update" in "hr" of "org-a"
    Then the scope endpoint answers HTTP 401
    And no scope is offered
    When a gateway asks with the service token "scenario-gateway-token" whether "user-nino" may "hr.profile.read" in "hr" of "org-a"
    Then the decision endpoint answers HTTP 200
    And access is allowed
    When a product service resolves with the service token "scenario-gateway-token" the scope of "user-nino" for "hr.profile.read" in "hr" of "org-a"
    Then the scope endpoint answers HTTP 200
    And the scope is unscoped

  Scenario: Without a configured credential the scope endpoint answers every well-formed question and refuses an incomplete one
    When a product service resolves the scope of "user-nino" for "hr.employee.update" in "hr" of "org-a"
    Then the scope endpoint answers HTTP 200
    And the scope is restricted
    When a product service resolves the scope of "user-nobody" for "hr.employee.update" in "hr" of "org-a"
    Then the scope endpoint answers HTTP 200
    And the scope is denied
    And the scope reason is "unknown_user"
    When a product service resolves the scope with no permission key for "user-nino" in "hr" of "org-a"
    Then the scope endpoint answers HTTP 400
    And no scope is offered

  Scenario: An organization or a product that does not exist is answered with its own reason by both endpoints
    When a gateway asks whether "user-nino" may "hr.profile.read" in "hr" of "org-nowhere"
    Then the decision endpoint answers HTTP 200
    And access is denied
    And the reason is "unknown_organization"
    And no assignment is reported
    When a product service resolves the scope of "user-nino" for "hr.profile.read" in "hr" of "org-nowhere"
    Then the scope endpoint answers HTTP 200
    And the scope is denied
    And the scope reason is "unknown_organization"
    When a gateway asks whether "user-nino" may "hr.profile.read" in "nowhere" of "org-a"
    Then the decision endpoint answers HTTP 200
    And access is denied
    And the reason is "unknown_product"
    When a product service resolves the scope of "user-nino" for "hr.profile.read" in "nowhere" of "org-a"
    Then the scope endpoint answers HTTP 200
    And the scope is denied
    And the scope reason is "unknown_product"
    # The gate order is the same on both endpoints: the organization is examined before the product.
    When a gateway asks whether "user-nino" may "hr.profile.read" in "nowhere" of "org-nowhere"
    Then the reason is "unknown_organization"
    When a product service resolves the scope of "user-nino" for "hr.profile.read" in "nowhere" of "org-nowhere"
    Then the scope reason is "unknown_organization"

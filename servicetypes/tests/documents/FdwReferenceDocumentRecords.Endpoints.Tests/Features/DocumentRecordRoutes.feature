@nonparallelizable @FDW-9062
Feature: A person reads and changes an organization's document definitions, requirements and reminders over the routes of a host
  The routes under /organizations/{OrganizationId}/document-records list, save and remove the definitions of one kind, list the requirements an
  organization holds (by status) with what happened to each, record a step of a requirement as the signed-in caller, and list the reminders sent. A kind the
  routes do not know is refused 20458, a body that is not the kind's shape 20459, and what the store refuses is answered as the store gave it. A route that reads
  needs organizations:read, a route that saves, removes or records needs organizations:write.

  These scenarios run the real endpoint closures of FdwReferenceDocumentRecords.Endpoints, routed as a host routes them, over the real route bases of
  Fdw.Documents.Records.Endpoints and the real kinds. Only what lies outside the routes is stood in: the store an organization's records are kept in, which holds
  its definitions, requirements, history and reminders in memory. The storage itself is FDW-9096.

  Background:
    Given a host serving the document record routes for an organization, with "Alice" who may read and write and "Eve" who may only read

  Scenario: A kind's definitions are listed with their level and whether each is in force
    Given the platform defines the workflow "intake", the tenant the workflow "review" and the organization the workflow "filing"
    When "Alice" reads the definitions of the kind "Workflow"
    Then the host answers 200
    And the answer is of the kind "Workflow" and lists "intake" at "Platform", "review" at "Tenant" and "filing" at "Organization", every one in force

  Scenario: The kinds of definition the routes know are listed, the requirement statuses and outcomes among them
    When "Alice" reads the kinds the routes know
    Then the host answers 200
    And the answer lists the kinds the routes know, among them "RequirementStatus" and "RequirementOutcome"

  Scenario: An organization's definition takes the place of the platform's
    Given the platform defines the workflow "intake" and the organization defines the workflow "intake" too
    When "Alice" reads the definitions of the kind "Workflow"
    Then the host answers 200
    And the workflow "intake" at "Platform" is not in force and at "Organization" is in force

  Scenario Outline: A kind the routes do not know is refused 20458 on every route that takes one
    When "Alice" sends <verb> to the definitions of the kind "Colour"
    Then the host answers 400
    And the refusal is "20458"
    And the refusal lists the kinds the routes know

    Examples:
      | verb   |
      | GET    |
      | POST   |
      | DELETE |

  Scenario: A definition is saved at the organization from the body and reads back
    When "Alice" saves the workflow "filing" at the organization
    Then the host answers 200
    And the answer is the workflow "filing" held by the organization
    When "Alice" reads the definitions of the kind "Workflow"
    Then the answer lists "filing" at "Organization", every one in force

  Scenario: A definition is saved at the tenant when the request says so
    When "Alice" saves the workflow "review" at the tenant
    Then the host answers 200
    And the answer is the workflow "review" held by the tenant alone
    When "Alice" reads the definitions of the kind "Workflow"
    Then the answer lists "review" at "Tenant", every one in force

  Scenario: A body that is not the kind's shape is refused 20459
    When "Alice" saves a reminder rule that starts at a point of the kind "Nowhere"
    Then the host answers 400
    And the refusal is "20459"
    When "Alice" saves a workflow whose code is a number
    Then the host answers 400
    And the refusal is "20459"

  Scenario: What the store refuses on a save is answered as the store gave it
    Given the store refuses to hold the workflow "intake" because the platform locked it
    When "Alice" saves the workflow "intake" at the organization
    Then the refusal is "40452"

  Scenario: A definition is removed
    Given the organization defines the workflow "filing"
    When "Alice" removes the workflow "filing" at the organization
    Then the host answers 204
    When "Alice" reads the definitions of the kind "Workflow"
    Then the answer lists no definitions

  Scenario: What the store refuses on a removal is answered as the store gave it
    Given the store refuses to remove the workflow "intake" because the platform locked it
    When "Alice" removes the workflow "intake" at the organization
    Then the refusal is "40452"

  Scenario: Requirements are listed, only those in the status when one is asked for
    Given the organization holds the requirement "Passport" Open and the requirement "Visa" Satisfied
    When "Alice" reads the requirements
    Then the host answers 200
    And the answer lists the requirements "Passport" Open and "Visa" Satisfied
    When "Alice" reads the requirements in the status "Open"
    Then the answer lists the requirements "Passport" Open

  Scenario: A requirement's history lists what was recorded
    Given the requirement "Passport" has the step "Requested" recorded by "Bob"
    When "Alice" reads the history of "Passport"
    Then the host answers 200
    And the history lists the step "Requested" by "Bob"

  Scenario: A step is recorded as the person signed in
    Given the organization holds the requirement "Passport" Open
    When "Alice" records the step "Received" with the comment "scan attached" on "Passport"
    Then the host answers 200
    And the answer is the step "Received" by "Alice" with the comment "scan attached"
    When "Alice" reads the history of "Passport"
    Then the history lists the step "Received" by "Alice"

  Scenario: A requirement's reminders are listed
    Given the reminder "First notice" was sent for the requirement "Passport" to "bob@acme.test"
    When "Alice" reads the reminders of the requirement "Passport"
    Then the host answers 200
    And the reminders listed are "First notice" to "bob@acme.test"

  Scenario: The latest reminders come newest first, as many as take says
    Given the reminders "First notice" then "Second notice" then "Final notice" were sent
    When "Alice" reads the latest 2 reminders
    Then the host answers 200
    And the reminders listed are "Final notice" and "Second notice" in that order

  Scenario: A document's reminders are listed
    Given the reminder "Expiry notice" was sent for the document "Contract"
    When "Alice" reads the reminders of the document "Contract"
    Then the host answers 200
    And the reminders listed are "Expiry notice"

  Scenario: An organization's documents of one type are listed with what the store holds of each
    Given the organization holds the document "Lease" of the type "Contract", in the state "Received"
    And the organization holds the document "Supply" of the type "Contract", in the state "Filed"
    And the organization holds the document "Passport scan" of the type "Identity", in the state "Received"
    When "Alice" reads the documents of the type "Contract"
    Then the host answers 200
    And the answer lists the documents "Lease" and "Supply"

  Scenario: A type the organization holds no documents of answers an empty list, as the service gives it
    Given the organization holds the document "Lease" of the type "Contract", in the state "Received"
    When "Alice" reads the documents of the type "Hologram"
    Then the host answers 200
    And the answer lists no documents

  Scenario: A list of documents that states no type is refused 20460
    When "Alice" reads the documents without a type
    Then the host answers 400
    And the refusal is "20460"

  Scenario: One document is read with its type, title and state
    Given the organization holds the document "Lease" of the type "Contract", in the state "Received"
    When "Alice" reads the document "Lease"
    Then the host answers 200
    And the answer is the document "Lease" of the type "Contract", in the state "Received"

  Scenario: A document that another organization holds is refused as not found
    Given another organization holds the document "Lease" of the type "Contract"
    When "Alice" reads the document "Lease"
    Then the host answers 404
    And the refusal is "30451"

  Scenario: A document the organization does not have is refused as not found
    When "Alice" reads the document "Lease"
    Then the host answers 404
    And the refusal is "30451"

  Scenario: A store that cannot be found refuses the route as the store gave it
    Given the organization has no store of document records
    When "Alice" reads the requirements
    Then the refusal is "30451"

  Scenario Outline: A person who may only read is let into the routes that read and refused the routes that write
    When "Eve" sends <verb> to <route>
    Then the host answers <status>

    Examples:
      | verb   | route                                   | status |
      | GET    | definition-kinds                        | 200    |
      | GET    | definitions/Workflow                    | 200    |
      | POST   | definitions/Workflow                    | 403    |
      | DELETE | definitions/Workflow/{any}              | 403    |
      | GET    | requirements                            | 200    |
      | GET    | requirements/{any}/history              | 200    |
      | POST   | requirements/{any}/history              | 403    |
      | GET    | requirements/{any}/reminders            | 200    |
      | GET    | reminders                               | 200    |
      | GET    | documents/{any}/reminders               | 200    |
      | GET    | documents?documentType=Contract         | 200    |
      | GET    | documents/{any}                         | 404    |

  Scenario Outline: A person who is not signed in is answered 401 by every route
    When nobody signed in sends <verb> to <route>
    Then the host answers 401

    Examples:
      | verb   | route                                   |
      | GET    | definition-kinds                        |
      | GET    | definitions/Workflow                    |
      | POST   | definitions/Workflow                    |
      | DELETE | definitions/Workflow/{any}              |
      | GET    | requirements                            |
      | GET    | requirements/{any}/history              |
      | POST   | requirements/{any}/history              |
      | GET    | requirements/{any}/reminders            |
      | GET    | reminders                               |
      | GET    | documents/{any}/reminders               |
      | GET    | documents?documentType=Contract         |
      | GET    | documents/{any}                         |

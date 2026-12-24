@nonparallelizable @FDW-9062
Feature: The document record routes answer over a real DocumentRecord connection on SQL Server
  The routes under /organizations/{OrganizationId}/document-records are served by the real closures of FdwReferenceDocumentRecords.Endpoints, and the store
  each call reaches is the framework's own over the DocumentRecord connection to a real DocumentRecordsDb: what a route saves is written by the connection's handlers
  and what a route lists is read back by them. A scenario that writes before it reads proves the route and the storage together.

  Only the way a host finds the organization's connection is stood in: a host reads the organization's assignment and grant from ConfigurationDb, and this host's finder
  gives the one organization of the scenario its store and refuses every other organization as the framework does. A scenario is skipped, and says so, when
  FDW_TEST_MSSQL_CONNECTION and FDW_TEST_DOCUMENTRECORDS_DDL are not set; a round reads the skip count, because nothing here passes without a database.

  Background:
    Given a host serving the document record routes over a DocumentRecordsDb on SQL Server, with "Alice" who may read and write and "Eve" who may only read

  Scenario: A definition saved at the organization is listed as the organization's and in force
    When "Alice" saves the workflow "filing" at the organization
    Then the host answers 200
    When "Alice" reads the definitions of the kind "Workflow"
    Then the host answers 200
    And the answer lists "filing" at "Organization", every one in force

  Scenario: A definition saved at the tenant is listed as the tenant's
    When "Alice" saves the workflow "review" at the tenant
    Then the host answers 200
    When "Alice" reads the definitions of the kind "Workflow"
    Then the answer lists "review" at "Tenant", every one in force

  Scenario: A definition is removed and the list no longer holds it
    When "Alice" saves the workflow "filing" at the organization
    When "Alice" removes the workflow "filing" that the definitions list at the organization
    Then the host answers 204
    When "Alice" reads the definitions of the kind "Workflow"
    Then the answer lists no definitions

  Scenario: A body that is not the kind's shape is refused 20459 and nothing is stored
    When "Alice" saves a workflow whose code is a number
    Then the host answers 400
    And the refusal is "20459"
    When "Alice" reads the definitions of the kind "Workflow"
    Then the answer lists no definitions

  Scenario: An unknown kind is refused 20458
    When "Alice" reads the definitions of the kind "Colour"
    Then the host answers 400
    And the refusal is "20458"

  Scenario: Requirements are listed from the store, only those in the status when one is asked for
    Given the connection holds the requirement "Passport" Open and the requirement "Visa" Satisfied
    When "Alice" reads the requirements
    Then the host answers 200
    And the answer lists the requirements "Passport" Open and "Visa" Satisfied
    When "Alice" reads the requirements in the status "Open"
    Then the answer lists the requirements "Passport" Open

  Scenario: A step recorded by a route is stored as the person signed in and read back
    Given the connection holds the requirement "Passport" Open
    When "Alice" records the step "Received" with the comment "scan attached" on "Passport"
    Then the host answers 200
    And the answer is the step "Received" by "Alice" with the comment "scan attached"
    When "Alice" reads the history of "Passport"
    Then the history lists the step "Received" by "Alice"

  Scenario: A requirement's reminders are listed with their recipients
    Given the connection holds the reminder "First notice" sent for the requirement "Passport" to "bob@acme.test"
    When "Alice" reads the reminders of the requirement "Passport"
    Then the host answers 200
    And the reminders listed are "First notice" to "bob@acme.test"

  Scenario: The latest reminders come newest first, as many as take says
    Given the connection holds the reminders "First notice" then "Second notice" then "Final notice" sent for the requirement "Passport"
    When "Alice" reads the latest 2 reminders
    Then the host answers 200
    And the reminders listed are "Final notice" and "Second notice" in that order

  Scenario: A document's reminders are listed
    Given the connection holds the reminder "Expiry notice" sent for the document "Contract"
    When "Alice" reads the reminders of the document "Contract"
    Then the host answers 200
    And the reminders listed are "Expiry notice"

  Scenario: The documents of one type are read back from the store, and one of them by its id
    Given the connection holds the document "Lease" of the type "Contract", in the state "Received"
    And the connection holds the document "Passport scan" of the type "Identity", in the state "Received"
    When "Alice" reads the documents of the type "Contract"
    Then the host answers 200
    And the answer lists the document "Lease" alone
    When "Alice" reads the document "Lease"
    Then the host answers 200
    And the answer is the document "Lease" of the type "Contract", in the state "Received"

  Scenario: A type the store holds no documents of answers an empty list
    Given the connection holds the document "Lease" of the type "Contract", in the state "Received"
    When "Alice" reads the documents of the type "Hologram"
    Then the host answers 200
    And the answer lists no documents

  Scenario: A document of an organization the host holds no store for is refused as the framework refuses it
    Given the connection holds the document "Lease" of the type "Contract", in the state "Received"
    When "Alice" reads the document "Lease" of an organization the host holds no store for
    Then the host answers 404
    And the refusal is "30451"

  Scenario: An organization the host holds no store for is refused as the framework refuses it
    When "Alice" reads the requirements of an organization the host holds no store for
    Then the host answers 404
    And the refusal is "30451"

  Scenario: A person who may only read cannot save, and nothing is stored
    When "Eve" saves the workflow "filing" at the organization
    Then the host answers 403
    When "Alice" reads the definitions of the kind "Workflow"
    Then the answer lists no definitions

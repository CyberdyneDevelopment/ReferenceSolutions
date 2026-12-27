@nonparallelizable
Feature: Document records are stored on SQL Server (FDW-9096)
  The DocumentRecord connection saves and reads document definitions, requirements and reminders on a real DocumentRecordsDb. A list keeps its
  position, a removal takes the lists with it, a move and its event land together, and a stored part that is not what its column says is a
  coded failure that no default replaces.

  Background:
    Given a DocumentRecordsDb on SQL Server and a tenant and an organization of its own

  Scenario: A document type keeps its attributes and copy rules in the order they were saved
    When the document type "permit" is saved with the attributes "Issuer,Expires,Pole" and the copy rule "PoleNumber" to "Location"
    Then the tenant's document types hold "permit" with the attributes "Issuer,Expires,Pole" and the copy rule "PoleNumber" to "Location"

  Scenario: Saving a document type again replaces its attributes and copy rules
    Given the document type "permit" is saved with the attributes "Issuer,Expires,Pole" and the copy rule "PoleNumber" to "Location"
    When the document type "permit" is saved again with the attributes "Pole,Issuer" and no copy rule
    Then the tenant's document types hold "permit" with the attributes "Pole,Issuer" and no copy rule

  Scenario: Removing a document type removes its lists and a second removal says it is not there
    Given the document type "permit" is saved with the attributes "Issuer,Expires" and the copy rule "PoleNumber" to "Location"
    When the document type "permit" is removed
    Then the tenant's document types hold none
    And the database holds no attribute row of the document type
    When the document type "permit" is removed
    Then the removal is refused as DocumentDefinitionNotFound

  Scenario: Removing a definition nobody saved is refused as DocumentDefinitionNotFound with the details of the level asked for
    When the document type of an unknown id is removed from the tenant
    Then the removal is refused as DocumentDefinitionNotFound
    And the refusal states the kind "DocumentType", the unknown id and the tenant and no organization
    When the document type of an unknown id is removed from the organization
    Then the removal is refused as DocumentDefinitionNotFound
    And the refusal states the kind "DocumentType", the unknown id and the tenant and the organization

  Scenario: An attribute keeps its choices in the order they were saved
    When the attribute "color" is saved with the choices "red=Red,blue=Blue,green=Green"
    Then the tenant's attributes hold "color" with the choices "red=Red,blue=Blue,green=Green"

  Scenario: A workflow stage keeps the principal that approves it
    When the stage "review" of the document type "permit" is saved with the approver "Role:Clerk"
    Then the tenant's stages hold "review" approved by "Role:Clerk"

  Scenario: A reminder rule keeps its recipients and its escalation recipients apart
    When the reminder rule "due" is saved with the recipients "Person:ann,Role:clerk" and the escalation recipients "Role:manager"
    Then the tenant's reminder rules hold "due" with the recipients "Person:ann,Role:clerk" and the escalation recipients "Role:manager"

  Scenario: A stored principal of a kind that does not exist is a coded failure
    Given a stage "odd" stored with the approver kind "Robot"
    When the tenant's stages are read
    Then the read is refused as DocumentDefinitionBodyInvalid

  Scenario: A requirement moves with its event in one unit and a stale revision moves nothing
    Given a requirement for a "Permit" on a record node of the organization
    When the requirement is moved to "Held" with the event "Held" by "Pat"
    Then the requirement stands "Held"
    And the requirement's history holds the events "Held"
    When the requirement is moved to "Met" with the event "Approved" by "Pat" at the revision before the last move
    Then the move is refused as DocumentRevisionConflict
    And the requirement stands "Held"
    And the requirement's history holds the events "Held"

  Scenario: A reminder is recorded once with its recipients in order
    Given a requirement for a "Permit" on a record node of the organization
    When a reminder at the level "First" by "Email" about the requirement is recorded with the recipients "b@example.org,a@example.org"
    Then the requirement's reminders hold the recipients "b@example.org,a@example.org"
    And recording the same reminder again writes nothing
    And the organization's latest reminders skipping one hold none

  @FDW-10692
  Scenario: A document linked to a workspace whose id the database made is listed by that workspace
    Given a workspace whose id the database made
    When the document "Lease" is linked to the workspace
    Then the workspace's links hold the document "Lease"
    When the links to a target with an empty id are listed
    Then the list is refused as DocumentRecordCommandRefused

  @FDW-10790
  Scenario: The revision of an organization's records holds the organization's tenant
    When the organization's records are started
    Then the database holds the organization's revision with its tenant

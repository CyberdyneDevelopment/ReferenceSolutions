@nonparallelizable @FDW-8984
Feature: A promoted thing's documents are read from the workspaces it was promoted out of
  Documents stay in the workspace they were added to. Asked about a thing, the list of a workspace answers its own documents about the thing and those of every
  workspace the thing was promoted out of that the reader may read, each marked with its workspace. A source the reader may not read is left out and not said to exist.

  Background:
    Given a host serving the documents of the workspaces "Quakes", "Sketch" and "Draft"
    And "Quakes" holds the document "quakes-notes.pdf" about the data set
    And "Quakes" holds the document "quakes-budget.pdf" about nothing
    And "Sketch" holds the document "sketch-map.pdf" about the data set
    And "Draft" holds the document "draft-sheet.pdf" about the data set

  Scenario: With no subject only the documents of the workspace are listed
    Given the data set was promoted out of "Sketch" into "Quakes"
    When "Eve" lists the documents of "Quakes"
    Then the host answers 200
    And the documents listed are "quakes-budget.pdf, quakes-notes.pdf"

  Scenario: A subject lists its documents in the workspace and in the one it was promoted out of, each marked with its workspace
    Given the data set was promoted out of "Sketch" into "Quakes"
    When "Eve" lists the documents of "Quakes" about the data set
    Then the host answers 200
    And the documents listed are "sketch-map.pdf, quakes-notes.pdf"
    And the document "sketch-map.pdf" is marked with the workspace "Sketch"

  Scenario: A thing promoted twice lists the documents of every workspace it passed through
    Given the data set was promoted out of "Sketch" into "Quakes"
    And the data set was promoted out of "Draft" into "Sketch"
    When "Eve" lists the documents of "Quakes" about the data set
    Then the host answers 200
    And the documents listed are "draft-sheet.pdf, sketch-map.pdf, quakes-notes.pdf"

  Scenario: A source whose documents the reader may not read is left out and not said to exist
    Given the data set was promoted out of "Sketch" into "Quakes"
    And the reader may not read the documents of "Sketch"
    When "Eve" lists the documents of "Quakes" about the data set
    Then the host answers 200
    And the documents listed are "quakes-notes.pdf"
    And the answer does not mention "Sketch"

  Scenario: A reading right that cannot be decided ends the list as it is
    Given the data set was promoted out of "Sketch" into "Quakes"
    And the right to read the documents of "Sketch" cannot be decided
    When "Eve" lists the documents of "Quakes" about the data set
    Then the host answers 500
    And the refusal is "90005"

  Scenario: A subject kind without its id is refused when documents are listed
    When "Eve" lists the documents of "Quakes" about the subject kind "DataSet" alone
    Then the host answers 400
    And the refusal is "20036"

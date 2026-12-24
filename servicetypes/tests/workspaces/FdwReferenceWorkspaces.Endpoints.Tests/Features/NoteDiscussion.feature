@nonparallelizable @FDW-8978
Feature: A workspace's notes are a discussion
  A note in a workspace is a comment, a question or a reply. A question is answered or open; a reply names the note it answers, a note of the
  same workspace about the same subject. A note's subject kind is a kind a workspace can hold. Nothing is assumed: a note states its kind.

  Background:
    Given a host serving the notes of the workspaces "Quakes" and "Rivers", written by "Alice" and "Bob" and only viewed by "Eve"
    And a data set "Epicentres" that notes can be about

  Scenario: A comment on a data set
    When "Alice" writes a "Comment" saying "The magnitudes look stale" about the "DataSet" "Epicentres" in "Quakes"
    Then the host answers 201
    And the answered note is a "Comment" and is not answered
    And the answered note's subject label is "Epicentres" with the state "Resolved"

  Scenario: A question on a data set
    When "Alice" writes a "Question" saying "Why are the depths in feet?" about the "DataSet" "Epicentres" in "Quakes"
    Then the host answers 201
    And the answered note is a "Question" and is not answered

  Scenario: A reply names the question it answers
    Given "Alice" has written a "Question" saying "Why are the depths in feet?" about the "DataSet" "Epicentres" in "Quakes"
    When "Bob" replies "Imported as is" to "Why are the depths in feet?" about the "DataSet" "Epicentres" in "Quakes"
    Then the host answers 201
    And the answered note is a "Reply" and is not answered
    And the answered note answers "Why are the depths in feet?"

  Scenario: A reply with no parent is refused
    When "Bob" writes a "Reply" saying "Imported as is" about the "DataSet" "Epicentres" in "Quakes"
    Then the host answers 400
    And the refusal is "20016"

  Scenario: A comment that names a parent is refused
    Given "Alice" has written a "Question" saying "Why are the depths in feet?" about the "DataSet" "Epicentres" in "Quakes"
    When "Bob" writes a "Comment" saying "Same here" answering "Why are the depths in feet?" about the "DataSet" "Epicentres" in "Quakes"
    Then the host answers 400
    And the refusal is "20017"

  Scenario: A reply to a note of another workspace is refused
    Given "Alice" has written a "Question" saying "Why are the depths in feet?" about the "DataSet" "Epicentres" in "Rivers"
    When "Bob" replies "Imported as is" to "Why are the depths in feet?" about the "DataSet" "Epicentres" in "Quakes"
    Then the host answers 404
    And the refusal is "30000"

  Scenario: A reply about another subject than its parent is refused
    Given "Alice" has written a "Question" saying "Why are the depths in feet?" about the "DataSet" "Epicentres" in "Quakes"
    When "Bob" replies "Imported as is" to "Why are the depths in feet?" about the "Workspace" "Quakes" in "Quakes"
    Then the host answers 400
    And the refusal is "20018"

  Scenario: A writer marks a question answered
    Given "Alice" has written a "Question" saying "Why are the depths in feet?" about the "DataSet" "Epicentres" in "Quakes"
    When "Bob" marks "Why are the depths in feet?" in "Quakes" answered
    Then the host answers 200
    And the answered note is a "Question" and is answered by "Bob"

  Scenario: The author who no longer writes the workspace marks the question answered
    Given "Alice" has written a "Question" saying "Why are the depths in feet?" about the "DataSet" "Epicentres" in "Quakes"
    And "Alice" no longer writes "Quakes"
    When "Alice" marks "Why are the depths in feet?" in "Quakes" answered
    Then the host answers 200
    And the answered note is a "Question" and is answered by "Alice"

  Scenario: Someone who neither writes the workspace nor wrote the question cannot mark it answered
    Given "Alice" has written a "Question" saying "Why are the depths in feet?" about the "DataSet" "Epicentres" in "Quakes"
    When "Eve" marks "Why are the depths in feet?" in "Quakes" answered
    Then the host answers 403
    And the refusal is "100060"

  Scenario: A question already answered keeps who answered it when it is marked answered again
    Given "Alice" has written a "Question" saying "Why are the depths in feet?" about the "DataSet" "Epicentres" in "Quakes"
    And "Bob" has marked "Why are the depths in feet?" in "Quakes" answered
    When "Alice" marks "Why are the depths in feet?" in "Quakes" answered
    Then the host answers 200
    And the answered note is a "Question" and is answered by "Bob"

  Scenario: A question is opened again
    Given "Alice" has written a "Question" saying "Why are the depths in feet?" about the "DataSet" "Epicentres" in "Quakes"
    And "Bob" has marked "Why are the depths in feet?" in "Quakes" answered
    When "Bob" opens "Why are the depths in feet?" in "Quakes" again
    Then the host answers 200
    And the answered note is a "Question" and is not answered

  Scenario: A comment cannot be marked answered
    Given "Alice" has written a "Comment" saying "The magnitudes look stale" about the "DataSet" "Epicentres" in "Quakes"
    When "Bob" marks "The magnitudes look stale" in "Quakes" answered
    Then the host answers 400
    And the refusal is "20019"

  Scenario: A request that does not say whether the question is answered is refused
    Given "Alice" has written a "Question" saying "Why are the depths in feet?" about the "DataSet" "Epicentres" in "Quakes"
    When "Bob" marks "Why are the depths in feet?" in "Quakes" with no answered value
    Then the host answers 400
    And the refusal is "20024"

  Scenario: The notes about one subject are listed with their replies under them
    Given "Alice" has written a "Question" saying "Why are the depths in feet?" about the "DataSet" "Epicentres" in "Quakes"
    And "Bob" has replied "Imported as is" to "Why are the depths in feet?" about the "DataSet" "Epicentres" in "Quakes"
    And "Alice" has written a "Comment" saying "Quakes need a map" about the "Workspace" "Quakes" in "Quakes"
    When "Eve" lists the notes of "Quakes" about the "DataSet" "Epicentres"
    Then the host answers 200
    And the list holds 1 note
    And the note "Why are the depths in feet?" holds the reply "Imported as is"

  Scenario: A subject kind without its id is refused when notes are listed
    When "Eve" lists the notes of "Quakes" about the subject kind "DataSet" alone
    Then the host answers 400
    And the refusal is "20036"

  Scenario: A subject id without its kind is refused when notes are listed
    When "Eve" lists the notes of "Quakes" about the subject id of the "DataSet" "Epicentres" alone
    Then the host answers 400
    And the refusal is "20036"

  Scenario: A list whose authors cannot be read fails and does not show them as departed
    Given "Alice" has written a "Comment" saying "The magnitudes look stale" about the "DataSet" "Epicentres" in "Quakes"
    And the user store can no longer be read
    When "Eve" lists the notes of "Quakes" about the "DataSet" "Epicentres"
    Then the host answers 500
    And the refusal is "90000"

  Scenario: The questions still open are listed
    Given "Alice" has written a "Question" saying "Why are the depths in feet?" about the "DataSet" "Epicentres" in "Quakes"
    And "Alice" has written a "Question" saying "Who owns the depths?" about the "DataSet" "Epicentres" in "Quakes"
    And "Bob" has marked "Who owns the depths?" in "Quakes" answered
    And "Alice" has written a "Comment" saying "The magnitudes look stale" about the "DataSet" "Epicentres" in "Quakes"
    When "Eve" lists the "Question" notes of "Quakes" that are not answered
    Then the host answers 200
    And the list holds 1 note
    And the list holds the note "Why are the depths in feet?"

  Scenario: A note about a kind of subject a workspace cannot hold is refused
    When "Alice" writes a "Comment" saying "Hello" about the "Spaceship" "Epicentres" in "Quakes"
    Then the host answers 400
    And the refusal is "20015"

  Scenario: A note that states no kind is refused
    When "Alice" writes a note with no kind saying "Hello" about the "DataSet" "Epicentres" in "Quakes"
    Then the host answers 400
    And the refusal is "20013"

  Scenario: A note that states a kind there is not is refused
    When "Alice" writes a "Shout" saying "Hello" about the "DataSet" "Epicentres" in "Quakes"
    Then the host answers 400
    And the refusal is "20014"

  Scenario: A subject of a kind that states no label is answered with no label and says so
    When "Alice" writes a "Comment" saying "Hello" about the "DataView" "Epicentres" in "Quakes"
    Then the host answers 201
    And the answered note has no subject label and the state "KindStatesNoLabel"

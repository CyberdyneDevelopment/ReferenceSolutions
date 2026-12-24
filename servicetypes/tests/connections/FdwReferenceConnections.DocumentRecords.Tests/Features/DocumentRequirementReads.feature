@nonparallelizable
Feature: The requirements of an organization and its latest reminders are listed in order, paged and kept apart by organization (FDW-9096)
  The DocumentRecord connection lists an organization's requirements by status and by status with a due date and a page, and its latest reminders with a page, on a real
  DocumentRecordsDb. A requirement with a due date comes before one without, the earlier due date first and the order they were saved breaking a tie. A reminder comes
  newest first with the one recorded later first when two were sent together. Another organization's rows are never listed, and a page or a status list that is not
  one is refused with a coded failure before anything is read.

  Background:
    Given a DocumentRecordsDb on SQL Server for the requirement reads and two organizations of their own
    And the first organization holds the requirements
      | Key | Status | Due        |
      | a   | Open   | 2026-12-20 |
      | b   | Open   | 2026-12-10 |
      | c   | Late   | 2026-12-01 |
      | d   | Open   |            |
      | e   | Met    | 2026-12-05 |
      | f   | Open   | 2026-12-10 |
    And the second organization holds the requirement "z" with the status "Open"

  Scenario Outline: The requirements of one status come with the earlier due date first, the one with no due date last, and a tie in the order they were saved
    When the first organization lists its requirements by the status "<status>"
    Then the listed requirements are "<keys>"

    Examples:
      | status | keys    |
      | Open   | b,f,a,d |
      | Late   | c       |
      | Met    | e       |
      | Held   |         |

  Scenario: A listing by no status holds every requirement of the organization and none of another
    When the first organization lists its requirements by no status
    Then the listed requirements are "c,e,b,f,a,d"

  Scenario: Another organization lists only its own requirements
    When the second organization lists its requirements by the status "Open"
    Then the listed requirements are "z"

  Scenario Outline: An organization's requirements of the statuses named are paged
    When the first organization lists its requirements with the statuses "<statuses>" skipping <skip> and taking <take>
    Then the listed requirements are "<keys>"

    Examples:
      | statuses  | skip | take | keys      |
      | Open,Late | 0    | 10   | c,b,f,a,d |
      | Open,Late | 1    | 2    | b,f       |
      | Open,Late | 0    | 1    | c         |
      | Open,Late | 4    | 10   | d         |
      | Open,Late | 5    | 10   |           |
      | Met       | 0    | 10   | e         |
      | Held      | 0    | 10   |           |

  Scenario Outline: A due date keeps the requirements due on it or before it and drops the ones with no due date
    When the first organization lists its requirements with the statuses "Open,Late" due on or before "<due>" skipping 0 and taking 10
    Then the listed requirements are "<keys>"

    Examples:
      | due        | keys  |
      | 2026-12-10 | c,b,f |
      | 2026-12-09 | c     |
      | 2026-12-31 | c,b,f,a |
      | 2026-11-30 |       |

  Scenario Outline: A list of statuses or a page that is not one is refused and nothing is read
    When the first organization lists its requirements with the statuses "<statuses>" skipping <skip> and taking <take>
    Then the listing is refused as DocumentRecordCommandRefused

    Examples:
      | statuses | skip | take |
      |          | 0    | 10   |
      | Open,    | 0    | 10   |
      | Open     | -1   | 10   |
      | Open     | 0    | 0    |

  Scenario: The latest reminders come newest first and the one recorded later comes first when two were sent together
    Given the first organization holds the reminders
      | Key | SentAt                    |
      | old | 2026-12-01T09:00:00+00:00 |
      | new | 2026-12-03T09:00:00+00:00 |
      | mid | 2026-12-02T09:00:00+00:00 |
      | tie | 2026-12-02T09:00:00+00:00 |
    And the second organization holds a reminder "other" sent at "2026-12-04T09:00:00+00:00"
    When the first organization lists its latest reminders skipping 0 and taking 10
    Then the listed reminders are "new,tie,mid,old"

  Scenario Outline: The latest reminders are paged
    Given the first organization holds the reminders
      | Key | SentAt                    |
      | old | 2026-12-01T09:00:00+00:00 |
      | new | 2026-12-03T09:00:00+00:00 |
      | mid | 2026-12-02T09:00:00+00:00 |
      | tie | 2026-12-02T09:00:00+00:00 |
    When the first organization lists its latest reminders skipping <skip> and taking <take>
    Then the listed reminders are "<keys>"

    Examples:
      | skip | take | keys    |
      | 1    | 2    | tie,mid |
      | 0    | 1    | new     |
      | 3    | 10   | old     |
      | 4    | 10   |         |

  Scenario: Another organization lists only its own reminders
    Given the first organization holds the reminders
      | Key | SentAt                    |
      | old | 2026-12-01T09:00:00+00:00 |
    And the second organization holds a reminder "other" sent at "2026-12-04T09:00:00+00:00"
    When the second organization lists its latest reminders skipping 0 and taking 10
    Then the listed reminders are "other"

  Scenario Outline: A page of reminders that is not one is refused and nothing is read
    When the first organization lists its latest reminders skipping <skip> and taking <take>
    Then the listing is refused as DocumentRecordCommandRefused

    Examples:
      | skip | take |
      | -1   | 10   |
      | 0    | 0    |

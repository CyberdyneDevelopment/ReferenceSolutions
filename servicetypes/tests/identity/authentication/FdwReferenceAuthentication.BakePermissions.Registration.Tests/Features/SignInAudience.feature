@FDW-8366 @FDW-9652 @P0 @Security
Feature: A sign-in carries the tenant its user serves
  A user may state the tenant it serves, its audience, apart from the tenant it acts in. A sign-in carries it as every kind of API key does:
  an RFC 9396 detail of type tenant in authorization_details (FDW-9652), no longer a claim of its own.
  A user who cannot be read is not signed in: a token without the detail would look like one of a user who serves no tenant.

  Background:
    Given the tenant "cyberdyne"
    And the user "dana" of "cyberdyne" who holds "connections:read"

  Scenario: A sign-in carries its user's audience and is still for the user's own tenant
    Given the audience of "dana" is the tenant "larosai"
    When "dana" signs in to "cyberdyne"
    Then the sign-in carries the tenant detail "larosai"
    And the sign-in carries the permission "connections:read"
    And the permissions were asked for "cyberdyne"

  Scenario: A sign-in of a user who states no audience carries none
    When "dana" signs in to "cyberdyne"
    Then the sign-in carries no tenant detail
    And the sign-in carries the permission "connections:read"

  Scenario: A sign-in carries the stored audience, not the one this host has cached
    Given the audience of "dana" is the tenant "larosai"
    And this host has cached "dana" with the audience "cyberdyne"
    When "dana" signs in to "cyberdyne"
    Then the sign-in carries the tenant detail "larosai"

  Scenario: A sign-in carries no audience once it is cleared, whatever this host has cached
    Given this host has cached "dana" with the audience "larosai"
    When "dana" signs in to "cyberdyne"
    Then the sign-in carries no tenant detail

  Scenario: A user who cannot be read from the store is not signed in with the cached copy
    Given this host has cached "dana" with the audience "larosai"
    And the users cannot be read
    When "dana" signs in to "cyberdyne"
    Then the sign-in is refused

  Scenario: A user who cannot be read is not signed in
    Given the users cannot be read
    When "dana" signs in to "cyberdyne"
    Then the sign-in is refused

  Scenario: A user who is not found is not signed in
    Given no user is found
    When "dana" signs in to "cyberdyne"
    Then the sign-in is refused with the code "AUTHENTICATION-91294"

  Scenario: The user is read in the system's own context
    Given the audience of "dana" is the tenant "larosai"
    When "dana" signs in to "cyberdyne"
    Then the user was read in the system's own context
    And the caller who was in place before the sign-in is in place after it

  Scenario: A host that takes the step without the users domain is told so at start
    When a host without the users domain checks what the step needs
    Then the host does not start, with the code "AUTHENTICATION-61136"

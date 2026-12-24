Feature: The error text of a host's own Azure credential type is never shown
  A credential type that a host adds can be given the client secret, and the text of an error it throws may hold it. Unless the type says its
  error text can be shown, the secret manager puts a credential in front of it that states only the type and the kind of error (FDW-8599). The
  types that come with the package say it can be shown, because their errors are Azure's own and an operator needs them.

  Scenario Outline: A failure when the host's type is asked for a token is not shown, on any command
    Given an Azure vault row "Vault" that signs in with "TokenThrowsItsSecret"
    And the secret manager "Store" holds "resolved-value-8599" under the key "azure-client"
    And the host's credential type throws "<kind>" with the secret when it is asked for a token
    When the Azure vault "Vault" is resolved
    And the command "<command>" is run on it
    Then the host's credential type's error held "resolved-value-8599"
    And the command failed and states "<shown>"
    And neither the answer nor the log shows "resolved-value-8599"

    Examples:
      | kind                                 | command     | shown                         |
      | an error                             | read        | InvalidOperationException     |
      | an error                             | set         | InvalidOperationException     |
      | an error                             | delete      | InvalidOperationException     |
      | an error                             | list        | InvalidOperationException     |
      | an error                             | certificate | InvalidOperationException     |
      | an error                             | batch       | InvalidOperationException     |
      | an authentication error              | read        | AuthenticationFailedException |
      | a request error                      | read        | RequestFailedException        |
      | an error with the secret only inside | read        | InvalidOperationException     |
      | a cancel                             | read        | OperationCanceledException    |

  Scenario: The check of the vault when the secret manager is built does not show the host's error
    Given an Azure vault row "Vault" that signs in with "TokenThrowsItsSecret"
    And the row checks the vault when it is built
    And the secret manager "Store" holds "resolved-value-8599" under the key "azure-client"
    And the host's credential type throws "an error" with the secret when it is asked for a token
    When the Azure vault "Vault" is resolved
    And the command "read" is run on it
    Then the host's credential type's error held "resolved-value-8599"
    And the command failed and states "InvalidOperationException"
    And neither the answer nor the log shows "resolved-value-8599"

  Scenario: The caller's cancel while the host's type throws its secret shows nothing
    Given an Azure vault row "Vault" that signs in with "TokenThrowsItsSecret"
    And the secret manager "Store" holds "resolved-value-8599" under the key "azure-client"
    And the host's credential type throws "a cancel when the caller cancels" with the secret when it is asked for a token
    When the Azure vault "Vault" is resolved
    And the command "read" is run on it and the caller cancels while the token is asked for
    Then the host's credential type's error held "resolved-value-8599"
    And neither the answer nor the log shows "resolved-value-8599"

  Scenario: The older constructor does not throw or log a host's error while it builds the credential
    Given an Azure vault row "Vault" that signs in with "TokenThrowsItsSecret"
    And the row holds the secret "planted-value-8599" in "ClientSecret"
    And the host's credential type throws "an error while it builds its credential" with the secret when it is asked for a token
    When the Azure vault "Vault" is built with the older constructor
    Then the host's credential type's error held "planted-value-8599"
    And the older constructor threw "InvalidOperationException"
    And neither the answer nor the log shows "planted-value-8599"

  Scenario: The older constructor still states a method that is not registered
    Given an Azure vault row "Vault" that signs in with "NoSuchMethod"
    When the Azure vault "Vault" is built with the older constructor
    Then the older constructor threw "Authentication method 'NoSuchMethod' is not supported"

  Scenario: A host's type that works still reads a secret
    Given an Azure vault row "Vault" that signs in with "TokenThrowsItsSecret"
    And the secret manager "Store" holds "resolved-value-8599" under the key "azure-client"
    And the host's credential type throws "nothing" with the secret when it is asked for a token
    And the Azure vault holds "database-password" under the key "Db"
    When the Azure vault "Vault" is resolved
    And the secret "Db" is read from it
    Then the read answers "database-password"

  Scenario Outline: A shipped type still shows Azure's own error, on any command
    Given an Azure vault row "Vault" that signs in with "ServicePrincipal"
    And the secret manager "Store" holds "resolved-value-8599" under the key "azure-client"
    And the sign-in service refuses the client secret with "AADSTS7000222: The provided client secret keys for app are expired."
    When the Azure vault "Vault" is resolved
    And the command "<command>" is run on it
    Then the command failed and states "AADSTS7000222"
    And neither the answer nor the log shows "resolved-value-8599"

    Examples:
      | command     |
      | read        |
      | set         |
      | delete      |
      | list        |
      | certificate |
      | batch       |

  Scenario Outline: Which types say their error text can be shown
    Then the credential type "<type>" answers "<answer>" to whether its error text can be shown

    Examples:
      | type                 | answer |
      | ManagedIdentity      | yes    |
      | ServicePrincipal     | yes    |
      | Certificate          | yes    |
      | DeviceCode           | yes    |
      | TokenThrowsItsSecret | no     |

  Scenario: A type that implements only the interface does not say its error text can be shown
    Then a credential type that implements only the interface answers "no" to whether its error text can be shown

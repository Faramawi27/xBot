using System;

namespace SilkroadBot.Application.Connections;

public enum ClientLoginState
{
    Unknown,
    NotLoggedIn,
    LoggedIn
}

/// <summary>
/// Immutable login/character observation for one verified client process session.
/// LoggedIn snapshots require a non-empty character name. Process verification alone
/// must never be converted into a login state.
/// </summary>
public sealed record CharacterSessionSnapshot
{
    public CharacterSessionSnapshot(
        ClientLoginState loginState,
        string? characterName,
        string? serverName,
        DateTimeOffset capturedAt)
    {
        if (!Enum.IsDefined(loginState))
            throw new ArgumentOutOfRangeException(nameof(loginState));

        var normalizedName = string.IsNullOrWhiteSpace(characterName)
            ? null
            : characterName.Trim();

        if (loginState == ClientLoginState.LoggedIn && normalizedName is null)
            throw new ArgumentException("A logged-in snapshot requires a character name.", nameof(characterName));

        if (loginState != ClientLoginState.LoggedIn && normalizedName is not null)
            throw new ArgumentException("A character name is only valid for a logged-in snapshot.", nameof(characterName));

        LoginState = loginState;
        CharacterName = normalizedName;
        ServerName = string.IsNullOrWhiteSpace(serverName) ? null : serverName.Trim();
        CapturedAt = capturedAt;
    }

    public ClientLoginState LoginState { get; }
    public string? CharacterName { get; }
    public string? ServerName { get; }
    public DateTimeOffset CapturedAt { get; }
}

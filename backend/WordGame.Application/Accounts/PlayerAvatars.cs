using System.Text.Json;

namespace WordGame.Application.Accounts;

// A cosmetic pixel avatar stored on the Player (player-identity.md §1). Values are palette colours and option names.
public sealed record PlayerAvatar(string Skin, string Hair, string Shirt, string HairStyle, string Hat);

public sealed record PlayerAvatarOptions(IReadOnlyList<string> Skin, IReadOnlyList<string> Hair, IReadOnlyList<string> Shirt,
    IReadOnlyList<string> HairStyle, IReadOnlyList<string> Hat);

// The allow-list comes from shared/avatar-options.json, the file the client uses too.
public static class PlayerAvatarCatalog
{
    public static PlayerAvatarOptions Options { get; } = Load();

    public static bool IsValid(PlayerAvatar? avatar) => avatar is not null &&
        Options.Skin.Contains(avatar.Skin, StringComparer.Ordinal) && Options.Hair.Contains(avatar.Hair, StringComparer.Ordinal) &&
        Options.Shirt.Contains(avatar.Shirt, StringComparer.Ordinal) &&
        Options.HairStyle.Contains(avatar.HairStyle, StringComparer.Ordinal) && Options.Hat.Contains(avatar.Hat, StringComparer.Ordinal);

    // A new player gets a varied but stable avatar derived from its ID, so nothing has to be written before the first edit.
    public static PlayerAvatar ForNewPlayer(Guid playerId)
    {
        var bytes = playerId.ToByteArray();
        return new(Pick(Options.Skin, bytes[0]), Pick(Options.Hair, bytes[1]), Pick(Options.Shirt, bytes[2]),
            Pick(Options.HairStyle, bytes[3]), bytes[4] % 4 == 0 ? Pick(Options.Hat, bytes[5]) : "none");
    }

    private static string Pick(IReadOnlyList<string> values, byte value) => values[value % values.Count];

    private static PlayerAvatarOptions Load()
    {
        using var stream = typeof(PlayerAvatarCatalog).Assembly.GetManifestResourceStream("avatar-options.json")
            ?? throw new InvalidOperationException("The avatar options resource is missing.");
        var options = JsonSerializer.Deserialize<PlayerAvatarOptions>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web))
            ?? throw new InvalidOperationException("The avatar options are invalid.");
        if (new[] { options.Skin, options.Hair, options.Shirt, options.HairStyle, options.Hat }.Any(list => list is null || list.Count == 0))
        { throw new InvalidOperationException("Every avatar option list needs at least one value."); }
        return options;
    }
}

// Stored avatars only; players without one use PlayerAvatarCatalog.ForNewPlayer.
public interface IPlayerAvatarStore
{
    Task<IReadOnlyDictionary<Guid, PlayerAvatar>> GetAsync(IReadOnlyCollection<Guid> playerIds, CancellationToken cancellationToken = default);
    Task SetAsync(Guid playerId, PlayerAvatar avatar, CancellationToken cancellationToken = default);
    Task RemoveAsync(Guid playerId, CancellationToken cancellationToken = default);
}

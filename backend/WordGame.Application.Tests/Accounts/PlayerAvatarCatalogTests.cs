using System.Text.Json;
using WordGame.Application.Accounts;

namespace WordGame.Application.Tests.Accounts;

public sealed class PlayerAvatarCatalogTests
{
    private static readonly PlayerAvatar Valid = new("#F2B48C", "#5B3A29", "#FF5D8F", "short", "none");

    [Fact]
    public void TheAllowListIsTheSharedClientFile()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "shared", "avatar-options.json");
        var shared = JsonSerializer.Deserialize<PlayerAvatarOptions>(File.ReadAllText(path), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        var options = PlayerAvatarCatalog.Options;
        Assert.Equal(shared.Skin, options.Skin);
        Assert.Equal(shared.Hair, options.Hair);
        Assert.Equal(shared.Shirt, options.Shirt);
        Assert.Equal(["short", "long", "mohawk"], options.HairStyle);
        Assert.Equal(["none", "cap", "crown"], options.Hat);
    }

    [Fact]
    public void OnlyExactAllowListedValuesAreValid()
    {
        Assert.True(PlayerAvatarCatalog.IsValid(Valid));
        Assert.False(PlayerAvatarCatalog.IsValid(null));
        Assert.False(PlayerAvatarCatalog.IsValid(Valid with { Skin = "#f2b48c" }));
        Assert.False(PlayerAvatarCatalog.IsValid(Valid with { Hair = "#123456" }));
        Assert.False(PlayerAvatarCatalog.IsValid(Valid with { Shirt = "red" }));
        Assert.False(PlayerAvatarCatalog.IsValid(Valid with { HairStyle = "<b>short</b>" }));
        Assert.False(PlayerAvatarCatalog.IsValid(Valid with { Hat = "None" }));
        Assert.False(PlayerAvatarCatalog.IsValid(Valid with { Hat = null! }));
    }

    [Fact]
    public void NewPlayersGetAValidStableAndVariedAvatar()
    {
        var ids = Enumerable.Range(0, 200).Select(_ => Guid.NewGuid()).ToArray();
        var avatars = ids.Select(PlayerAvatarCatalog.ForNewPlayer).ToArray();
        Assert.All(avatars, avatar => Assert.True(PlayerAvatarCatalog.IsValid(avatar)));
        Assert.Equal(avatars, ids.Select(PlayerAvatarCatalog.ForNewPlayer));
        Assert.True(avatars.Distinct().Count() > 50);
    }
}

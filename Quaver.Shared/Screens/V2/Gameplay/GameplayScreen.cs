using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Quaver.API.Helpers;
using Quaver.Server.Client.Enums;
using Quaver.Server.Client.Objects;
using Quaver.Shared.Config;
using Quaver.Shared.Discord;
using Quaver.Shared.Online;
using Quaver.Shared.Screens.V2.SkinEditor;
using Wobble.Input;

namespace Quaver.Shared.Screens.V2.Gameplay;

internal sealed class GameplayScreen : SkinV2Screen
{
    private new GameplayScreenView View => (GameplayScreenView)base.View;

    /// <inheritdoc />
    protected override bool UsesNavigation => false;

    internal IGameplayScreenInfo Info { get; }

    /// <inheritdoc />
    public GameplayScreen(IGameplayScreenInfo info)
    {
        SetRichPresence();
        base.View = new GameplayScreenView(this);
        Info = info;
    }

    /// <inheritdoc />
    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);
        
        if (KeyboardManager.IsUniqueKeyPress(Keys.Escape))
        {
            Exit(QuaverScreenFactory.CreateMainMenu);
        }
    }

    /// <inheritdoc />
    public override QuaverScreenType Type => QuaverScreenType.Gameplay;

    /// <inheritdoc />
    public override UserClientStatus GetClientStatus()
    {
        return new UserClientStatus(ClientStatus.Playing, 123, "TODO!", 1,
            "Gameplay V2 Placeholder", 0);
    }

    /// <inheritdoc />
    protected override ISkinV2EditorHost SkinEditorHost => View;

    private static void SetRichPresence()
    {
        DiscordHelper.Presence.PartySize = 0;
        DiscordHelper.Presence.PartyMax = 0;
        DiscordHelper.Presence.EndTimestamp = 0;
        DiscordHelper.Presence.LargeImageText =
            OnlineManager.GetRichPresenceLargeKeyText(ConfigManager.SelectedGameMode.Value);
        DiscordHelper.Presence.SmallImageKey =
            ModeHelper.ToShortHand(ConfigManager.SelectedGameMode.Value).ToLower();
        DiscordHelper.Presence.SmallImageText = ModeHelper.ToLongHand(ConfigManager.SelectedGameMode.Value);

        SteamManager.SetRichPresence("steam_player_group", null);
        SteamManager.SetRichPresence("steam_player_group_size", null);
        Helpers.RichPresenceHelper.UpdateRichPresence("Yo", "Gameplay V2");
    }
}
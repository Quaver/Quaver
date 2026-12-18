using Quaver.Shared.Assets;
using Quaver.Shared.Graphics.Menu.Border.Components;
using Quaver.Shared.Graphics.Notifications;
using Quaver.Shared.Screens.Tournament;
using Quaver.Shared.Screens.Tournament.Overlay;
using Wobble.Managers;

namespace Quaver.Shared.Screens.Theater.UI.Footer
{
    public class TheaterFooterPlayButton : IconTextButton
    {
        public TheaterFooterPlayButton(TheaterScreen screen) : base(FontAwesome.Get(FontAwesomeIcon.fa_play_sign),
            FontManager.GetWobbleFont(Fonts.InterSemiBold), "Play", (sender, args) =>
            {
                var minimumReplays = TournamentOverlay.HasSettings ? 1 : 2;

                if (screen.Replays.Count < minimumReplays)
                {
                    NotificationManager.Show(NotificationLevel.Warning,
                        minimumReplays == 1
                            ? "You must load at least 1 replay in order to watch."
                            : "You must load at least 2 replays in order to watch.");
                    return;
                }

                screen.Exit(() => new TournamentScreen(screen.Replays));
            })
        {
        }
    }
}
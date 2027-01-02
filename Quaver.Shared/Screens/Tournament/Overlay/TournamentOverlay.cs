using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IniFileParser;
using IniFileParser.Model;
using Quaver.API.Maps;
using Quaver.Server.Client.Objects.Multiplayer;
using Quaver.Shared.Screens.Tournament.Overlay.Components;
using Wobble;
using Wobble.Assets;
using Wobble.Graphics;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.Sprites.Text;
using Wobble.Logging;
using Wobble.Managers;
using Wobble.Window;

namespace Quaver.Shared.Screens.Tournament.Overlay
{
    public class TournamentOverlay : Sprite
    {
        /// <summary>
        ///     The map that is currently being played
        /// </summary>
        private Qua Qua { get; }

        /// <summary>
        ///     The current multiplayer game in progress
        /// </summary>
        private MultiplayerGame Game { get; }

        /// <summary>
        ///     The players of the game
        /// </summary>
        private List<TournamentPlayer> Players { get; }

        /// <summary>
        /// </summary>
        public static string Directory => $"{WobbleGame.WorkingDirectory}/Tournament";

        /// <summary>
        /// </summary>
        private string OverlayPath => $"{Directory}/tournament-overlay.png";

        /// <summary>
        /// </summary>
        public static string SettingsPath => Path.Combine(Directory, "settings.ini");

        /// <summary>
        /// </summary>
        public static bool HasSettings => File.Exists(SettingsPath);

        /// <summary>
        /// </summary>
        public TournamentDrawableSettings SongTitleSettings { get; } = new TournamentDrawableSettings("SongTitle");

        /// <summary>
        /// </summary>
        public TournamentDrawableSettings Player1WinCountSettings { get; } = new TournamentDrawableSettings("Player1WinCount");

        /// <summary>
        /// </summary>
        public TournamentDrawableSettings Player2WinCountSettings { get; } = new TournamentDrawableSettings("Player2WinCount");

        /// <summary>
        /// </summary>
        public TournamentDrawableSettings Player1UsernameSettings { get; } = new TournamentDrawableSettings("Player1Username");

        /// <summary>
        /// </summary>
        public TournamentDrawableSettings Player2UsernameSettings { get; } = new TournamentDrawableSettings("Player2Username");

        /// <summary>
        /// </summary>
        public TournamentSettingsDifficultyRating DifficultyNameSettings { get; } = new TournamentSettingsDifficultyRating("DifficultyName");

        /// <summary>
        /// </summary>
        public TournamentDrawableSettings SongLengthSettings { get; } = new TournamentDrawableSettings("SongLength");

        /// <summary>
        /// </summary>
        public TournamentDrawableSettings SongBpmSettings { get; } = new TournamentDrawableSettings("SongBpm");

        /// <summary>
        /// </summary>
        public TournamentSettingsDifficultyRating DifficultyRatingSettings { get; } = new TournamentSettingsDifficultyRating("DifficultyRating");

        /// <summary>
        /// </summary>
        public TournamentDrawableSettings Player1AccuracySettings { get; } = new TournamentDrawableSettings("Player1Accuracy");

        /// <summary>
        /// </summary>
        public TournamentDrawableSettings Player2AccuracySettings { get; } = new TournamentDrawableSettings("Player2Accuracy");

        /// <summary>
        /// </summary>
        public TournamentDrawableSettings Player1RatingSettings { get; } = new TournamentDrawableSettings("Player1Rating");

        /// <summary>
        /// </summary>
        public TournamentDrawableSettings Player2RatingSettings { get; } = new TournamentDrawableSettings("Player2Rating");

        /// <summary>
        /// </summary>
        public TournamentSettingsBanner BannerSettings { get; } = new TournamentSettingsBanner("Banner");

        /// <summary>
        /// </summary>
        public TournamentDrawableSettings MapCreatorSettings { get; } = new TournamentDrawableSettings("MapCreator");

        /// <summary>
        /// </summary>
        public TournamentSettingsCustomText MatchRoundSettings { get; } = new TournamentSettingsCustomText("MatchRound");

        /// <summary>
        /// </summary>
        public TournamentSettingsCustomText BestOfSettings { get; } = new TournamentSettingsCustomText("BestOf");

        /// <summary>
        /// </summary>
        public TournamentSettingsPlayerModifiers Player1ModifierSettings { get; } = new TournamentSettingsPlayerModifiers("Player1Modifiers");

        /// <summary>
        /// </summary>
        public TournamentSettingsPlayerModifiers Player2ModifierSettings { get; } = new TournamentSettingsPlayerModifiers("Player2Modifiers");

        /// <summary>
        /// </summary>
        public TournamentPlayerWinnerDisplaySettings Player1WinnerDisplaySettings { get; } = new TournamentPlayerWinnerDisplaySettings("Player1WinnerDisplay");

        /// <summary>
        /// </summary>
        public TournamentPlayerWinnerDisplaySettings Player2WinnerDisplaySettings { get; } = new TournamentPlayerWinnerDisplaySettings("Player2WinnerDisplay");

        /// <summary>
        ///     Displays the usernames of the users
        /// </summary>
        private List<TournamentPlayerUsername> DrawableUsernames { get; set; } = null!;

        /// <summary>
        ///     Displays the win counts of each player
        /// </summary>
        private List<TournamentPlayerWinCount> WinCounts { get; set; } = null!;

        /// <summary>
        ///     Displays which player is winning the match
        /// </summary>
        private List<TournamentPlayerWinnerDisplay> WinnerDisplays { get; set; } = null!;

        /// <summary>
        ///     Displays the name of the song being played
        /// </summary>
        private TournamentSongArtistAndTitle SongTitle { get; set; } = null!;

        /// <summary>
        ///     Prefix for dynamic custom text sections in settings.ini (e.g. [CustomText:Header])
        /// </summary>
        private const string CustomTextSectionPrefix = "CustomText:";

        /// <summary>
        ///     Settings for dynamically configured custom text sections
        /// </summary>
        private Dictionary<string, TournamentSettingsCustomText> CustomTextSettings { get; } =
            new Dictionary<string, TournamentSettingsCustomText>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        ///     Displays dynamically configured custom text sections
        /// </summary>
        private Dictionary<string, TournamentCustomText> CustomTexts { get; } =
            new Dictionary<string, TournamentCustomText>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// </summary>
        private FileSystemWatcher Watcher { get; } = null!;

        /// <summary>
        /// </summary>
        /// <param name="qua"></param>
        /// <param name="game"></param>
        /// <param name="players"></param>
        public TournamentOverlay(Qua qua, MultiplayerGame game, List<TournamentPlayer> players)
        {
            Qua = qua;
            Game = game;
            Players = players;

            Size = new ScalableVector2(WindowManager.Width, WindowManager.Height);
            InitializeOverlaySprite();
            if (!Visible)
                return;

            ReadSettingsFile();

            CreateBanner();
            CreateUsernames();
            CreateWinCounts();
            CreateSongArtistAndTitle();
            CreateDifficultyNameSettings();
            CreateSongLength();
            CreateSongBpm();
            CreateDifficultyRating();
            CreateAccuracyDisplays();
            CreateRatingDisplays();
            CreateMapCreator();
            CreateMatchRound();
            CreateBestOf();
            CreateCustomTexts();
            CreatePlayerModifiers();
            CreateWinnerDisplays();

            Watcher = new FileSystemWatcher(Directory)
            {
                NotifyFilter = NotifyFilters.LastWrite,
                Filter = "settings.ini",
                EnableRaisingEvents = true
            };

            Watcher.Changed += (o, e) => ScheduleUpdate(() =>
            {
                ReadSettingsFile();
                CreateCustomTexts();
            });
        }

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        public override void Destroy()
        {
            SongTitleSettings.Dispose();
            Player1WinCountSettings.Dispose();
            Player2WinCountSettings.Dispose();
            Player1UsernameSettings.Dispose();
            Player2UsernameSettings.Dispose();
            DifficultyNameSettings.Dispose();
            SongLengthSettings.Dispose();
            SongBpmSettings.Dispose();
            DifficultyRatingSettings.Dispose();
            Player1AccuracySettings.Dispose();
            Player2AccuracySettings.Dispose();
            Player1RatingSettings.Dispose();
            Player2RatingSettings.Dispose();
            BannerSettings.Dispose();
            MapCreatorSettings.Dispose();
            MatchRoundSettings.Dispose();
            BestOfSettings.Dispose();
            foreach (var settings in CustomTextSettings.Values)
                settings.Dispose();
            Watcher?.Dispose();
            Player1ModifierSettings.Dispose();
            Player2ModifierSettings.Dispose();
            Player1WinnerDisplaySettings.Dispose();
            Player2WinnerDisplaySettings.Dispose();

            base.Destroy();
        }

        /// <summary>
        /// </summary>
        private void InitializeOverlaySprite()
        {
            if (!File.Exists(OverlayPath))
            {
                Logger.Important($"Skipping load on tournament overlay as the `tournament-overlay.png` file is missing", LogType.Runtime);
                Visible = false;
                return;
            }

            if (!File.Exists(SettingsPath))
            {
                Logger.Important($"Skipping load on tournament overlay as the `settings.ini` file is missing", LogType.Runtime);
                Visible = false;
                return;
            }

            try
            {
                Image = AssetLoader.LoadTexture2DFromFile(OverlayPath);
            }
            catch (Exception e)
            {
                Logger.Error(e, LogType.Runtime);
                Visible = false;
            }
        }

        /// <summary>
        ///     Handles reading the settings file
        /// </summary>
        private void ReadSettingsFile()
        {
            try
            {
                var data = new IniFileParser.IniFileParser(new ConcatenateDuplicatedKeysIniDataParser()).ReadFile(SettingsPath);

                var players = data["Players"];
                Player1UsernameSettings.Load(players);
                Player2UsernameSettings.Load(players);

                var wins = data["Wins"];
                Player1WinCountSettings.Load(wins);
                Player2WinCountSettings.Load(wins);

                var modifiers = data["Modifiers"];
                Player1ModifierSettings.Load(modifiers);
                Player2ModifierSettings.Load(modifiers);

                var winners = data["WinnerDisplays"];
                Player1WinnerDisplaySettings.Load(winners);
                Player2WinnerDisplaySettings.Load(winners);

                SongTitleSettings.Load(data["Song"]);
                DifficultyNameSettings.Load(data["DifficultyName"]);
                SongLengthSettings.Load(data["SongLength"]);
                SongBpmSettings.Load(data["SongBpm"]);
                DifficultyRatingSettings.Load(data["DifficultyRating"]);
                MapCreatorSettings.Load(data["MapCreator"]);
                MatchRoundSettings.Load(data["MatchRound"]);
                BestOfSettings.Load(data["BestOf"]);

                var accuracy = data["Accuracy"];
                Player1AccuracySettings.Load(accuracy);
                Player2AccuracySettings.Load(accuracy);

                var rating = data["Rating"];
                Player1RatingSettings.Load(rating);
                Player2RatingSettings.Load(rating);

                BannerSettings.Load(data["Banner"]);
                LoadCustomTexts(data);
                LoadFonts();
            }
            catch (Exception e)
            {
                Logger.Error(e, LogType.Runtime);
            }
        }

        /// <summary>
        ///     Loads any .ttf fonts that aren't currently cached by the user in the directory
        /// </summary>
        private void LoadFonts()
        {
            foreach (var file in System.IO.Directory.GetFiles(Directory, "*.ttf"))
            {
                var name = Path.GetFileNameWithoutExtension(file);

                if (FontManager.WobbleFonts.ContainsKey(name))
                    continue;

                try
                {
                    var font = new WobbleFontStore(22, File.ReadAllBytes(file), 0);
                    FontManager.CacheWobbleFont(name, font);
                }
                catch (Exception e)
                {
                    Logger.Error(e, LogType.Runtime);
                }
            }
        }

        /// <summary>
        ///     Creates each player's drawable username + flag
        /// </summary>
        private void CreateUsernames()
        {
            DrawableUsernames = new List<TournamentPlayerUsername>();

            foreach (var player in Players)
            {
                var isFirstPlayer = player == Players.First();

                var settings = isFirstPlayer ? Player1UsernameSettings : Player2UsernameSettings;

                var username = new TournamentPlayerUsername(player, settings)
                {
                    Parent = this
                };

                DrawableUsernames.Add(username);
            }
        }

        /// <summary>
        ///     Creates <see cref="WinCounts"/>
        /// </summary>
        private void CreateWinCounts()
        {
            WinCounts = new List<TournamentPlayerWinCount>();

            foreach (var player in Players)
            {
                var settings = player == Players.First() ? Player1WinCountSettings : Player2WinCountSettings;
                WinCounts.Add(new TournamentPlayerWinCount(Game, player, settings) { Parent = this });
            }
        }

        private void CreateAccuracyDisplays()
        {
            foreach (var player in Players)
            {
                var settings = player == Players.First() ? Player1AccuracySettings : Player2AccuracySettings;
                new TournamentPlayerAccuracy(settings, player, Players) { Parent = this };
            }
        }

        private void CreateRatingDisplays()
        {
            foreach (var player in Players)
            {
                var settings = player == Players.First() ? Player1RatingSettings : Player2RatingSettings;
                new TournamentPlayerRating(settings, player, Players) { Parent = this };
            }
        }

        private void CreatePlayerModifiers()
        {
            foreach (var player in Players)
            {
                var settings = player == Players.First() ? Player1ModifierSettings : Player2ModifierSettings;
                new TournamentPlayerModifiers(settings, player) { Parent = this };
            }
        }

        private void CreateWinnerDisplays()
        {
            WinnerDisplays = new List<TournamentPlayerWinnerDisplay>();

            foreach (var player in Players)
            {
                var settings = player == Players.First() ? Player1WinnerDisplaySettings : Player2WinnerDisplaySettings;
                WinnerDisplays.Add(new TournamentPlayerWinnerDisplay(settings, player, Players) { Parent = this });
            }
        }

        // ReSharper disable twice ObjectCreationAsStatement
        private void CreateDifficultyNameSettings() => new TournamentDifficultyName(Qua, DifficultyNameSettings, Players) { Parent = this };
        private void CreateSongArtistAndTitle() => SongTitle = new TournamentSongArtistAndTitle(Qua, SongTitleSettings) { Parent = this };
        private void CreateSongLength() => new TournamentSongLength(Qua, SongLengthSettings) { Parent = this };
        private void CreateSongBpm() => new TournamentBpm(Qua, SongBpmSettings) { Parent = this };
        private void CreateDifficultyRating() => new TournamentDifficultyRating(Qua, DifficultyRatingSettings, Players) { Parent = this };
        private void CreateMapCreator() => new TournamentMapCreator(Qua, MapCreatorSettings) { Parent = this };
        private void CreateMatchRound() => new TournamentCustomText(MatchRoundSettings) { Parent = this };
        private void CreateBestOf() => new TournamentCustomText(BestOfSettings) { Parent = this };
        private void CreateBanner() => new TournamentMapBanner(BannerSettings, new ScalableVector2(300, 200)) { Parent = this };

        /// <summary>
        ///     Loads settings for any [CustomText:&lt;Name&gt;] sections and removes entries that were deleted.
        /// </summary>
        private void LoadCustomTexts(IniData data)
        {
            var activeNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var section in data.Sections)
            {
                if (!section.SectionName.StartsWith(CustomTextSectionPrefix, StringComparison.OrdinalIgnoreCase))
                    continue;

                var name = section.SectionName.Substring(CustomTextSectionPrefix.Length).Trim();
                if (string.IsNullOrEmpty(name))
                    continue;

                activeNames.Add(name);

                if (!CustomTextSettings.TryGetValue(name, out var settings))
                {
                    settings = new TournamentSettingsCustomText("");
                    CustomTextSettings[name] = settings;
                }

                settings.Load(section.Keys);
            }

            foreach (var removedName in CustomTextSettings.Keys.Where(name => !activeNames.Contains(name)).ToList())
            {
                if (CustomTexts.Remove(removedName, out var drawable))
                    drawable.Destroy();

                CustomTextSettings[removedName].Dispose();
                CustomTextSettings.Remove(removedName);
            }
        }

        /// <summary>
        ///     Creates drawables for any loaded custom text sections that do not yet have one.
        /// </summary>
        private void CreateCustomTexts()
        {
            foreach (var (name, settings) in CustomTextSettings)
            {
                if (!CustomTexts.ContainsKey(name))
                    CustomTexts[name] = new TournamentCustomText(settings) { Parent = this };
            }
        }
    }
}
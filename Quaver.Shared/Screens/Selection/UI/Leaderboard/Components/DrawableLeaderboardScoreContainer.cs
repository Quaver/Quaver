using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Quaver.API.Enums;
using Quaver.API.Helpers;
using Quaver.API.Maps.Processors.Rating;
using Quaver.Shared.Assets;
using Quaver.Shared.Config;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Graphics;
using Quaver.Shared.Helpers;
using Quaver.Shared.Modifiers;
using Quaver.Shared.Online;
using Quaver.Shared.Screens.Menu.UI.Jukebox;
using Quaver.Shared.Screens.Results;
using Quaver.Shared.Skinning;
using Steamworks;
using Wobble;
using Wobble.Assets;
using Wobble.Bindables;
using Wobble.Graphics;
using Wobble.Graphics.Animations;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.Sprites.Text;
using Wobble.Graphics.UI.Tooltips;
using Wobble.Logging;
using Wobble.Managers;

namespace Quaver.Shared.Screens.Selection.UI.Leaderboard.Components
{
    public class DrawableLeaderboardScoreContainer : Sprite
    {
        /// <summary>
        ///     The parent leaderboard score
        /// </summary>
        private DrawableLeaderboardScore Score { get; set; }

        /// <summary>
        ///     The amount of padding from the left side that the elements will begin
        /// </summary>
        private int PaddingLeft { get; } = 20;

        /// <summary>
        ///     Makes the leaderboard score clickable/hoverable
        /// </summary>
        private DrawableLeaderboardScoreButton Button { get; set; } = null!;

        /// <summary>
        ///     Displays the rank of the score
        /// </summary>
        private SpriteTextPlus Rank { get; set; } = null!;

        /// <summary>
        ///     The grade the user achieved on the score
        /// </summary>
        private Sprite Grade { get; set; } = null!;

        /// <summary>
        ///     The user's avatar from the score
        /// </summary>
        private Sprite Avatar { get; set; } = null!;

        /// <summary>
        ///     Displays the username of the player
        /// </summary>
        private SpriteTextPlus Username { get; set; } = null!;

        /// <summary>
        ///     Displays the user's clan tag before the username
        /// </summary>
        private ClanTag Clan { get; set; } = null!;

        /// <summary>
        ///     Displays the performance rating of the score
        /// </summary>
        private SpriteTextPlus PerformanceRating { get; set; } = null!;

        /// <summary>
        ///     Displays the accuracy% and max combo the user achieved on the score
        /// </summary>
        private SpriteTextPlus AccuracyMaxCombo { get; set; } = null!;

        /// <summary>
        ///     Displays the mods the player used in the play
        /// </summary>
        private SpriteTextPlus Mods { get; set; } = null!;

        /// <summary>
        ///     The y position of the username
        /// </summary>
        private float UsernameY { get; } = 6;

        private const int UsernameToClockSpacing = 4;

        private const int ClockToTimeSpacing = 2;

        private const int RightContentSpacing = 10;

        /// <summary>
        ///     A sprite displayed when the score can't be beaten with the activated mods
        /// </summary>
        private IconButton CantBeatAlert { get; set; } = null!;

        /// <summary>
        ///     Sprite displayed which tells the user what accuracy they need to achieve in order to beat the score
        ///     with their current mods
        /// </summary>
        private IconButton RequiredAccuracyAlert { get; set; } = null!;

        /// <summary>
        ///     The x position of <see cref="PerformanceRating"/>
        /// </summary>
        private int PerformanceRatingX { get; } = -12;

        /// <summary>
        ///     Returns the background color of the table
        /// </summary>
        private Color BackgroundColor
        {
            get
            {
                if (Score.Index % 2 == 0)
                    return SkinManager.Skin?.SongSelect?.LeaderboardScoreColorOdd ?? ColorHelper.HexToColor("#363636");

                return SkinManager.Skin?.SongSelect?.LeaderboardScoreColorEven ?? ColorHelper.HexToColor("#242424");
            }
        }

        /// <summary>
        ///     Tooltip that displays when hovering over <see cref="CantBeatAlert"/>
        /// </summary>
        private IDisposable UnbeatableTooltipRegistration { get; set; } = null!;

        private IDisposable RequiredAccuracyTooltipRegistration { get; set; } = null!;

        private TooltipOptions RequiredAccuracyTooltipOptions { get; set; } = null!;

        /// <summary>
        ///     An icon to represent the time the score was played at
        /// </summary>
        private Sprite Clock { get; set; } = null!;

        /// <summary>
        ///     How much time ago the score was submitted
        /// </summary>
        private SpriteTextPlus Time { get; set; } = null!;

        /// <summary>
        ///     The modifiers that the player is using on the score
        /// </summary>
        private List<DrawableModifier> Modifiers { get; set; } = null!;

        /// <summary>
        ///     Displays the flag of the user
        /// </summary>
        private Sprite Flag { get; set; } = null!;

        private bool IsScrollVisible { get; set; } = true;

        private bool CantBeatAlertShouldBeVisible { get; set; }

        private bool RequiredAccuracyAlertShouldBeVisible { get; set; }

        /// <summary>
        /// </summary>
        /// <param name="score"></param>
        public DrawableLeaderboardScoreContainer(DrawableLeaderboardScore score)
        {
            Score = score;
            Size = Score.Size;

            CreateButton();
            CreateGrade();
            CreateAvatar();

            if (!Score.IsPersonalBest)
                CreateRankText();

            CreateFlag();
            CreateClan();
            CreateUsername();
            CreatePerformanceRating();
            CreateAccuracyMaxCombo();
            CreateMods();
            CreateCantBeatAlert();
            CreateRequiredAccuracyAlert();
            CreateTime();

            SteamManager.SteamUserAvatarLoaded += OnSteamAvatarLoaded;
            ModManager.ModsChanged += OnModsChanged;
            ConfigManager.LeaderboardRankedAccuracy.ValueChanged += OnAccuracyDisplayChanged;
        }

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        /// <param name="gameTime"></param>
        public override void Update(GameTime gameTime)
        {
            if (!IsScrollVisible)
                return;

            PerformHoverAnimation(gameTime);
            ContainAlertIconClickableStatus();

            base.Update(gameTime);
        }

        /// <summary>
        /// </summary>
        /// <param name="score"></param>
        public void UpdateContent(DrawableLeaderboardScore score)
        {
            Score = score;
            Button.IsClickable = IsScrollVisible && !Score.Item.IsEmptyScore;

            AddScheduledUpdate(() =>
            {
                Tint = BackgroundColor;

                // Empty scores don't need to update its state
                if (Score.Item.IsEmptyScore)
                {
                    SetContentVisibility(false);
                    return;
                }

                SetContentVisibility(IsScrollVisible);

                Tint = Button.IsHovered || CantBeatAlert.IsHovered || RequiredAccuracyAlert.IsHovered
                    ? ColorHelper.HexToColor("#575757"): BackgroundColor;

                // Ranks don't show on PB scores.
                if (!Score.IsPersonalBest)
                    Rank.Text = $"{Score.Index + 1}.";

                if (score.Item.Name == ConfigManager.Username.Value)
                    Username.Tint = SkinManager.Skin?.SongSelect?.LeaderboardScoreUsernameSelfColor ?? Colors.MainAccent;
                else
                    Username.Tint = SkinManager.Skin?.SongSelect?.LeaderboardScoreUsernameOtherColor ?? ColorHelper.HexToColor("#FBFFB6");

                PerformanceRating.Text = StringHelper.RatingToString(score.Item.PerformanceRating);

                UpdateClanAndUsername(score.Item);
                
                UpdateAccuracyMode(score);

                UpdateTime();
                UpdateModifiers();
                UpdateAvatar();
                UpdateCantBeatAlert();
                UpdateRequiredAccuracyAlert();
                UpdateRequiredAccuracyTooltip();
                UpdateUsernameWidth();
                UpdateTimePosition();
                UpdateFlag();
            });
        }

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        public override void Destroy()
        {
            UnbeatableTooltipRegistration?.Dispose();
            RequiredAccuracyTooltipRegistration?.Dispose();

            // ReSharper disable once DelegateSubtraction
            SteamManager.SteamUserAvatarLoaded -= OnSteamAvatarLoaded;
            ModManager.ModsChanged -= OnModsChanged;
            ConfigManager.LeaderboardRankedAccuracy.ValueChanged -= OnAccuracyDisplayChanged;

            base.Destroy();
        }

        /// <summary>
        ///     Creates <see cref="Button"/>
        /// </summary>
        private void CreateButton()
        {
            Button = new DrawableLeaderboardScoreButton((Score.Container as LeaderboardScoresContainer)!, WobbleAssets.WhiteBox)
            {
                Parent = this,
                Size = Size,
                Alpha = 0,
                Depth = 1,
                UsePreviousSpriteBatchOptions = true
            };

            Button.Clicked += (sender, args) =>
            {
                if (ConfigManager.LeaderboardSection.Value == LeaderboardType.Clan)
                    return;
                
                var game = (QuaverGame) GameBase.Game;

                if (OnlineManager.CurrentGame != null)
                    return;

                game?.CurrentScreen?.Exit(() => QuaverScreenFactory.CreateResults(MapManager.Selected.Value, Score.Item));
            };

            Button.RightClicked += (sender, args) =>
            {
                if (ConfigManager.LeaderboardSection.Value == LeaderboardType.Clan)
                    return;
                
                var game = (QuaverGame) GameBase.Game;
                game?.CurrentScreen?.ActivateRightClickOptions(new LeaderboardScoreRightClickOptions(Score.Item));
            };
        }

        /// <summary>
        ///     Creates <see cref="Rank"/>
        /// </summary>
        private void CreateRankText()
        {
            Rank = new SpriteTextPlus(FontManager.GetWobbleFont(Fonts.InterSemiBold), "10.", 18)
            {
                Parent = this,
                Alignment = Alignment.MidLeft,
                X = PaddingLeft,
                UsePreviousSpriteBatchOptions = true,
                Alpha = 0,
                Tint = SkinManager.Skin?.SongSelect?.LeaderboardScoreRankColor ?? Color.White
            };
        }

        /// <summary>
        ///     Creates <see cref="Avatar"/>
        /// </summary>
        private void CreateAvatar()
        {
            Avatar = new Sprite
            {
                Parent = this,
                Alignment = Alignment.MidLeft,
                X = Grade.X + Grade.Width + 15,
                Size = new ScalableVector2(45, 45),
                UsePreviousSpriteBatchOptions = true,
                Image = WobbleAssets.WhiteBox,
                Alpha = 0
            };
            
            if (ConfigManager.LeaderboardSection.Value == LeaderboardType.Clan)
                Avatar.Size = new ScalableVector2(0, 0);
        }

        /// <summary>
        ///     Creates <see cref="Grade"/>
        /// </summary>
        private void CreateGrade()
        {
            Grade = new Sprite
            {
                Parent = this,
                Alignment = Alignment.MidLeft,
                Size = new ScalableVector2(40, 40),
                X = Score.IsPersonalBest ? PaddingLeft : 60,
                UsePreviousSpriteBatchOptions = true,
            };
        }

        /// <summary>
        ///     Creates <see cref="Flag"/>
        /// </summary>
        private void CreateFlag()
        {
            Flag = new Sprite()
            {
                Parent = this,
                Alignment = Alignment.TopLeft,
                Position = new ScalableVector2(Avatar.X + Avatar.Width + PaddingLeft / 2f, UsernameY + 4),
                UsePreviousSpriteBatchOptions = true,
                Size = new ScalableVector2(24, 24),
                Region = Flags.GetRegion("XX")
            };

            if (ConfigManager.LeaderboardSection.Value == LeaderboardType.Clan)
                Flag.Size = new ScalableVector2(0, 0);
        }

        /// <summary>
        ///     Creates <see cref="Username"/>
        /// </summary>
        private void CreateUsername()
        {
            Username = new SpriteTextPlus(FontManager.GetWobbleFont(Fonts.InterSemiBold), "Player", 19)
            {
                Parent = this,
                Alignment = Alignment.TopLeft,
                Position = new ScalableVector2(Flag.X + Flag.Width + PaddingLeft / 4f, UsernameY + 4),
                UsePreviousSpriteBatchOptions = true
            };
            
        }

        /// <summary>
        ///     Creates <see cref="Clan"/>
        /// </summary>
        private void CreateClan()
        {
            Clan = new ClanTag(19)
            {
                Parent = this,
                Alignment = Alignment.TopLeft,
                Position = new ScalableVector2(Flag.X + Flag.Width + PaddingLeft / 4f, UsernameY + 4),
                UsePreviousSpriteBatchOptions = true
            };
        }

        private void UpdateClanAndUsername(Quaver.Shared.Database.Scores.Score score)
        {
            Clan.UpdateFromClan(score.ClanTag, score.ClanAccentColor,
                SkinManager.Skin?.SongSelect?.LeaderboardScoreUsernameOtherColor ?? ColorHelper.HexToColor("#FBFFB6"));

            Clan.X = Flag.X + Flag.Width + PaddingLeft / 4f;
            Username.X = Clan.HasClan ? Clan.X + Clan.Width + 3 : Clan.X;
            Username.Text = score.Name;
        }

        private void UpdateUsernameWidth()
        {
            // Restore the full name before recalculating so it can grow again when an alert disappears.
            Username.Text = Score.Item.Name;

            var rightContentX = Width + PerformanceRating.X - PerformanceRating.Width;

            if (CantBeatAlertShouldBeVisible && CantBeatAlert.Width > 0)
                rightContentX = Width + CantBeatAlert.X - CantBeatAlert.Width;
            else if (RequiredAccuracyAlertShouldBeVisible && RequiredAccuracyAlert.Width > 0)
                rightContentX = Width + RequiredAccuracyAlert.X - RequiredAccuracyAlert.Width;

            var timestampWidth = Clock.Width + ClockToTimeSpacing + Time.Width;
            var maxWidth = (int)(rightContentX - Username.X - UsernameToClockSpacing - timestampWidth - RightContentSpacing);

            if (Username.Width > maxWidth)
                Username.TruncateWithEllipsis(maxWidth);
        }

        /// <summary>
        ///     Creates <see cref="PerformanceRating"/>
        /// </summary>
        private void CreatePerformanceRating()
        {
            PerformanceRating = new SpriteTextPlus(FontManager.GetWobbleFont(Fonts.InterSemiBold), "00.00", 22)
            {
                Parent = this,
                Alignment = Alignment.TopRight,
                Y = 5,
                X = PerformanceRatingX,
                Tint = SkinManager.Skin?.SongSelect?.LeaderboardScoreRatingColor ?? ColorHelper.HexToColor("#E9B736"),
                UsePreviousSpriteBatchOptions = true
            };
        }

        /// <summary>
        ///     Creates <see cref="AccuracyMaxCombo"/>
        /// </summary>
        private void CreateAccuracyMaxCombo()
        {
            AccuracyMaxCombo = new SpriteTextPlus(FontManager.GetWobbleFont(Fonts.InterSemiBold), "00.00% | 0,000x", 18)
            {
                Parent = this,
                Alignment = Alignment.BotRight,
                X = PerformanceRating.X,
                Y = -PerformanceRating.Y,
                UsePreviousSpriteBatchOptions = true,
                Tint = SkinManager.Skin?.SongSelect?.LeaderboardScoreAccuracyColor ?? Color.White
            };
        }

        /// <summary>
        ///     Creates <see cref="Mods"/>
        /// </summary>
        private void CreateMods()
        {
            Mods = new SpriteTextPlus(FontManager.GetWobbleFont(Fonts.InterSemiBold), "", 16)
            {
                Parent = this,
                Alignment = Alignment.BotLeft,
                X = Username.X,
                Y = -PerformanceRating.Y,
                UsePreviousSpriteBatchOptions = true
            };
        }

        /// <summary>
        ///     Creates <see cref="CantBeatAlert"/>
        /// </summary>
        private void CreateCantBeatAlert()
        {
            CantBeatAlert = new FadeableButton(UserInterface.WarningRed)
            {
                Parent = this,
                Alignment = Alignment.TopRight,
                Size = new ScalableVector2(20, 20),
                UsePreviousSpriteBatchOptions = true,
                Y = PerformanceRating.Y + 3,
                X = PerformanceRatingX,
                Alpha = 0
            };

            UnbeatableTooltipRegistration = CantBeatAlert.AddTooltip(new TooltipOptions(
                LocalizationManager.Get("Screen_Selection_CannotBeatScoreWithModifiers"))
            {
                HoverDelayMilliseconds = 350,
                Style = new TooltipStyle
                {
                    BackgroundColor = ColorHelper.HexToColor("#161616"),
                    BorderColor = Color.Crimson,
                    BorderThickness = 2,
                    TextSize = 20,
                    TextWeight = FontWeight.SemiBold
                }
            });

            if (ConfigManager.LeaderboardSection.Value == LeaderboardType.Clan)
                CantBeatAlert.Size = new ScalableVector2(0, 0);
        }

        /// <summary>
        /// </summary>
        private void CreateRequiredAccuracyAlert()
        {
            RequiredAccuracyAlert = new FadeableButton(UserInterface.RequiredAccAlert)
            {
                Parent = this,
                Alignment = Alignment.TopRight,
                Size = new ScalableVector2(18, 18),
                UsePreviousSpriteBatchOptions = true,
                Y = PerformanceRating.Y + 3,
                X = PerformanceRatingX,
                Alpha = 0,
                Tint = ColorHelper.HexToColor("#5dc7f9")
            };

            RequiredAccuracyTooltipOptions = new TooltipOptions
            {
                HoverDelayMilliseconds = 350,
                Style = new TooltipStyle
                {
                    BackgroundColor = ColorHelper.HexToColor("#161616"),
                    BorderColor = ColorHelper.HexToColor("#5dc7f9"),
                    BorderThickness = 2,
                    TextSize = 20,
                    TextWeight = FontWeight.SemiBold
                }
            };

            UpdateRequiredAccuracyTooltip();
            RequiredAccuracyTooltipRegistration = RequiredAccuracyAlert.AddTooltip(RequiredAccuracyTooltipOptions);
            
            if (ConfigManager.LeaderboardSection.Value == LeaderboardType.Clan)
                RequiredAccuracyAlert.Size = new ScalableVector2(0, 0);
        }

        /// <summary>
        ///     Creates <see cref="Time"/>
        /// </summary>
        private void CreateTime()
        {
            Clock = new Sprite
            {
                Parent = this,
                Alignment = Alignment.TopLeft,
                UsePreviousSpriteBatchOptions = true,
                Image = UserInterface.Clock,
                Size = new ScalableVector2(12, 12),
            };

            Time = new SpriteTextPlus(FontManager.GetWobbleFont(Fonts.InterSemiBold), "", 14)
            {
                Parent = Clock,
                Alignment = Alignment.MidLeft,
                X = Clock.Width + ClockToTimeSpacing,
                UsePreviousSpriteBatchOptions = true
            };
        }

        /// <summary>
        ///     Sets <see cref="Time"/>'s text to the correct time ago
        /// </summary>
        private void UpdateTime()
        {
            if (Time == null)
                return;

            var date = DateTime.Parse(Score.Item.DateTime);
            var timeDifference = DateTime.Now - date;

            Time.Parent = Clock;
            Time.Alignment = Alignment.MidLeft;
            Time.X = Clock.Width + ClockToTimeSpacing;

            // Years
            if ((int) timeDifference.TotalDays > 365)
                Time.Text = $"{(int) (timeDifference.TotalDays / 365)}y";
            // Months
            else if ((int) timeDifference.TotalDays > 30)
                Time.Text = $"{(int) (timeDifference.TotalDays / 30)}mo";
            // Weeks
            else if ((int) timeDifference.TotalDays > 7)
                Time.Text = $"{(int) (timeDifference.TotalDays / 7)}w";
            // Days
            else if ((int) timeDifference.TotalDays > 0)
                Time.Text = $"{(int) timeDifference.TotalDays}d";
            // Hours
            else if ((int) timeDifference.TotalHours > 0)
                Time.Text = $"{(int) timeDifference.TotalHours}h";
            // Minutes
            else if ((int) timeDifference.TotalMinutes > 0)
                Time.Text = $"{(int) timeDifference.TotalMinutes}m";
            // Seconds
            else
            {
                var seconds = (int) timeDifference.TotalSeconds;

                if (seconds <= 0)
                    Time.Text = "now";
                else
                    Time.Text = $"{seconds}s";
            }


            Time.Tint = timeDifference.TotalMilliseconds < 86400000 ? ColorHelper.HexToColor("#6EF7F7") : ColorHelper.HexToColor("#808080");
            Clock.Tint = Time.Tint;

            UpdateTimePosition();
        }

        private void UpdateTimePosition()
        {
            Clock.Y = Username.Y + Username.Height / 2f - Clock.Height / 2f;
            Clock.X = Username.X + Username.Width + UsernameToClockSpacing;
        }

        /// <summary>
        ///     Performs an animation when hovered over the button
        /// </summary>
        /// <param name="gameTime"></param>
        private void PerformHoverAnimation(GameTime gameTime)
        {
            if (Button == null)
                return;

            var color = Button.IsHovered || CantBeatAlert.IsHovered ? ColorHelper.HexToColor("#575757"): BackgroundColor;
            FadeToColor(color, gameTime.ElapsedGameTime.TotalMilliseconds, 30);
        }

        /// <summary>
        ///     Creates and updates <see cref="Modifiers"/>
        /// </summary>
        private void UpdateModifiers()
        {
            Modifiers?.ForEach(x => x.Destroy());
            Modifiers?.Clear();

            Modifiers = new List<DrawableModifier>();

            var mods = (ModIdentifier) Score.Item.Mods;

            if (mods != ModIdentifier.None && mods.HasFlag(ModIdentifier.HeatlthAdjust))
                mods = (mods & ~ModIdentifier.HeatlthAdjust) | ModIdentifier.Paused;

            var modsList = ModManager.GetModsList(mods);

            if (modsList.Count == 0)
                modsList.Add(ModIdentifier.None);

            for (var i = 0; i < modsList.Count; i++)
            {
                try
                {
                    const int width = 52;
                    const int height = 26;

                    var mod = new DrawableModifier(modsList[i])
                    {
                        Parent = this,
                        Alignment = Alignment.BotLeft,
                        X = Flag.X + width * Modifiers.Count - 4,
                        Y = AccuracyMaxCombo.Y,
                        UsePreviousSpriteBatchOptions = true,
                        Size = new ScalableVector2(width, height),
                        Alpha = 1
                    };

                    if (modsList.Count > 5 && i != 0)
                    {
                        mod.X = Flag.X + width * 0.70f * i - 4;
                    }

                    Modifiers.Add(mod);
                }
                catch (Exception e)
                {
                    Logger.Error(e, LogType.Runtime);
                }
            }
        }

        /// <summary>
        /// </summary>
        private void UpdateAvatar()
        {
            var steamId = (ulong) Score.Item.SteamId;

            if (ConfigManager.LeaderboardSection?.Value == LeaderboardType.Local)
                steamId = SteamUser.GetSteamID().m_SteamID;

            lock (Avatar)
            lock (Avatar.Image)
            {
                if (Score.IsPersonalBest && !Score.Item.IsOnline)
                {
                    Avatar.Image = SteamManager.GetAvatarOrUnknown(steamId);
                    Avatar.Alpha = 1;
                    return;
                }

                if (SteamManager.UserAvatars.ContainsKey(steamId))
                {
                    if (Avatar.Image == SteamManager.UserAvatars[steamId])
                        return;

                    Avatar.Alpha = 0;
                    Avatar.ClearAnimations();
                    Avatar.FadeTo(1, Easing.Linear, 400);

                    Avatar.Image = SteamManager.UserAvatars[steamId];
                    return;
                }

                Avatar.Image = UserInterface.UnknownAvatar;
                Avatar.ClearAnimations();
                Avatar.Alpha = 0;
            }

            SteamManager.SendAvatarRetrievalRequest(steamId);
        }

        /// <summary>
        ///     Updates the state of <see cref="CantBeatAlert"/>
        /// </summary>
        private void UpdateCantBeatAlert()
        {
            // Handle if it is impossible to beat this score with the currently activated mods
            if (new RatingProcessorKeys(MapManager.Selected.Value.DifficultyFromMods(ModManager.Mods)).CalculateRating(100) >=
                Score.Item.PerformanceRating)
            {
                CantBeatAlertShouldBeVisible = false;
                ApplyAlertVisibility();
            }
            else
            {
                CantBeatAlert.X = PerformanceRating.X - PerformanceRating.Width - 10;
                CantBeatAlertShouldBeVisible = true;
                ApplyAlertVisibility();
            }
        }

        /// <summary>
        /// </summary>
        private void UpdateRequiredAccuracyAlert()
        {
            if (CantBeatAlertShouldBeVisible ||
                // ReSharper disable once CompareOfFloatsByEqualityOperator
                ModHelper.GetRateFromMods(ModManager.Mods) == ModHelper.GetRateFromMods((ModIdentifier) Score.Item.Mods))
            {
                RequiredAccuracyAlertShouldBeVisible = false;
                ApplyAlertVisibility();
                return;
            }

            RequiredAccuracyAlertShouldBeVisible = true;
            RequiredAccuracyAlert.X = PerformanceRating.X - PerformanceRating.Width - 10;
            ApplyAlertVisibility();
        }

        /// <summary>
        ///     Updates the state of <see cref="Flag"/>
        /// </summary>
        private void UpdateFlag()
        {
            // Get user's current country
            if (!Score.Item.IsOnline)
            {
                Flag.Region = Flags.GetRegion("XX");
                return;
            }

            try
            {
                Flag.Region = Flags.GetRegion(Score.Item.Country);
            }
            catch (Exception)
            {
                Flag.Region = Flags.GetRegion("XX");
            }
        }

        /// <summary>
        ///     Called when a user's steam avatar has loaded
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void OnSteamAvatarLoaded(object? sender, SteamAvatarLoadedEventArgs e)
        {
            if (e.SteamId != (ulong) Score.Item.SteamId)
                return;

            lock (Avatar)
            lock (Avatar.Image)
            {
                Avatar.Alpha = 0;
                Avatar.ClearAnimations();
                Avatar.FadeTo(1, Easing.Linear, 400);
                Avatar.Image = e.Texture;
            }
        }

        /// <summary>
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void OnModsChanged(object? sender, ModsChangedEventArgs e)
        {
            AddScheduledUpdate(() =>
            {
                if (Score.Item.IsEmptyScore)
                    return;

                UpdateCantBeatAlert();
                UpdateRequiredAccuracyAlert();
                UpdateUsernameWidth();
                UpdateTimePosition();
                UpdateRequiredAccuracyTooltip();
            });
        }

        /// <summary>
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void OnAccuracyDisplayChanged(object? sender, BindableValueChangedEventArgs<bool> e) =>
            AddScheduledUpdate(() => UpdateAccuracyMode(Score));

        /// <summary>
        /// Called when <see cref="AccuracyMaxCombo"/> and <see cref="Grade"> might need to be updated
        /// </summary>
        /// <param name="score"></param>
        private void UpdateAccuracyMode(DrawableLeaderboardScore score)
        {
            var acc = (float)(ConfigManager.LeaderboardSection.Value == LeaderboardType.Local &&
                ConfigManager.LeaderboardRankedAccuracy.Value
                    ? score.Item.RankedAccuracy
                    : score.Item.Accuracy);

            if (ConfigManager.LeaderboardSection.Value == LeaderboardType.Clan)
                AccuracyMaxCombo.Text = $"{StringHelper.AccuracyToString(acc)}";
            else
                AccuracyMaxCombo.Text = $"{score.Item.MaxCombo:N0}x | {StringHelper.AccuracyToString(acc)}";

            var grade = score.Item.Grade == API.Enums.Grade.F
                ? API.Enums.Grade.F
                : GradeHelper.GetGradeFromAccuracy(acc);
            Grade.Image = SkinManager.Skin?.Grades[grade] ?? UserInterface.Logo;
        }

        /// <summary>
        /// </summary>
        private void UpdateRequiredAccuracyTooltip()
        {
            var processor = new RatingProcessorKeys(MapManager.Selected.Value.DifficultyFromMods(ModManager.Mods));

            var requiredAcc = processor.GetAccuracyFromRating(Score.Item.PerformanceRating);

            RequiredAccuracyTooltipOptions.Text = "In order to beat this score with your current modifiers,\n" +
                                                  $"you must achieve higher than {StringHelper.AccuracyToString((float) requiredAcc)} accuracy.";
        }

        /// <summary>
        ///     Fades all of the objects in from zero
        /// </summary>
        public void FadeIn()
        {
            const int targetAlpha = 1;
            var time = 200;
            const Easing easing = Easing.Linear;

            Alpha = 0;

            if (!Score.Item.IsEmptyScore)
            {
                Username.Alpha = 0;
                Clan.Alpha = 0;
                Grade.Alpha = 0;
                Time.Alpha = 0;
                Clock.Alpha = 0;
                PerformanceRating.Alpha = 0;
                AccuracyMaxCombo.Alpha = 0;
                Flag.Alpha = 0;
                Rank.Alpha = 0;
            }

            FadeTo(targetAlpha, easing, time);

            if (!Score.Item.IsEmptyScore)
            {
                Username.FadeTo(targetAlpha, easing, time);
                Clan.FadeTo(targetAlpha, easing, time);
                Grade.FadeTo(targetAlpha, easing, time);
                Time.FadeTo(targetAlpha, easing, time);
                Clock.FadeTo(targetAlpha, easing, time);
                PerformanceRating.FadeTo(targetAlpha, easing, time);
                AccuracyMaxCombo.FadeTo(targetAlpha, easing, time);
                Flag.FadeTo(targetAlpha, easing, time);
                Rank.FadeTo(targetAlpha, easing, time);

                Modifiers?.ForEach(x =>
                {
                    x.Alpha = 0;
                    x.FadeTo(targetAlpha, easing, time);
                });
            }
        }

        /// <summary>
        ///     Makes sure that <see cref="CantBeatAlert"/> and <see cref="RequiredAccuracyAlert"/>
        ///     can only be clickable if the score is visible in the leaderboard
        /// </summary>
        private void ContainAlertIconClickableStatus()
        {
            if (Score.IsPersonalBest || Score.Item.IsEmptyScore)
                return;

            CantBeatAlert.IsClickable = IsScrollVisible && CantBeatAlert.ScreenRectangle.Intersects(Score.Container.ScreenRectangle);
            RequiredAccuracyAlert.IsClickable = CantBeatAlert.IsClickable;
        }

        public void SetScrollVisibility(bool visible)
        {
            if (IsScrollVisible == visible)
                return;

            IsScrollVisible = visible;
            Visible = visible;
            Button.IsClickable = visible && !Score.Item.IsEmptyScore;

            if (Score.Item.IsEmptyScore)
                return;

            SetContentVisibility(visible);
            ApplyAlertVisibility();

            if (!visible)
            {
                CantBeatAlert.IsClickable = false;
                RequiredAccuracyAlert.IsClickable = false;
            }
        }

        private void SetContentVisibility(bool visible)
        {
            if (!Score.IsPersonalBest)
                Rank.Visible = visible;

            Button.Visible = visible;
            Grade.Visible = visible;
            Avatar.Visible = visible;
            Flag.Visible = visible;
            Username.Visible = visible;
            Clan.Visible = visible && Clan.HasClan;
            PerformanceRating.Visible = visible;
            AccuracyMaxCombo.Visible = visible;
            Mods.Visible = visible;
            Clock.Visible = visible;
            Time.Visible = visible;
            Modifiers?.ForEach(x => x.Visible = visible);

            if (!visible)
            {
                CantBeatAlert.Visible = false;
                RequiredAccuracyAlert.Visible = false;
            }
        }

        private void ApplyAlertVisibility()
        {
            if (CantBeatAlert == null || RequiredAccuracyAlert == null)
                return;

            CantBeatAlert.Visible = IsScrollVisible && CantBeatAlertShouldBeVisible;
            RequiredAccuracyAlert.Visible = IsScrollVisible && RequiredAccuracyAlertShouldBeVisible;
        }
    }
}

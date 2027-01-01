using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Xna.Framework;
using Quaver.API.Helpers;
using Quaver.API.Maps;
using Quaver.Shared.Assets;
using Quaver.Shared.Audio;
using Quaver.Shared.Config;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Graphics;
using Wobble.Graphics.Buttons;
using Quaver.Shared.Graphics.Form;
using Quaver.Shared.Graphics.Notifications;
using Quaver.Shared.Helpers;
using Quaver.Shared.Screens.Menu.UI.Jukebox;
using Wobble.Bindables;
using Wobble.Graphics;
using Wobble.Graphics.Sprites.Text;
using Wobble.Graphics.UI.Form;
using Wobble.Managers;

namespace Quaver.Shared.Screens.Edit.Dialogs.Metadata
{
    public class EditorMetadataDialog : YesNoDialog
    {
        private EditScreen Screen { get; }

        private Qua WorkingMap => Screen.WorkingMap;

        private LabelledTextbox Artist { get; set; }

        private LabelledTextbox Title { get; set; }

        private LabelledTextbox Creator { get; set; }

        private LabelledTextbox DifficultyName { get; set; }

        private LabelledTextbox Source { get; set; }

        private LabelledTextarea Tags { get; set; }

        private LabelledTextbox KeyCount { get; set; }

        private LabelledCheckbox ScratchKey { get; set; } = null!;

        private Tooltip CurrentToolTip { get; set; } = null!;

        private LabelledCheckbox BpmAffectsScrollVelocity { get; set; } = null!;

        private Tooltip BpmAffectsScrollVelocityTooltip { get; } = new(
            LocalizationManager.Get("Screen_Editor_BpmAffectsSvTooltip"), Color.White);

        private LabelledCheckbox LegacyLNRendering { get; set; } = null!;

        private Tooltip LegacyLNRenderingTooltip { get; } = new(
            LocalizationManager.Get("Screen_Editor_LegacyLnRenderingTooltip"), Color.White);

        private RoundedButton SyncMetadataButton { get; set; } = null!;

        private Tooltip SyncMetadataTooltip { get; } = new(
            LocalizationManager.Get("Screen_Editor_SyncMetadataTooltip"), Color.White);

        private TextboxTabControl TabControl { get; }

        private const int LabelSize = 18;

        private const int TextboxHeight = 42;

        private const int TextboxLabelSpacing = 8;

        private const int TextareaHeight = 72;

        private const int Spacing = 15;

        public EditorMetadataDialog(EditScreen screen) : base(LocalizationManager.Get("Screen_Editor_EditMetadata"),
            LocalizationManager.Get("Screen_Editor_EditMetadataMessage"))
        {
            Screen = screen;
            Panel.Image = UserInterface.MetadataPanel;

            CreateArtistTextbox();
            CreateSongTitleTextbox();
            CreateDifficultyNameTextbox();
            CreateSourceTextbox();
            CreateTagsTextarea();
            CreateCreatorTextbox();
            CreateKeyCountTextbox();
            CreateBpmAffectsSvCheckbox();
            CreateScratchKeyCheckbox();
            CreateLegacyLNRenderingCheckbox();

            TabControl = new TextboxTabControl(new List<Textbox>()
            {
                Artist!.Textbox,
                Title!.Textbox,
                DifficultyName!.Textbox,
                Source!.Textbox,
                Tags!.Textarea,
                Creator!.Textbox,
                KeyCount!.Textbox
            })
            {
                Parent = this,
            };

            const int Spread = 25;

            YesButton.Y += 32;
            NoButton.Y = YesButton.Y;

            if (CanSyncMetadata())
            {
                const int ButtonSpacing = 230;

                YesButton.Alignment = Alignment.BotCenter;
                YesButton.X = -ButtonSpacing;

                NoButton.Alignment = Alignment.BotCenter;
                NoButton.X = ButtonSpacing;
            }
            else
            {
                YesButton.X -= Spread;
                NoButton.X += Spread;
            }

            CreateSyncMetadataButton();

            Panel.Height = Panel.Children.Max(x => x.Y + x.Height) + YesButton.Height + 40;

            YesAction = OnClickedYes;
        }

        public override void Draw(GameTime gameTime)
        {
            base.Draw(gameTime);

            if (!TryActivate(BpmAffectsScrollVelocityTooltip, BpmAffectsScrollVelocity) &&
                !TryActivate(LegacyLNRenderingTooltip, LegacyLNRendering) &&
                !TryActivate(SyncMetadataTooltip, SyncMetadataButton))
                DeactivateTooltip();
        }

        private void CreateArtistTextbox()
        {
            Artist = new LabelledTextbox(Panel.Width * 0.9f * 0.95f * 0.5f,
                LocalizationManager.Get("Screen_Editor_ArtistName"), LabelSize, TextboxHeight,
                LabelSize, TextboxLabelSpacing, LocalizationManager.Get("Screen_Editor_ArtistNamePlaceholder"), WorkingMap.Artist)
            {
                Parent = Panel,
                Y = Banner.Height + 20,
                X = Panel.Width * 0.05f,
                Alignment = Alignment.TopLeft,
                Textbox = { AllowSubmission = false },
                Tint = Color.Transparent
            };
        }

        private void CreateSongTitleTextbox()
        {
            Title = new LabelledTextbox(Artist.Width, LocalizationManager.Get("Screen_Editor_SongTitle"), LabelSize,
                TextboxHeight, LabelSize, TextboxLabelSpacing,
                LocalizationManager.Get("Screen_Editor_SongTitlePlaceholder"), WorkingMap.Title)
            {
                Parent = Panel,
                Y = Artist.Y,
                X = -Artist.X,
                Alignment = Alignment.TopRight,
                Textbox = { AllowSubmission = false },
                Tint = Color.Transparent
            };
        }

        private void CreateDifficultyNameTextbox()
        {
            DifficultyName = new LabelledTextbox(Artist.Width, LocalizationManager.Get("Screen_Editor_DifficultyName"),
                LabelSize, TextboxHeight, LabelSize, TextboxLabelSpacing,
                LocalizationManager.Get("Screen_Editor_DifficultyNamePlaceholder"), WorkingMap.DifficultyName)
            {
                Parent = Panel,
                Y = Artist.Y + Artist.Height + Spacing,
                X = Artist.X,
                Alignment = Alignment.TopLeft,
                Textbox = { AllowSubmission = false },
                Tint = Color.Transparent
            };
        }

        private void CreateSourceTextbox()
        {
            Source = new LabelledTextbox(Artist.Width, LocalizationManager.Get("Screen_Editor_Source"), LabelSize,
                TextboxHeight, LabelSize, TextboxLabelSpacing, LocalizationManager.Get("Screen_Editor_SourcePlaceholder"),
                WorkingMap.Source)
            {
                Parent = Panel,
                Y = DifficultyName.Y,
                X = -DifficultyName.X,
                Alignment = Alignment.TopRight,
                Textbox = { AllowSubmission = false },
                Tint = Color.Transparent
            };
        }

        private void CreateTagsTextarea()
        {
            Tags = new LabelledTextarea(Panel.Width * 0.9f, LocalizationManager.Get("Screen_Editor_Tags"), LabelSize,
                TextareaHeight, LabelSize, TextboxLabelSpacing,
                LocalizationManager.Get("Screen_Editor_TagsPlaceholder"), WorkingMap.Tags)
            {
                Parent = Panel,
                Y = DifficultyName.Y + DifficultyName.Height + Spacing,
                Alignment = Alignment.TopCenter,
                Textarea =
                {
                    AllowNewLines = false,
                    AllowSubmission = false,
                },
                Tint = Color.Transparent
            };
        }

        private void CreateCreatorTextbox()
        {
            Creator = new LabelledTextbox(Artist.Width, LocalizationManager.Get("Screen_Editor_CreatorUsername"),
                LabelSize, TextboxHeight, LabelSize, TextboxLabelSpacing,
                LocalizationManager.Get("Screen_Editor_CreatorUsernamePlaceholder"), WorkingMap.Creator)
            {
                Parent = Panel,
                Y = Tags.Y + Tags.Height + Spacing,
                X = Artist.X,
                Alignment = Alignment.TopLeft,
                Textbox = { AllowSubmission = false },
                Tint = Color.Transparent
            };
        }

        private void CreateKeyCountTextbox()
        {
            var regex = "";
            for (var i = 1; i <= ModeHelper.MaxKeyCount; i++)
            {
                regex += $"^{i}$";
                if (i != ModeHelper.MaxKeyCount)
                    regex += "|";
            }

            KeyCount = new LabelledTextbox(Artist.Width, LocalizationManager.Get("Screen_Editor_KeyCount"), LabelSize, TextboxHeight, LabelSize,
            TextboxLabelSpacing, $"1-{ModeHelper.MaxKeyCount}", ModeHelper.ToKeyCount(WorkingMap.Mode).ToString())
            {
                Parent = Panel,
                Y = Creator.Y,
                X = -Creator.X,
                Alignment = Alignment.TopRight,
                Tint = Color.Transparent,
                Textbox =
                {
                    AllowSubmission = false,
                    AllowedCharacters = new Regex(regex),
                }
            };
        }

        private void CreateBpmAffectsSvCheckbox()
        {
            BpmAffectsScrollVelocity = new LabelledCheckbox(LocalizationManager.Get("Screen_Editor_BpmAffectsSv"), 18,
                new QuaverCheckbox(new Bindable<bool>(!WorkingMap.BPMDoesNotAffectScrollVelocity)) { DisposeBindableOnDestroy = true })
            {
                Parent = Panel,
                Y = KeyCount.Y + KeyCount.Height + Spacing,
                X = -(Artist.X + KeyCount.Width + (Panel.Width * 0.05f)),
                Alignment = Alignment.TopRight,
            };
        }

        private void CreateScratchKeyCheckbox()
        {
            ScratchKey = new LabelledCheckbox(LocalizationManager.Get("Screen_Editor_ScratchKey"), 18,
                new QuaverCheckbox(new Bindable<bool>(WorkingMap.HasScratchKey)) { DisposeBindableOnDestroy = true })
            {
                Parent = Panel,
                Y = BpmAffectsScrollVelocity.Y,
                X = -BpmAffectsScrollVelocity.X,
                Alignment = Alignment.TopLeft,
            };
        }

        private void CreateLegacyLNRenderingCheckbox()
        {
            LegacyLNRendering = new LabelledCheckbox(LocalizationManager.Get("Screen_Editor_LegacyLnRendering"), 18,
                new QuaverCheckbox(new Bindable<bool>(WorkingMap.LegacyLNRendering)) { DisposeBindableOnDestroy = true })
            {
                Parent = Panel,
                Y = BpmAffectsScrollVelocity.Y + BpmAffectsScrollVelocity.Height + Spacing,
                X = BpmAffectsScrollVelocity.X,
                Alignment = Alignment.TopRight,
            };
        }

        private void CreateSyncMetadataButton()
        {
            var canSyncMetadata = CanSyncMetadata();

            SyncMetadataButton = new RoundedButton((sender, args) => SyncMetadata())
            {
                Parent = Panel,
                Alignment = Alignment.BotCenter,
                Y = YesButton.Y,
                Size = new ScalableVector2(221, 40),
                SetChildrenAlpha = true,
                Visible = canSyncMetadata,
                IsClickable = canSyncMetadata,
                Tint = ColorHelper.HexToColor("#0968AC")
            };

            SyncMetadataButton.SetLabel(FontManager.GetWobbleFont(Fonts.InterSemiBold),
                LocalizationManager.Get("Screen_Editor_SyncMetadata"), 18, Color.White);
        }

        private bool CanSyncMetadata() => Screen.Map.Mapset?.Maps?.Count >= 2;

        public override void Close()
        {
            Artist.Visible = false;
            Title.Visible = false;
            Creator.Visible = false;
            DifficultyName.Visible = false;
            Source.Visible = false;
            Tags.Visible = false;
            KeyCount.Visible = false;
            BpmAffectsScrollVelocity.Visible = false;
            LegacyLNRendering.Visible = false;
            SyncMetadataButton.Visible = false;
            ScratchKey.Visible = false;

            base.Close();
        }

        private void OnClickedYes()
        {
            if (Screen.Map.Game != MapGame.Quaver)
            {
                NotificationManager.Show(NotificationLevel.Warning,
                    LocalizationManager.Get("Screen_Editor_CannotEditImportedMapMetadata"));
                return;
            }

            if (!ApplyMetadataChanges())
                return;

            Screen.Exit(() =>
            {
                Screen.Save(true, true);
                NotificationManager.Show(NotificationLevel.Success,
                    LocalizationManager.Get("Screen_Editor_MapSavedSuccessfully"));

                return new EditScreen(Screen.Map, AudioEngine.LoadMapAudioTrack(Screen.Map));
            }
            );
        }

        private bool ApplyMetadataChanges()
        {
            WorkingMap.Artist = Artist.Textbox.RawText.Trim();
            WorkingMap.Title = Title.Textbox.RawText.Trim();
            WorkingMap.Creator = Creator.Textbox.RawText.Trim();
            WorkingMap.DifficultyName = DifficultyName.Textbox.RawText.Trim();
            WorkingMap.Source = Source.Textbox.RawText.Trim();
            WorkingMap.Tags = Tags.Textarea.RawText.Trim();
            WorkingMap.LegacyLNRendering = LegacyLNRendering.Checkbox.BindedValue.Value;

            if (WorkingMap.TimingPoints.Count > 0)
            {
                if (BpmAffectsScrollVelocity.Checkbox.BindedValue.Value)
                    WorkingMap.DenormalizeSVs();
                else
                    WorkingMap.NormalizeSVs();
            }

            if (string.IsNullOrEmpty(KeyCount.Textbox.RawText.Trim()))
                return false;
            WorkingMap.Mode = ModeHelper.FromKeyCount(int.Parse(KeyCount.Textbox.RawText.Trim()));

            // 7K+1
            WorkingMap.HasScratchKey = ScratchKey.Checkbox.BindedValue.Value;

            var keyCount = ModeHelper.ToKeyCount(WorkingMap.Mode, WorkingMap.HasScratchKey);
            WorkingMap.HitObjects.RemoveAll(x => x.Lane > keyCount);

            return true;
        }

        private void SyncMetadata()
        {
            if (Screen.Map.Game != MapGame.Quaver)
            {
                NotificationManager.Show(NotificationLevel.Warning,
                    LocalizationManager.Get("Screen_Editor_CannotEditImportedMapMetadata"));
                return;
            }

            var maps = Screen.Map.Mapset?.Maps;

            if (maps == null || maps.Count < 2)
                return;

            if (!ApplyMetadataChanges())
                return;

            Screen.Save(true, true);
            NotificationManager.Show(NotificationLevel.Success,
                LocalizationManager.Get("Screen_Editor_MapSavedSuccessfully"));

            var syncedMaps = 0;

            foreach (var map in maps.Where(x => x != Screen.Map && x.Game == MapGame.Quaver))
            {
                var path = $"{ConfigManager.SongDirectory}/{map.Directory}/{map.Path}";

                if (!File.Exists(path))
                    continue;

                var qua = Qua.Parse(path, false);

                qua.Artist = Artist.Textbox.RawText.Trim();
                qua.Title = Title.Textbox.RawText.Trim();
                qua.Creator = Creator.Textbox.RawText.Trim();
                qua.Source = Source.Textbox.RawText.Trim();
                qua.Tags = Tags.Textarea.RawText.Trim();
                qua.SongPreviewTime = WorkingMap.SongPreviewTime;
                qua.Save(path);

                map.Artist = qua.Artist;
                map.Title = qua.Title;
                map.Creator = qua.Creator;
                map.Source = qua.Source;
                map.Tags = qua.Tags;
                map.AudioPreviewTime = qua.SongPreviewTime;
                map.Md5Checksum = MapsetHelper.GetMd5Checksum(path);
                map.LastFileWrite = File.GetLastWriteTimeUtc(path);

                MapDatabaseCache.UpdateMap(map);
                syncedMaps++;
            }

            NotificationManager.Show(NotificationLevel.Success,
                LocalizationManager.Get("Screen_Editor_MetadataSynced", syncedMaps));
        }

        private void DeactivateTooltip()
        {
            if (CurrentToolTip is null)
                return;

            CurrentToolTip = null!;
            Screen.DeactivateTooltip();
        }

        private bool TryActivate(Tooltip tooltip, Drawable drawable)
        {
            if (drawable is null || !drawable.Visible || !drawable.IsHovered())
                return false;

            if (tooltip == CurrentToolTip)
                return true;

            CurrentToolTip = tooltip;
            Screen.ActivateTooltip(tooltip);
            Screen.ActiveTooltip.Parent = this;
            return true;
        }
    }
}

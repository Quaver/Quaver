using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Quaver.API.Enums;
using Quaver.API.Maps.Processors.Scoring;
using Quaver.Shared.Assets;
using Quaver.Shared.Config;
using Quaver.Shared.Database.Judgements;
using Quaver.Shared.Graphics.Form.Dropdowns;
using Quaver.Shared.Graphics.Notifications;
using Quaver.Shared.Scheduling;
using Quaver.Shared.Screens.V2.UI;
using Quaver.Shared.Skinning;
using Quaver.Shared.Skinning.V2;
using Wobble.Bindables;
using Wobble.Graphics;
using Wobble.Graphics.Animations;
using Wobble.Graphics.Buttons;
using Wobble.Graphics.Shaders;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.Sprites.Text;
using Wobble.Graphics.UI.Dialogs;
using Wobble.Graphics.UI.Form;
using Wobble.Graphics.UI.Tooltips;
using Wobble.Input;
using Wobble.Managers;
using Wobble.Platform;
using Wobble.Window;

namespace Quaver.Shared.Screens.V2.Selection.UI.Panel.Modifiers
{
    /// <summary>
    ///     V2 modal dialog for inspecting built-in judgement windows and creating/editing custom presets.
    /// </summary>
    internal sealed class JudgementWindowV2Dialog : DialogScreen
    {
        private const float DialogWidth = 1268;
        private const float LeftPanelWidth = 438;
        private const float RightPanelWidth = 820;
        private const float PanelGap = 10;
        private const float SectionGap = 10;
        private const float Padding = 10;
        private const float CornerRadius = SkinV2BorderRadiusConfig.Normal;

        private const float HeaderHeight = 40;
        private const float MainPanelHeight = 524;
        private const float FooterHeight = 46;

        private const float TabHeight = 40;
        private const float PresetRowHeight = 48;
        private const float PresetRowGap = 10;
        private const float TopControlHeight = 40;

        private const float JudgementRowHeight = 64;
        private const float JudgementRowGap = 10;

        private const int AnimationDurationMs = 150;

        private static readonly Color TitleColor = SkinV2Color.Parse("#4B5973FF");
        private static readonly Color PanelColor = SkinV2Color.Parse("#273038FF");
        private static readonly Color SurfaceColor = SkinV2Color.Parse("#181E25FF");
        private static readonly Color SelectedColor = SkinV2Color.Parse("#6B83B2FF");
        private static readonly Color HoverColor = SkinV2Color.Parse("#354451FF");
        private static readonly Color PrimaryTextColor = SkinV2Color.Parse("#FFFFFFFF");
        private static readonly Color SecondaryTextColor = SkinV2Color.Parse("#D0DBEDFF");
        private static readonly Color MutedTextColor = SkinV2Color.Parse("#A3B2CDFF");
        private static readonly Color CounterTextColor = SkinV2Color.Parse("#6B83B2FF");
        private static readonly Color SliderFillColor = SkinV2Color.Parse("#6B83B2FF");
        private static readonly Color SliderDisabledFillColor = SkinV2Color.Parse("#4B5973FF");
        private static readonly Color SliderTrackColor = SkinV2Color.Parse("#273038FF");
        private static readonly Color ReadOnlyBoxColor = SkinV2Color.Parse("#202830FF");
        private static readonly Color DeleteButtonColor = SkinV2Color.Parse("#F9645DFF");
        private static readonly Color ActionIconBackgroundColor = SkinV2Color.Parse("#181E25B3");
        private static readonly Color ActionIconHoverColor = SkinV2Color.Parse("#181E25FF");

        private static readonly Judgement[] EditableJudgements =
        {
            Judgement.Marv,
            Judgement.Perf,
            Judgement.Great,
            Judgement.Good,
            Judgement.Okay,
            Judgement.Miss
        };

        private static readonly IReadOnlyDictionary<Judgement, float> AccuracyWeights = new Dictionary<Judgement, float>
        {
            { Judgement.Marv, 100f },
            { Judgement.Perf, 98.25f },
            { Judgement.Great, 65f },
            { Judgement.Good, 25f },
            { Judgement.Okay, -100f },
            { Judgement.Miss, -50f }
        };

        private ScrollContainer PreventScroll { get; set; } = null!;
        private FlexContainer DialogLayout { get; set; } = null!;

        // Left panel
        private RoundedButton BuiltInTabButton { get; set; } = null!;
        private RoundedButton CustomTabButton { get; set; } = null!;
        private RoundedButton CreatePresetButton { get; set; } = null!;
        private HorizontalClippingContainer PresetListClip { get; set; } = null!;
        private ScrollContainer PresetListScroll { get; set; } = null!;
        private FlexContainer PresetListLayout { get; set; } = null!;
        private SpriteTextPlus EmptyCustomState { get; set; } = null!;
        private List<PresetListItem> PresetRows { get; } = new List<PresetListItem>();
        private bool ShowingCustomTab { get; set; }

        // Right panel controls
        private CharacterCountTextbox BadgeTextbox { get; set; } = null!;
        private CharacterCountTextbox NameTextbox { get; set; } = null!;
        private Bindable<Judgement> ComboBreakBindable { get; set; } = null!;
        private Bindable<Judgement> LNMissBindable { get; set; } = null!;
        private V2Dropdown<Judgement> ComboBreakDropdown { get; set; } = null!;
        private V2Dropdown<Judgement> LNMissDropdown { get; set; } = null!;
        private Dictionary<Judgement, JudgementWindowRow> JudgementRows { get; } = new Dictionary<Judgement, JudgementWindowRow>();
        private TextboxTabControl TabControl { get; set; } = null!;
        private List<IDisposable> TooltipRegistrations { get; } = new List<IDisposable>();

        private bool Synchronizing { get; set; }
        private bool IsClosing { get; set; }
        private string? NameBeforeEditing { get; set; }

        internal JudgementWindowV2Dialog() : base(0)
        {
            ShowingCustomTab = !JudgementWindowsDatabaseCache.Selected.Value.IsDefault;
            FadeTo(0.85f, Easing.Linear, AnimationDurationMs);
            CreateContent();

            JudgementWindowsDatabaseCache.Selected.ValueChanged += OnSelectedWindowsChanged;
            WindowManager.VirtualScreenSizeChanged += OnVirtualScreenSizeChanged;
        }

        public sealed override void CreateContent()
        {
            if (DialogLayout != null)
                return;

            Size = new ScalableVector2(WindowManager.Width, WindowManager.Height);
            Container.Size = Size;

            PreventScroll = new ScrollContainer(Size, new ScalableVector2(1, 1))
            {
                Parent = Container,
                Tint = Color.Transparent,
                InputEnabled = true,
                CapturesMouseWheelInput = true,
                AllowMiddleMouseDragging = false
            };
            PreventScroll.Scrollbar.Visible = false;

            var totalHeight = HeaderHeight + SectionGap + MainPanelHeight + SectionGap + FooterHeight;
            DialogLayout = new FlexContainer
            {
                Parent = Container,
                Alignment = Alignment.MidCenter,
                Size = new ScalableVector2(DialogWidth, totalHeight),
                Direction = FlexDirection.Column,
                AlignItems = FlexAlignItems.Stretch,
                RowGap = SectionGap
            };

            CreateHeader();
            CreateMainPanels();
            CreateFooter();

            DialogLayout.RefreshLayout();

            RebuildPresetList();
            SyncFromSelected(JudgementWindowsDatabaseCache.Selected.Value);
        }

        private void CreateHeader()
        {
            var headerRow = new Container
            {
                Parent = DialogLayout,
                Size = new ScalableVector2(DialogWidth, HeaderHeight)
            };
            DialogLayout.SetItemOptions(headerRow, new FlexItemOptions { Basis = HeaderHeight, Shrink = 0 });

            var titleText = new SpriteTextPlus(FontManager.GetWobbleFont(SkinV2FontWeightsConfig.Bold), "Judgement Windows", SkinV2FontSizesConfig.TextXl)
            {
                Alignment = Alignment.MidCenter,
                Tint = PrimaryTextColor
            };

            var titleWidth = titleText.Width + 32;
            var titlePill = new Sprite
            {
                Parent = headerRow,
                Alignment = Alignment.MidLeft,
                Size = new ScalableVector2(titleWidth, HeaderHeight),
                Image = RoundedRectTextureCache.Get(titleWidth, HeaderHeight, CornerRadius),
                Tint = TitleColor
            };
            titleText.Parent = titlePill;
        }

        private void CreateMainPanels()
        {
            var mainRow = new FlexContainer
            {
                Parent = DialogLayout,
                Size = new ScalableVector2(DialogWidth, MainPanelHeight),
                Direction = FlexDirection.Row,
                AlignItems = FlexAlignItems.Stretch,
                ColumnGap = PanelGap
            };
            DialogLayout.SetItemOptions(mainRow, new FlexItemOptions { Basis = MainPanelHeight, Shrink = 0 });

            CreateLeftPanel(mainRow);
            CreateRightPanel(mainRow);

            mainRow.RefreshLayout();
        }

        private void CreateLeftPanel(FlexContainer parent)
        {
            var panel = new Sprite
            {
                Parent = parent,
                Size = new ScalableVector2(LeftPanelWidth, MainPanelHeight),
                Image = RoundedRectTextureCache.Get(LeftPanelWidth, MainPanelHeight, CornerRadius),
                Tint = PanelColor
            };
            parent.SetItemOptions(panel, new FlexItemOptions { Basis = LeftPanelWidth, Shrink = 0 });

            var innerWidth = LeftPanelWidth - Padding * 2;
            var createButtonWidth = TabHeight;
            var tabWidth = (innerWidth - createButtonWidth - PanelGap * 2) / 2f;

            var tabsRow = new FlexContainer
            {
                Parent = panel,
                Position = new ScalableVector2(Padding, Padding),
                Size = new ScalableVector2(innerWidth, TabHeight),
                Direction = FlexDirection.Row,
                AlignItems = FlexAlignItems.Stretch,
                ColumnGap = PanelGap
            };

            BuiltInTabButton = CreateTabButton(tabsRow, "Built-in Presets", tabWidth, false);
            CustomTabButton = CreateTabButton(tabsRow, "Custom Presets", tabWidth, true);

            CreatePresetButton = new RoundedButton((sender, args) => CreateNewPreset())
            {
                Parent = tabsRow,
                Size = new ScalableVector2(createButtonWidth, TabHeight),
                CornerRadius = CornerRadius,
                Tint = SurfaceColor,
                PerformHoverFade = true
            };
            CreatePresetButton.SetIcon(GlobalIcons.Get(GlobalIcon.Add), new Vector2(36, 36));
            CreatePresetButton.Icon.Tint = PrimaryTextColor;
            tabsRow.SetItemOptions(CreatePresetButton, new FlexItemOptions { Basis = createButtonWidth, Shrink = 0 });
            TooltipRegistrations.Add(CreatePresetButton.AddTooltip(new TooltipOptions("Create new preset")
            {
                Anchor = TooltipAnchor.TopCenter
            }));

            tabsRow.RefreshLayout();

            var listTop = Padding + TabHeight + Padding;
            var listHeight = MainPanelHeight - listTop - Padding;

            PresetListClip = new HorizontalClippingContainer
            {
                Parent = panel,
                Position = new ScalableVector2(Padding, listTop),
                Size = new ScalableVector2(innerWidth, listHeight)
            };

            PresetListScroll = new ScrollContainer(PresetListClip.Size, PresetListClip.Size)
            {
                Parent = PresetListClip,
                Tint = Color.Transparent,
                AllowScrollbarDragging = true,
                AllowMiddleMouseDragging = true,
                EasingType = Easing.OutQuint,
                ScrollSpeed = 160,
                TimeToCompleteScroll = 900,
                CapturesMouseWheelInput = true,
                UsePreviousSpriteBatchOptions = true
            };
            PresetListScroll.SpriteBatchOptions.SortMode = SpriteSortMode.Immediate;
            PresetListScroll.Scrollbar.UsePreviousSpriteBatchOptions = true;
            V2Scrollbar.Apply(PresetListScroll, width: 10, cornerRadius: 5);
            PresetListScroll.ShowScrollbarBackgroundWhenContentFits = false;
            PresetListScroll.Scrollbar.X = 0;
            PresetListScroll.ScrollbarBackground.X = 0;

            PresetListLayout = new FlexContainer
            {
                Size = new ScalableVector2(innerWidth, 1),
                Direction = FlexDirection.Column,
                AlignItems = FlexAlignItems.Stretch,
                RowGap = PresetRowGap
            };
            PresetListScroll.AddContainedDrawable(PresetListLayout);

            EmptyCustomState = new SpriteTextPlus(FontManager.GetWobbleFont(SkinV2FontWeightsConfig.SemiBold),
                "No custom presets yet.\nClick + to create a custom preset.", SkinV2FontSizesConfig.TextBase)
            {
                Parent = PresetListClip,
                Alignment = Alignment.MidCenter,
                TextAlignment = TextAlignment.Center,
                Tint = MutedTextColor,
                Visible = false
            };

            UpdateTabVisuals();
        }

        private RoundedButton CreateTabButton(FlexContainer parent, string label, float width, bool isCustomTab)
        {
            var button = new RoundedButton((sender, args) => SetActiveTab(isCustomTab))
            {
                Parent = parent,
                Size = new ScalableVector2(width, TabHeight),
                CornerRadius = CornerRadius,
                Tint = SurfaceColor,
                PerformHoverFade = true
            };
            button.SetLabel(FontManager.GetWobbleFont(SkinV2FontWeightsConfig.Bold), label, SkinV2FontSizesConfig.TextBase, PrimaryTextColor);
            parent.SetItemOptions(button, new FlexItemOptions { Basis = width, Shrink = 0 });
            return button;
        }

        private void CreateRightPanel(FlexContainer parent)
        {
            var panel = new Sprite
            {
                Parent = parent,
                Size = new ScalableVector2(RightPanelWidth, MainPanelHeight),
                Image = RoundedRectTextureCache.Get(RightPanelWidth, MainPanelHeight, CornerRadius),
                Tint = PanelColor
            };
            parent.SetItemOptions(panel, new FlexItemOptions { Basis = RightPanelWidth, Shrink = 0 });

            var innerWidth = RightPanelWidth - Padding * 2;
            var selected = JudgementWindowsDatabaseCache.Selected.Value;

            // Top bar: Badge (150) + Name (280) + Combo Break (185) + LN Miss (155) + 3 * 10 gap = 800
            var topBar = new FlexContainer
            {
                Parent = panel,
                Position = new ScalableVector2(Padding, Padding),
                Size = new ScalableVector2(innerWidth, TopControlHeight),
                Direction = FlexDirection.Row,
                AlignItems = FlexAlignItems.Stretch,
                ColumnGap = PanelGap
            };

            BadgeTextbox = new CharacterCountTextbox(150, TopControlHeight, JudgementWindowsDatabaseCache.MaxBadgeLength,
                "Badge", OnBadgeChanged)
            {
                Parent = topBar
            };
            topBar.SetItemOptions(BadgeTextbox, new FlexItemOptions { Basis = 150, Shrink = 0 });
            TooltipRegistrations.Add(BadgeTextbox.Button.AddTooltip(new TooltipOptions("Preset badge (up to 4 characters)")
            {
                Anchor = TooltipAnchor.TopCenter
            }));

            NameTextbox = new CharacterCountTextbox(280, TopControlHeight, null,
                "Preset Name", OnNameChanged, OnNameUnfocused, OnNameFocused)
            {
                Parent = topBar
            };
            topBar.SetItemOptions(NameTextbox, new FlexItemOptions { Basis = 280, Shrink = 0 });
            TooltipRegistrations.Add(NameTextbox.Button.AddTooltip(new TooltipOptions("Preset name")
            {
                Anchor = TooltipAnchor.TopCenter
            }));

            var dropdownStyle = CreateDropdownStyle();
            var dropdownFont = FontManager.GetWobbleFont(SkinV2FontWeightsConfig.Bold);

            ComboBreakBindable = new Bindable<Judgement>(selected.ComboBreakJudgement);
            var comboBreakEntries = new List<DropdownEntry<Judgement>>
            {
                new DropdownOption<Judgement>(Judgement.Perf, "Perfect"),
                new DropdownOption<Judgement>(Judgement.Great, "Great"),
                new DropdownOption<Judgement>(Judgement.Good, "Good"),
                new DropdownOption<Judgement>(Judgement.Okay, "Okay"),
                new DropdownOption<Judgement>(Judgement.Miss, "Miss")
            };
            ComboBreakDropdown = new V2Dropdown<Judgement>(185, ComboBreakBindable, comboBreakEntries, dropdownFont, dropdownStyle, Container)
            {
                Parent = topBar,
                ShowSelectedCheckmark = true,
                SummaryFormatter = _ => "Combo Break",
                DropdownTooltip = "The highest judgement that breaks your combo. Any hit of this judgement or worse resets your combo (Standard: Miss)."
            };
            topBar.SetItemOptions(ComboBreakDropdown, new FlexItemOptions { Basis = 185, Shrink = 0 });
            ComboBreakBindable.ValueChanged += OnComboBreakChanged;

            LNMissBindable = new Bindable<Judgement>(selected.LNMissJudgement ?? Judgement.Good);
            var lnMissEntries = new List<DropdownEntry<Judgement>>
            {
                new DropdownOption<Judgement>(Judgement.Marv, "Marvelous"),
                new DropdownOption<Judgement>(Judgement.Perf, "Perfect"),
                new DropdownOption<Judgement>(Judgement.Great, "Great"),
                new DropdownOption<Judgement>(Judgement.Good, "Good"),
                new DropdownOption<Judgement>(Judgement.Okay, "Okay"),
                new DropdownOption<Judgement>(Judgement.Miss, "Miss")
            };
            LNMissDropdown = new V2Dropdown<Judgement>(155, LNMissBindable, lnMissEntries, dropdownFont, dropdownStyle, Container)
            {
                Parent = topBar,
                ShowSelectedCheckmark = true,
                SummaryFormatter = _ => "LN Miss",
                DropdownTooltip = "The judgement awarded when you release a long note too late or miss its release (Standard: Good)."
            };
            topBar.SetItemOptions(LNMissDropdown, new FlexItemOptions { Basis = 155, Shrink = 0 });
            LNMissBindable.ValueChanged += OnLNMissChanged;

            topBar.RefreshLayout();

            // Inner container for the 6 judgement rows
            var rowsTop = Padding + TopControlHeight + Padding;
            var rowsContainerHeight = MainPanelHeight - rowsTop - Padding;
            var rowsContainer = new Sprite
            {
                Parent = panel,
                Position = new ScalableVector2(Padding, rowsTop),
                Size = new ScalableVector2(innerWidth, rowsContainerHeight),
                Image = RoundedRectTextureCache.Get(innerWidth, rowsContainerHeight, CornerRadius),
                Tint = SurfaceColor
            };

            var rowsLayout = new FlexContainer
            {
                Parent = rowsContainer,
                Position = new ScalableVector2(Padding, Padding),
                Size = new ScalableVector2(innerWidth - Padding * 2, rowsContainerHeight - Padding * 2),
                Direction = FlexDirection.Column,
                AlignItems = FlexAlignItems.Stretch,
                RowGap = JudgementRowGap
            };

            TabControl = new EditableTextboxTabControl(new List<Textbox> { BadgeTextbox, NameTextbox })
            {
                Parent = this
            };

            foreach (var judgement in EditableJudgements)
            {
                var row = new JudgementWindowRow(judgement, AccuracyWeights[judgement], rowsLayout.Width, JudgementRowHeight, OnJudgementValueChanged, IsAnyTextboxFocused)
                {
                    Parent = rowsLayout
                };
                rowsLayout.SetItemOptions(row, new FlexItemOptions { Basis = JudgementRowHeight, Shrink = 0 });
                JudgementRows.Add(judgement, row);
                TabControl.AddTextbox(row.MsTextbox);
            }

            rowsLayout.RefreshLayout();
        }

        private void CreateFooter()
        {
            var footer = new Sprite
            {
                Parent = DialogLayout,
                Size = new ScalableVector2(DialogWidth, FooterHeight),
                Image = RoundedRectTextureCache.Get(DialogWidth, FooterHeight, CornerRadius),
                Tint = PanelColor
            };
            DialogLayout.SetItemOptions(footer, new FlexItemOptions { Basis = FooterHeight, Shrink = 0 });

            new SpriteTextPlus(FontManager.GetWobbleFont(SkinV2FontWeightsConfig.Bold),
                "*Scores with custom windows must be passing on Standard* in order to be ranked!",
                SkinV2FontSizesConfig.TextBase)
            {
                Parent = footer,
                Alignment = Alignment.MidLeft,
                X = 16,
                Tint = PrimaryTextColor
            };
        }

        private static SkinV2DropdownConfig CreateDropdownStyle() => new SkinV2DropdownConfig
        {
            Height = TopControlHeight,
            ItemHeight = 36,
            HorizontalPadding = 10,
            CornerRadius = CornerRadius,
            Font = SkinV2FontWeightsConfig.Bold,
            FontSize = SkinV2FontSizesConfig.TextBase,
            TriggerColor = "#181E25FF",
            ItemColor = SkinV2DropdownConfig.DefaultItemColor,
            HoverColor = "#354451FF",
            SelectedItemColor = "#6B83B2FF",
            TextColor = "#FFFFFFFF",
            SelectedTextColor = "#FFFFFFFF",
            IconColor = "#FFFFFFFF"
        };

        private void SetActiveTab(bool custom)
        {
            if (ShowingCustomTab == custom)
                return;

            ShowingCustomTab = custom;
            UpdateTabVisuals();
            RebuildPresetList();
        }

        private void UpdateTabVisuals()
        {
            BuiltInTabButton.Tint = !ShowingCustomTab ? SelectedColor : SurfaceColor;
            BuiltInTabButton.Label.Tint = !ShowingCustomTab ? PrimaryTextColor : SecondaryTextColor;

            CustomTabButton.Tint = ShowingCustomTab ? SelectedColor : SurfaceColor;
            CustomTabButton.Label.Tint = ShowingCustomTab ? PrimaryTextColor : SecondaryTextColor;
        }

        private void RebuildPresetList(bool scrollToSelected = false)
        {
            foreach (var row in PresetRows)
                row.Destroy();
            PresetRows.Clear();

            var presets = JudgementWindowsDatabaseCache.Presets
                .Where(preset => ShowingCustomTab ? !preset.IsDefault : preset.IsDefault)
                .ToList();

            EmptyCustomState.Visible = ShowingCustomTab && presets.Count == 0;

            var contentHeight = presets.Count * PresetRowHeight + Math.Max(0, presets.Count - 1) * PresetRowGap;
            var scrollable = contentHeight > PresetListClip.Height + 0.5f;
            var rowWidth = scrollable
                ? Math.Max(1f, PresetListClip.Width - PresetListScroll.Scrollbar.Width - PanelGap)
                : PresetListClip.Width;

            PresetListScroll.Scrollbar.Visible = scrollable;
            PresetListScroll.ScrollbarBackground.Visible = scrollable;
            PresetListScroll.InputEnabled = scrollable;

            PresetListLayout.Width = rowWidth;
            PresetListLayout.Height = Math.Max(PresetListClip.Height, contentHeight);

            var selected = JudgementWindowsDatabaseCache.Selected.Value;
            var selectedIndex = -1;

            for (var i = 0; i < presets.Count; i++)
            {
                var preset = presets[i];
                if (ReferenceEquals(preset, selected))
                    selectedIndex = i;

                var item = new PresetListItem(preset, rowWidth, PresetRowHeight, OnPresetClicked, ResetPreset, DeletePreset, IsMouseInsidePresetList)
                {
                    Parent = PresetListLayout
                };
                PresetListLayout.SetItemOptions(item, new FlexItemOptions { Basis = PresetRowHeight, Shrink = 0 });
                PresetRows.Add(item);
            }

            PresetListLayout.RefreshLayout();
            PresetListScroll.ContentContainer.Height = Math.Max(PresetListClip.Height, contentHeight);

            if (!scrollable)
                PresetListScroll.ScrollTo(0, 1);
            else if (scrollToSelected && selectedIndex >= 0)
            {
                var targetY = -Math.Max(0f, selectedIndex * (PresetRowHeight + PresetRowGap) - (PresetListClip.Height - PresetRowHeight));
                PresetListScroll.ScrollTo(targetY, 200);
            }
        }

        private bool IsMouseInsidePresetList()
        {
            var rect = PresetListScroll.ScreenRectangle;
            var pos = MouseManager.CurrentState.Position;
            return pos.X >= rect.Left && pos.X <= rect.Right && pos.Y >= rect.Top && pos.Y <= rect.Bottom;
        }

        private void OnNameFocused()
        {
            var selected = JudgementWindowsDatabaseCache.Selected.Value;
            NameBeforeEditing = selected != null && !selected.IsDefault ? selected.Name : null;
        }

        private void OnNameUnfocused()
        {
            var selected = JudgementWindowsDatabaseCache.Selected.Value;
            if (selected == null || selected.IsDefault)
                return;

            var fallbackName = !string.IsNullOrWhiteSpace(NameBeforeEditing) ? NameBeforeEditing : selected.Name ?? string.Empty;
            NameBeforeEditing = null;

            if (string.Equals(NameTextbox.RawText ?? string.Empty, selected.Name ?? string.Empty, StringComparison.Ordinal))
                return;

            var candidate = (NameTextbox.RawText ?? string.Empty).Trim();

            if (string.IsNullOrWhiteSpace(candidate))
            {
                RestorePresetName(selected, fallbackName);
                return;
            }

            if (JudgementWindowsDatabaseCache.IsNameTaken(candidate, selected))
            {
                NotificationManager.Show(NotificationLevel.Warning, "A preset with that name already exists.");
                RestorePresetName(selected, fallbackName);
                return;
            }

            if (selected.Name != candidate)
            {
                selected.Name = candidate;
                ConfigManager.JudgementWindows.Value = candidate;
                RefreshSelectedPresetRow();
                JudgementWindowsDatabaseCache.NotifyPresetsChanged();
            }

            if (NameTextbox.RawText != candidate)
                NameTextbox.SetState(candidate, true);
        }

        private void RestorePresetName(JudgementWindows selected, string name)
        {
            if (selected.Name != name)
            {
                selected.Name = name;
                ConfigManager.JudgementWindows.Value = name;
                RefreshSelectedPresetRow();
                JudgementWindowsDatabaseCache.NotifyPresetsChanged();
            }

            NameTextbox.SetState(name, true);
        }

        private void OnPresetClicked(JudgementWindows preset)
        {
            if (preset == null || ReferenceEquals(JudgementWindowsDatabaseCache.Selected.Value, preset))
                return;

            CommitAndUnfocusAllInputs();
            JudgementWindowsDatabaseCache.Selected.Value = preset;
        }

        private void SyncFromSelected(JudgementWindows windows)
        {
            if (windows == null)
                return;

            Synchronizing = true;
            try
            {
                var isEditable = !windows.IsDefault;

                BadgeTextbox.SetState(JudgementWindowsDatabaseCache.GetRawBadge(windows), isEditable);
                NameTextbox.SetState(windows.Name ?? string.Empty, isEditable);

                ComboBreakBindable.Value = windows.ComboBreakJudgement;
                ComboBreakDropdown.SetInteractionEnabled(isEditable);

                LNMissBindable.Value = windows.LNMissJudgement ?? Judgement.Good;
                LNMissDropdown.SetInteractionEnabled(isEditable);

                foreach (var pair in JudgementRows)
                    pair.Value.SyncFromWindows(windows);

                foreach (var row in PresetRows)
                    row.RefreshContent();
            }
            finally
            {
                Synchronizing = false;
            }
        }

        private void OnSelectedWindowsChanged(object? sender, BindableValueChangedEventArgs<JudgementWindows> args) =>
            AddScheduledUpdate(() =>
            {
                if (!IsDisposed)
                    SyncFromSelected(args.Value);
            });

        private void OnBadgeChanged(string text)
        {
            if (Synchronizing)
                return;

            var selected = JudgementWindowsDatabaseCache.Selected.Value;
            if (selected == null || selected.IsDefault)
                return;

            JudgementWindowsDatabaseCache.SetBadge(selected, text, persist: false);
            RefreshSelectedPresetRow();
        }

        private void OnNameChanged(string text)
        {
            if (Synchronizing)
                return;

            var selected = JudgementWindowsDatabaseCache.Selected.Value;
            if (selected == null || selected.IsDefault)
                return;

            var trimmed = (text ?? string.Empty).Trim();

            if (string.IsNullOrWhiteSpace(trimmed) || JudgementWindowsDatabaseCache.IsNameTaken(trimmed, selected))
                return;

            selected.Name = trimmed;
            ConfigManager.JudgementWindows.Value = trimmed;
            RefreshSelectedPresetRow();
            JudgementWindowsDatabaseCache.NotifyPresetsChanged();
        }

        private void OnComboBreakChanged(object? sender, BindableValueChangedEventArgs<Judgement> args)
        {
            if (Synchronizing)
                return;

            var selected = JudgementWindowsDatabaseCache.Selected.Value;
            if (selected == null || selected.IsDefault)
                return;

            selected.ComboBreakJudgement = args.Value;
        }

        private void OnLNMissChanged(object? sender, BindableValueChangedEventArgs<Judgement> args)
        {
            if (Synchronizing)
                return;

            var selected = JudgementWindowsDatabaseCache.Selected.Value;
            if (selected == null || selected.IsDefault)
                return;

            selected.LNMissJudgement = args.Value;
        }

        private void OnJudgementValueChanged(Judgement judgement, int value)
        {
            if (Synchronizing)
                return;

            var selected = JudgementWindowsDatabaseCache.Selected.Value;
            if (selected == null || selected.IsDefault)
                return;

            switch (judgement)
            {
                case Judgement.Marv:
                    selected.Marvelous = value;
                    break;
                case Judgement.Perf:
                    selected.Perfect = value;
                    break;
                case Judgement.Great:
                    selected.Great = value;
                    break;
                case Judgement.Good:
                    selected.Good = value;
                    break;
                case Judgement.Okay:
                    selected.Okay = value;
                    break;
                case Judgement.Miss:
                    selected.Miss = value;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(judgement), judgement, null);
            }
        }

        private void CreateNewPreset()
        {
            CommitAndUnfocusAllInputs();

            var nextNumber = GetNextCustomPresetNumber();
            var name = $"Custom {nextNumber}";

            var badge = nextNumber <= 999 ? $"C{nextNumber}" : "CUST";

            var windows = new JudgementWindows
            {
                Name = name,
                IsDefault = false
            };

            if (JudgementWindowsDatabaseCache.Insert(windows) <= 0 || windows.Id <= 0)
            {
                NotificationManager.Show(NotificationLevel.Error, "Failed to create preset.");
                return;
            }

            JudgementWindowsDatabaseCache.Presets.Add(windows);
            JudgementWindowsDatabaseCache.SetBadge(windows, badge);

            ShowingCustomTab = true;
            UpdateTabVisuals();
            JudgementWindowsDatabaseCache.Selected.Value = windows;
            RebuildPresetList(scrollToSelected: true);
            SyncFromSelected(windows);
        }

        private static int GetNextCustomPresetNumber()
        {
            var customCount = JudgementWindowsDatabaseCache.Presets.Count(preset => !preset.IsDefault);
            var candidate = customCount + 1;
            var existingNames = new HashSet<string>(
                JudgementWindowsDatabaseCache.Presets.Select(preset => preset.Name ?? string.Empty),
                StringComparer.OrdinalIgnoreCase);

            while (existingNames.Contains($"Custom {candidate}"))
                candidate++;

            return candidate;
        }

        private void DeletePreset(JudgementWindows target)
        {
            if (target == null || target.IsDefault)
                return;

            CommitAndUnfocusAllInputs();

            var wasSelected = ReferenceEquals(JudgementWindowsDatabaseCache.Selected.Value, target);
            var customPresets = JudgementWindowsDatabaseCache.Presets.Where(preset => !preset.IsDefault).ToList();
            var customIndex = customPresets.IndexOf(target);

            if (!JudgementWindowsDatabaseCache.TryDelete(target))
            {
                NotificationManager.Show(NotificationLevel.Error, "Failed to delete preset.");
                return;
            }

            JudgementWindowsDatabaseCache.Presets.Remove(target);

            if (wasSelected)
            {
                var remainingCustom = JudgementWindowsDatabaseCache.Presets.Where(preset => !preset.IsDefault).ToList();
                var nextSelection = remainingCustom.Count > 0
                    ? remainingCustom[Math.Clamp(customIndex - 1, 0, remainingCustom.Count - 1)]
                    : JudgementWindowsDatabaseCache.Standard;

                JudgementWindowsDatabaseCache.Selected.Value = nextSelection;
                SyncFromSelected(nextSelection);
            }

            JudgementWindowsDatabaseCache.NotifyPresetsChanged();
            RebuildPresetList(scrollToSelected: wasSelected);
        }

        private void ResetPreset(JudgementWindows target)
        {
            if (target == null || target.IsDefault)
                return;

            var standard = JudgementWindowsDatabaseCache.Standard;
            target.Marvelous = standard.Marvelous;
            target.Perfect = standard.Perfect;
            target.Great = standard.Great;
            target.Good = standard.Good;
            target.Okay = standard.Okay;
            target.Miss = standard.Miss;
            target.ComboBreakJudgement = standard.ComboBreakJudgement;
            target.LNMissJudgement = standard.LNMissJudgement ?? Judgement.Good;

            if (ReferenceEquals(JudgementWindowsDatabaseCache.Selected.Value, target))
                SyncFromSelected(target);
        }

        private void RefreshSelectedPresetRow()
        {
            var selected = JudgementWindowsDatabaseCache.Selected.Value;
            foreach (var row in PresetRows)
            {
                if (ReferenceEquals(row.Preset, selected))
                    row.RefreshContent();
            }
        }

        private bool IsAnyTextboxFocused() =>
            BadgeTextbox.Focused || NameTextbox.Focused || JudgementRows.Values.Any(row => row.MsTextbox.Focused);

        private void CommitAndUnfocusAllInputs()
        {
            BadgeTextbox.CommitAndUnfocus();
            var nameWasFocused = NameTextbox.Focused;
            NameTextbox.CommitAndUnfocus();

            if (nameWasFocused)
                OnNameUnfocused();
            else
            {
                var selected = JudgementWindowsDatabaseCache.Selected.Value;
                if (selected != null && !selected.IsDefault &&
                    (string.IsNullOrWhiteSpace(NameTextbox.RawText) ||
                     JudgementWindowsDatabaseCache.IsNameTaken(NameTextbox.RawText, selected)))
                    NameTextbox.SetState(selected.Name ?? string.Empty, true);
            }

            foreach (var row in JudgementRows.Values)
                row.CommitAndUnfocus();
        }

        public override void Update(GameTime gameTime)
        {
            if (Container.Width != Width || Container.Height != Height)
            {
                Container.Size = Size;
                PreventScroll.Size = Size;
            }

            if (!DialogManager.IsInputAllowed(this))
            {
                if (IsAnyTextboxFocused())
                    CommitAndUnfocusAllInputs();

                if (ComboBreakDropdown?.Opened == true)
                    ComboBreakDropdown.CloseImmediately();

                if (LNMissDropdown?.Opened == true)
                    LNMissDropdown.CloseImmediately();
            }

            base.Update(gameTime);
        }

        public override void HandleInput(GameTime gameTime)
        {
            if (IsClosing || DialogManager.Dialogs.LastOrDefault() != this)
                return;

            if (KeyboardManager.IsUniqueKeyPress(Keys.Escape))
            {
                if (V2DropdownRegistry.HasActiveDropdown)
                {
                    V2DropdownRegistry.CloseActive();
                    return;
                }

                if (IsAnyTextboxFocused())
                {
                    CommitAndUnfocusAllInputs();
                    return;
                }

                Close();
                return;
            }

            if (MouseManager.IsUniquePress(MouseButton.Left))
            {
                if (V2DropdownRegistry.HasActiveDropdown || NotificationManager.IsPointerOverActiveNotification)
                    return;

                if (!DialogLayout.IsHovered())
                    Close();
            }
        }

        public void Close()
        {
            if (IsClosing)
                return;

            IsClosing = true;
            CommitAndUnfocusAllInputs();
            ComboBreakDropdown?.CloseImmediately();
            LNMissDropdown?.CloseImmediately();

            ThreadScheduler.Run(JudgementWindowsDatabaseCache.UpdateAll);
            JudgementWindowsDatabaseCache.NotifyPresetsChanged();

            DialogManager.Dismiss(this);
        }

        private void OnVirtualScreenSizeChanged(object? sender, WindowVirtualScreenSizeChangedEventArgs args) =>
            AddScheduledUpdate(() =>
            {
                if (IsDisposed)
                    return;

                Size = new ScalableVector2(args.Size.X, args.Size.Y);
                Container.Size = Size;
                PreventScroll.Size = Size;
            });

        public override void Destroy()
        {
            JudgementWindowsDatabaseCache.Selected.ValueChanged -= OnSelectedWindowsChanged;
            WindowManager.VirtualScreenSizeChanged -= OnVirtualScreenSizeChanged;

            if (ComboBreakBindable != null)
            {
                ComboBreakBindable.ValueChanged -= OnComboBreakChanged;
                ComboBreakBindable.Dispose();
            }

            if (LNMissBindable != null)
            {
                LNMissBindable.ValueChanged -= OnLNMissChanged;
                LNMissBindable.Dispose();
            }

            foreach (var tooltip in TooltipRegistrations)
                tooltip.Dispose();
            TooltipRegistrations.Clear();

            ComboBreakDropdown?.CloseImmediately();
            LNMissDropdown?.CloseImmediately();
            PreventScroll?.Destroy();

            base.Destroy();
        }

        /// <summary>
        ///     A single selectable preset row in the left panel.
        /// </summary>
        private sealed class PresetListItem : RoundedButton
        {
            private const float ActionButtonSize = 32;
            private const float ActionIconSize = 28;
            private const float ActionButtonGap = 6;
            private const float RightPadding = 8;

            internal JudgementWindows Preset { get; }
            private JudgementWindowBadgeView BadgeView { get; }
            private MarqueeSpriteText NameLabel { get; }
            private float FullTextWidth { get; }
            private float CompactTextWidth { get; }
            private Func<bool> ViewportHitTest { get; }
            private RowActionIconButton? ResetActionButton { get; }
            private RowActionIconButton? DeleteActionButton { get; }
            private IDisposable? ResetTooltipRegistration { get; }
            private IDisposable? DeleteTooltipRegistration { get; }
            private bool ActionsVisible { get; set; }

            internal PresetListItem(JudgementWindows preset, float width, float height,
                Action<JudgementWindows> onClick, Action<JudgementWindows> onReset,
                Action<JudgementWindows> onDelete, Func<bool> viewportHitTest)
                : base((sender, args) => onClick(preset))
            {
                Preset = preset;
                ViewportHitTest = viewportHitTest;
                Size = new ScalableVector2(width, height);
                CornerRadius = JudgementWindowV2Dialog.CornerRadius;
                Tint = SurfaceColor;
                PerformHoverFade = false;
                UsePreviousSpriteBatchOptions = true;

                BadgeView = new JudgementWindowBadgeView(preset)
                {
                    Parent = this,
                    Alignment = Alignment.MidLeft,
                    X = 12
                };
                BadgeView.SetUsePreviousSpriteBatchOptions(true);

                var textX = BadgeView.X + BadgeView.Width + 12;
                FullTextWidth = Math.Max(1f, width - textX - 12);
                CompactTextWidth = Math.Max(1f, width - textX - RightPadding - ActionButtonSize * 2 - ActionButtonGap - 12);

                NameLabel = new MarqueeSpriteText(FontManager.GetWobbleFont(SkinV2FontWeightsConfig.Bold),
                    preset.Name ?? string.Empty, SkinV2FontSizesConfig.TextLg, FullTextWidth)
                {
                    Parent = this,
                    Alignment = Alignment.MidLeft,
                    X = textX,
                    UsePreviousSpriteBatchOptions = true
                };
                NameLabel.TextSprite.Tint = PrimaryTextColor;
                NameLabel.StartDelayMilliseconds = 450;

                if (!preset.IsDefault)
                {
                    DeleteActionButton = new RowActionIconButton(viewportHitTest, (sender, args) => onDelete(preset))
                    {
                        Parent = this,
                        Alignment = Alignment.MidRight,
                        X = -RightPadding,
                        Size = new ScalableVector2(ActionButtonSize, ActionButtonSize),
                        CornerRadius = JudgementWindowV2Dialog.CornerRadius,
                        Tint = ActionIconBackgroundColor,
                        PerformHoverFade = false,
                        Depth = -100,
                        Visible = false,
                        IsClickable = false,
                        IsInteractionEnabled = false,
                        UsePreviousSpriteBatchOptions = true
                    };
                    DeleteActionButton.SetIcon(GlobalIcons.Get(GlobalIcon.Remove), new Vector2(ActionIconSize));
                    DeleteActionButton.Icon.Tint = DeleteButtonColor;
                    DeleteActionButton.Icon.UsePreviousSpriteBatchOptions = true;
                    DeleteTooltipRegistration = DeleteActionButton.AddTooltip(new TooltipOptions("Delete preset")
                    {
                        Anchor = TooltipAnchor.TopCenter
                    });

                    ResetActionButton = new RowActionIconButton(viewportHitTest, (sender, args) => onReset(preset))
                    {
                        Parent = this,
                        Alignment = Alignment.MidRight,
                        X = -(RightPadding + ActionButtonSize + ActionButtonGap),
                        Size = new ScalableVector2(ActionButtonSize, ActionButtonSize),
                        CornerRadius = JudgementWindowV2Dialog.CornerRadius,
                        Tint = ActionIconBackgroundColor,
                        PerformHoverFade = false,
                        Depth = -100,
                        Visible = false,
                        IsClickable = false,
                        IsInteractionEnabled = false,
                        UsePreviousSpriteBatchOptions = true
                    };
                    ResetActionButton.SetIcon(GlobalIcons.Get(GlobalIcon.Reset), new Vector2(ActionIconSize));
                    ResetActionButton.Icon.Tint = PrimaryTextColor;
                    ResetActionButton.Icon.UsePreviousSpriteBatchOptions = true;
                    ResetTooltipRegistration = ResetActionButton.AddTooltip(new TooltipOptions("Reset preset to Standard*")
                    {
                        Anchor = TooltipAnchor.TopCenter
                    });
                }

                RefreshContent();
            }

            internal void RefreshContent()
            {
                BadgeView.SetWindows(Preset);
                UpdateActionButtonsState();
                UpdateNameText();
                UpdateBackgroundColor();
            }

            protected override bool IsMouseInClickArea() =>
                base.IsMouseInClickArea() && (ViewportHitTest == null || ViewportHitTest());

            public override void Update(GameTime gameTime)
            {
                base.Update(gameTime);
                UpdateActionButtonsState();
                UpdateMarqueeState();
                UpdateBackgroundColor();
            }

            public override void Destroy()
            {
                ResetTooltipRegistration?.Dispose();
                DeleteTooltipRegistration?.Dispose();
                base.Destroy();
            }

            private bool IsRowOrActionHovered() =>
                IsHovered || (ResetActionButton?.IsHovered ?? false) || (DeleteActionButton?.IsHovered ?? false);

            private void UpdateNameText()
            {
                var targetText = Preset.Name ?? string.Empty;
                var targetWidth = ActionsVisible ? CompactTextWidth : FullTextWidth;
                var textChanged = NameLabel.TextSprite.Text != targetText;
                var widthChanged = Math.Abs(NameLabel.Width - targetWidth) > 0.5f;

                if (textChanged)
                    NameLabel.TextSprite.Text = targetText;

                if (widthChanged)
                    NameLabel.Width = targetWidth;

                if (textChanged || widthChanged)
                    NameLabel.ResetPosition();
            }

            private void UpdateMarqueeState()
            {
                var active = ReferenceEquals(JudgementWindowsDatabaseCache.Selected.Value, Preset) || IsRowOrActionHovered();
                if (NameLabel.IsActive != active)
                    NameLabel.IsActive = active;
            }

            private void UpdateActionButtonsState()
            {
                if (ResetActionButton == null || DeleteActionButton == null)
                    return;

                var isSelected = ReferenceEquals(JudgementWindowsDatabaseCache.Selected.Value, Preset);
                var showActions = isSelected || IsRowOrActionHovered();

                if (ActionsVisible != showActions)
                {
                    ActionsVisible = showActions;
                    ResetActionButton.Visible = showActions;
                    ResetActionButton.IsClickable = showActions;
                    ResetActionButton.IsInteractionEnabled = showActions;

                    DeleteActionButton.Visible = showActions;
                    DeleteActionButton.IsClickable = showActions;
                    DeleteActionButton.IsInteractionEnabled = showActions;

                    UpdateNameText();
                }

                if (!showActions)
                    return;

                ResetActionButton.Tint = ResetActionButton.IsHovered ? ActionIconHoverColor : ActionIconBackgroundColor;
                DeleteActionButton.Tint = DeleteActionButton.IsHovered ? DeleteButtonColor : ActionIconBackgroundColor;
                DeleteActionButton.Icon.Tint = DeleteActionButton.IsHovered ? PrimaryTextColor : DeleteButtonColor;
            }

            private void UpdateBackgroundColor()
            {
                if (ReferenceEquals(JudgementWindowsDatabaseCache.Selected.Value, Preset))
                    Tint = SelectedColor;
                else if (IsRowOrActionHovered())
                    Tint = HoverColor;
                else
                    Tint = SurfaceColor;
            }

            private sealed class RowActionIconButton : RoundedButton
            {
                private Func<bool> ViewportHitTest { get; }

                internal RowActionIconButton(Func<bool> viewportHitTest, EventHandler clickAction) : base(clickAction)
                {
                    ViewportHitTest = viewportHitTest;
                }

                protected override bool IsMouseInClickArea() =>
                    base.IsMouseInClickArea() && (ViewportHitTest == null || ViewportHitTest());
            }
        }

        /// <summary>
        ///     Rounded text input with a live right-aligned character counter and clipped text region.
        /// </summary>
        private sealed class CharacterCountTextbox : Textbox
        {
            private const float HorizontalPadding = 12f;
            private const float DisabledOpacity = 0.65f;

            private HorizontalClippingContainer InputClip { get; }
            private SpriteTextPlus CounterLabel { get; }
            private Action<string> OnChanged { get; }
            private Action? OnUnfocused { get; }
            private Action? OnFocused { get; }
            private int? MaxLength { get; }
            private bool Editable { get; set; } = true;
            private bool WasFocused { get; set; }
            private string LastReportedText { get; set; } = string.Empty;

            internal CharacterCountTextbox(float width, float height, int? maxLength, string placeholder, Action<string> onChanged, Action? onUnfocused = null, Action? onFocused = null)
                : base(new ScalableVector2(width, height), FontManager.GetWobbleFont(SkinV2FontWeightsConfig.Bold),
                    SkinV2FontSizesConfig.TextBase, string.Empty, placeholder)
            {
                MaxLength = maxLength;
                OnChanged = onChanged;
                OnUnfocused = onUnfocused;
                OnFocused = onFocused;
                MaxCharacters = maxLength ?? int.MaxValue;
                Tint = SurfaceColor;
                Image = RoundedRectTextureCache.Get(width, height, JudgementWindowV2Dialog.CornerRadius);
                Cursor.Tint = PrimaryTextColor;
                Scrollbar.Visible = false;
                InputEnabled = false;
                AllowSubmission = false;
                StoppedTypingActionCalltime = 1;

                InputText.X = 0;

                CounterLabel = new SpriteTextPlus(FontManager.GetWobbleFont(SkinV2FontWeightsConfig.SemiBold), maxLength.HasValue ? $"0/{maxLength.Value}" : string.Empty, SkinV2FontSizesConfig.TextSm)
                {
                    Parent = this,
                    Alignment = Alignment.MidRight,
                    X = -HorizontalPadding,
                    Tint = CounterTextColor,
                    Visible = maxLength.HasValue,
                    UsePreviousSpriteBatchOptions = true
                };

                InputClip = new HorizontalClippingContainer
                {
                    Parent = this,
                    Position = new ScalableVector2(HorizontalPadding, 0),
                    Size = new ScalableVector2(1, height)
                };
                ContentContainer.Parent = InputClip;

                OnStoppedTyping += HandleValueChanged;
                Button.ClickedOutside += (sender, args) => HandleValueChanged(RawText);
                UpdateCounterAndClip();
            }

            internal void SetState(string text, bool editable)
            {
                Editable = editable;
                var value = text ?? string.Empty;
                RawText = value;
                LastReportedText = value;

                ClearSelection();

                if (!editable)
                    Focused = false;

                Button.IsClickable = editable;
                Button.IsInteractionEnabled = editable;
                UpdateCounterAndClip();
            }

            internal void CommitAndUnfocus()
            {
                ClearSelection();

                if (!Focused)
                    return;

                HandleValueChanged(RawText);
                Focused = false;
            }

            internal void ClearSelection()
            {
                Selected = false;
                SelectedPart = (0, 0);
                SelectedSprite.Alpha = 0;
                UpdateSelectedSprite();
            }

            protected override void HandleEnter()
            {
                if (!Focused)
                    return;

                if (TextInputManager.IsTextCompositionActive)
                    return;

                if (TextInputManager.ConsumeTextCompositionCommitPending())
                    return;

                if (ConsumeTextInputReceivedThisFrame())
                    return;

                if (KeyboardManager.IsUniqueKeyPress(Keys.Enter))
                {
                    CommitAndUnfocus();
                    OnUnfocused?.Invoke();
                    WasFocused = false;
                }
            }

            public override void Update(GameTime gameTime)
            {
                if (!Editable && Focused)
                    Focused = false;

                if (!Focused && (Selected || SelectedSprite.Visible))
                    ClearSelection();

                Button.IsClickable = Editable;
                Button.IsInteractionEnabled = Editable;

                base.Update(gameTime);

                if (!WasFocused && Focused)
                    OnFocused?.Invoke();

                if (WasFocused && !Focused)
                    OnUnfocused?.Invoke();

                WasFocused = Focused;

                var current = RawText ?? string.Empty;
                if (Editable && current != LastReportedText)
                    HandleValueChanged(current);

                UpdateCounterAndClip();

                InputText.Tint = string.IsNullOrEmpty(current)
                    ? CounterTextColor
                    : Editable ? PrimaryTextColor : MutedTextColor;
                InputText.Alpha = Editable ? 1f : DisabledOpacity;
                CounterLabel.Alpha = Editable ? 1f : DisabledOpacity;
            }

            protected override void CalculateContainerX()
            {
                base.CalculateContainerX();
                if (InputClip == null)
                    return;

                var caretRight = ContentContainer.X + Cursor.X + Cursor.Width;
                var visibleRight = InputClip.Width - 4;
                if (caretRight > visibleRight)
                    ContentContainer.X -= caretRight - visibleRight;
            }

            private void HandleValueChanged(string value)
            {
                if (!Editable)
                    return;

                var text = value ?? string.Empty;
                if (text == LastReportedText)
                    return;

                LastReportedText = text;
                OnChanged?.Invoke(text);
            }

            private void UpdateCounterAndClip()
            {
                float clipWidth;
                if (MaxLength.HasValue)
                {
                    var length = (RawText ?? string.Empty).Length;
                    var displayMax = Math.Max(MaxLength.Value, length);
                    var counterText = $"{length}/{displayMax}";
                    if (CounterLabel.Text != counterText)
                        CounterLabel.Text = counterText;

                    clipWidth = Math.Max(1f, Width - HorizontalPadding * 2 - CounterLabel.Width - 8);
                }
                else
                {
                    clipWidth = Math.Max(1f, Width - HorizontalPadding * 2);
                }

                if (Math.Abs(InputClip.Width - clipWidth) > 0.5f)
                {
                    InputClip.Position = new ScalableVector2(HorizontalPadding, 0);
                    InputClip.Size = new ScalableVector2(clipWidth, Height);
                }
            }
        }

        /// <summary>
        ///     One judgement row containing the gameplay judgement icon, rounded slider, ms textbox, and read-only accuracy weight.
        /// </summary>
        private sealed class JudgementWindowRow : Container
        {
            private const int MinWindowMs = 1;
            private const int MaxWindowMs = 500;
            private const float BuiltInIconSlotWidth = 64;
            private const float BuiltInIconMaxHeight = 62;
            private const float CustomIconSlotWidth = 110;
            private const float CustomIconMaxHeight = 52;
            private const float IconAndSliderCombinedWidth = 530;
            private const float SliderHeight = 26;
            private const float MsBoxWidth = 70;
            private const float ValueBoxHeight = 36;
            private const float MsUnitWidth = 28;
            private const float WeightBoxWidth = 82;
            private const float PercentUnitWidth = 18;

            private static readonly Regex DigitsOnly = new Regex("^[0-9]*$", RegexOptions.Compiled);

            private Judgement Judgement { get; }
            private Action<Judgement, int> OnValueChanged { get; }
            private Func<bool> IsAnyTextboxFocused { get; }
            private float SliderWidth { get; }

            private Sprite TrackSprite { get; }
            private Sprite FillSprite { get; }
            private RoundedButton SliderHitbox { get; }
            internal CenteredNumericTextbox MsTextbox { get; }

            private int CurrentValue { get; set; } = MinWindowMs;
            private bool Editable { get; set; }

            internal JudgementWindowRow(Judgement judgement, float accuracyWeight, float width, float height,
                Action<Judgement, int> onValueChanged, Func<bool> isAnyTextboxFocused)
            {
                Judgement = judgement;
                OnValueChanged = onValueChanged;
                IsAnyTextboxFocused = isAnyTextboxFocused;
                Size = new ScalableVector2(width, height);

                var useCustomSlot = SkinManager.Skin?.CustomJudgements.Count > 0;
                var iconSlotWidth = useCustomSlot ? CustomIconSlotWidth : BuiltInIconSlotWidth;
                var iconMaxHeight = useCustomSlot ? CustomIconMaxHeight : BuiltInIconMaxHeight;
                SliderWidth = IconAndSliderCombinedWidth - iconSlotWidth;

                var x = 0f;

                // 1. Judgement Icon (custom skin judgement if present, otherwise built-in GameplayJudgements atlas)
                var iconSlot = new Container
                {
                    Parent = this,
                    Alignment = Alignment.MidLeft,
                    X = x,
                    Size = new ScalableVector2(iconSlotWidth, height)
                };
                CreateJudgementSprite(iconSlot, judgement, iconSlotWidth, iconMaxHeight);
                x += iconSlotWidth + 14;

                // 2. Rounded Slider
                var sliderContainer = new Container
                {
                    Parent = this,
                    Alignment = Alignment.MidLeft,
                    X = x,
                    Size = new ScalableVector2(SliderWidth, SliderHeight)
                };

                TrackSprite = new Sprite
                {
                    Parent = sliderContainer,
                    Size = sliderContainer.Size,
                    Image = RoundedRectTextureCache.Get(SliderWidth, SliderHeight, JudgementWindowV2Dialog.CornerRadius),
                    Tint = SliderTrackColor
                };

                FillSprite = new Sprite
                {
                    Parent = sliderContainer,
                    Size = sliderContainer.Size,
                    Tint = SliderFillColor
                };

                SliderHitbox = new RoundedButton((sender, args) => UpdateFromMouse())
                {
                    Parent = sliderContainer,
                    Size = sliderContainer.Size,
                    CornerRadius = JudgementWindowV2Dialog.CornerRadius,
                    Tint = Color.Transparent,
                    PerformHoverFade = false
                };
                x += SliderWidth + 14;

                // 3. Milliseconds Textbox
                MsTextbox = new CenteredNumericTextbox(MsBoxWidth, ValueBoxHeight, CommitAndUnfocus)
                {
                    Parent = this,
                    Alignment = Alignment.MidLeft,
                    X = x,
                    Image = RoundedRectTextureCache.Get(MsBoxWidth, ValueBoxHeight, JudgementWindowV2Dialog.CornerRadius),
                    Tint = SliderTrackColor,
                    AllowedCharacters = DigitsOnly,
                    MaxCharacters = 3,
                    AllowSubmission = false,
                    InputEnabled = false,
                    StoppedTypingActionCalltime = 1
                };
                MsTextbox.Cursor.Tint = PrimaryTextColor;
                MsTextbox.OnStoppedTyping += OnMsTextTyped;
                MsTextbox.Button.ClickedOutside += (sender, args) => CommitMsText();
                x += MsBoxWidth + 6;

                // 4. "ms" Label
                new SpriteTextPlus(FontManager.GetWobbleFont(SkinV2FontWeightsConfig.Bold), "ms", SkinV2FontSizesConfig.TextBase)
                {
                    Parent = this,
                    Alignment = Alignment.MidLeft,
                    X = x,
                    Tint = SecondaryTextColor
                };
                x += MsUnitWidth + 12;

                // 5. Read-only Accuracy Weight Box
                var weightBox = new Sprite
                {
                    Parent = this,
                    Alignment = Alignment.MidLeft,
                    X = x,
                    Size = new ScalableVector2(WeightBoxWidth, ValueBoxHeight),
                    Image = RoundedRectTextureCache.Get(WeightBoxWidth, ValueBoxHeight, JudgementWindowV2Dialog.CornerRadius),
                    Tint = ReadOnlyBoxColor
                };
                new SpriteTextPlus(FontManager.GetWobbleFont(SkinV2FontWeightsConfig.SemiBold),
                    accuracyWeight.ToString("0.##", CultureInfo.InvariantCulture), SkinV2FontSizesConfig.TextBase)
                {
                    Parent = weightBox,
                    Alignment = Alignment.MidCenter,
                    Tint = MutedTextColor
                };
                x += WeightBoxWidth + 6;

                // 6. "%" Label
                new SpriteTextPlus(FontManager.GetWobbleFont(SkinV2FontWeightsConfig.Bold), "%", SkinV2FontSizesConfig.TextBase)
                {
                    Parent = this,
                    Alignment = Alignment.MidLeft,
                    X = x,
                    Tint = SecondaryTextColor
                };

                UpdateVisuals();
            }

            private static void CreateJudgementSprite(Container parent, Judgement judgement, float maxWidth, float maxHeight)
            {
                TextureRegion img;
                if (SkinManager.Skin?.HasCustomJudgement(judgement) == true &&
                    SkinManager.Skin.Judgements.TryGetValue(judgement, out var frames) &&
                    frames.Count > 0)
                {
                    img = frames[0];
                }
                else
                {
                    img = GlobalGameplayAssets.GetGameplayJudgement(judgement);
                }

                if (img.Width <= 0 || img.Height <= 0)
                    return;

                var scale = Math.Min(maxWidth / img.Width, maxHeight / img.Height);
                new Sprite
                {
                    Parent = parent,
                    Alignment = Alignment.MidCenter,
                    Region = img,
                    Size = new ScalableVector2(img.Width * scale, img.Height * scale)
                };
            }

            internal void SyncFromWindows(JudgementWindows windows)
            {
                Editable = !windows.IsDefault;
                CurrentValue = Math.Clamp((int)windows.GetValueFromJudgement(Judgement), MinWindowMs, MaxWindowMs);

                if (!Editable)
                    MsTextbox.Focused = false;

                MsTextbox.ClearSelection();

                SliderHitbox.IsClickable = Editable;
                SliderHitbox.IsInteractionEnabled = Editable;
                MsTextbox.Button.IsClickable = Editable;
                MsTextbox.Button.IsInteractionEnabled = Editable;

                MsTextbox.RawText = CurrentValue.ToString(CultureInfo.InvariantCulture);
                UpdateVisuals();
            }

            internal void CommitAndUnfocus()
            {
                MsTextbox.ClearSelection();

                if (!MsTextbox.Focused)
                    return;

                CommitMsText();
                MsTextbox.Focused = false;
            }

            public override void Update(GameTime gameTime)
            {
                if (!Editable && MsTextbox.Focused)
                    MsTextbox.Focused = false;

                base.Update(gameTime);

                if (!Editable)
                    return;

                if (SliderHitbox.IsHeld && SliderHitbox.MouseButtonClicked == MouseButton.Left)
                {
                    if (MsTextbox.Focused)
                    {
                        CommitMsText();
                        MsTextbox.Focused = false;
                    }

                    UpdateFromMouse();
                }

                if (!IsAnyTextboxFocused() && SliderHitbox.IsHovered && DialogManager.IsInputAllowed(this))
                {
                    if (KeyboardManager.IsUniqueKeyPress(Keys.Left))
                        SetValue(CurrentValue - 1, true);
                    else if (KeyboardManager.IsUniqueKeyPress(Keys.Right))
                        SetValue(CurrentValue + 1, true);
                }
            }

            private void UpdateFromMouse()
            {
                if (!Editable || SliderHitbox.AbsoluteSize.X <= 0)
                    return;

                var ratio = MathHelper.Clamp((MouseManager.CurrentState.X - SliderHitbox.AbsolutePosition.X) / SliderHitbox.AbsoluteSize.X, 0f, 1f);
                var value = (int)Math.Round(MinWindowMs + ratio * (MaxWindowMs - MinWindowMs), MidpointRounding.AwayFromZero);
                SetValue(value, true);
            }

            private void OnMsTextTyped(string text)
            {
                if (!Editable || string.IsNullOrEmpty(text))
                    return;

                if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
                    return;

                var clamped = Math.Clamp(parsed, MinWindowMs, MaxWindowMs);
                SetValue(clamped, updateTextbox: parsed != clamped);
            }

            private void CommitMsText()
            {
                if (!Editable)
                    return;

                if (int.TryParse(MsTextbox.RawText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
                    SetValue(Math.Clamp(parsed, MinWindowMs, MaxWindowMs), updateTextbox: true);
                else
                    MsTextbox.RawText = CurrentValue.ToString(CultureInfo.InvariantCulture);
            }

            private void SetValue(int value, bool updateTextbox)
            {
                var clamped = Math.Clamp(value, MinWindowMs, MaxWindowMs);
                var changed = clamped != CurrentValue;
                CurrentValue = clamped;

                if (updateTextbox)
                    MsTextbox.RawText = CurrentValue.ToString(CultureInfo.InvariantCulture);

                UpdateVisuals();

                if (changed)
                    OnValueChanged?.Invoke(Judgement, CurrentValue);
            }

            private void UpdateVisuals()
            {
                var ratio = (float)(CurrentValue - MinWindowMs) / (MaxWindowMs - MinWindowMs);
                var fillWidth = SliderWidth * MathHelper.Clamp(ratio, 0f, 1f);

                FillSprite.Visible = fillWidth >= 1f;
                if (FillSprite.Visible)
                {
                    FillSprite.Width = fillWidth;
                    FillSprite.Image = RoundedRectTextureCache.Get(fillWidth, SliderHeight, JudgementWindowV2Dialog.CornerRadius);
                }

                FillSprite.Tint = Editable ? SliderFillColor : SliderDisabledFillColor;
                FillSprite.Alpha = Editable ? 1f : 0.7f;
                MsTextbox.InputText.Tint = Editable ? PrimaryTextColor : MutedTextColor;
                MsTextbox.InputText.Alpha = Editable ? 1f : 0.75f;
            }
        }

        private sealed class EditableTextboxTabControl : TextboxTabControl
        {
            internal EditableTextboxTabControl(List<Textbox> textboxes) : base(textboxes)
            {
            }

            public override bool IsInputAllowed() =>
                DialogManager.IsInputAllowed(this) &&
                JudgementWindowsDatabaseCache.Selected.Value is { IsDefault: false } &&
                Textboxes.Any(textbox => textbox.Focused);
        }

        private sealed class CenteredNumericTextbox : Textbox
        {
            private Action OnEnterPressed { get; }

            internal CenteredNumericTextbox(float width, float height, Action onEnterPressed)
                : base(new ScalableVector2(width, height), FontManager.GetWobbleFont(SkinV2FontWeightsConfig.SemiBold),
                    SkinV2FontSizesConfig.TextBase, string.Empty)
            {
                OnEnterPressed = onEnterPressed;
            }

            internal void ClearSelection()
            {
                Selected = false;
                SelectedPart = (0, 0);
                SelectedSprite.Alpha = 0;
                UpdateSelectedSprite();
            }

            protected override void HandleEnter()
            {
                if (!Focused)
                    return;

                if (TextInputManager.IsTextCompositionActive)
                    return;

                if (TextInputManager.ConsumeTextCompositionCommitPending())
                    return;

                if (ConsumeTextInputReceivedThisFrame())
                    return;

                if (KeyboardManager.IsUniqueKeyPress(Keys.Enter))
                    OnEnterPressed?.Invoke();
            }

            public override void Update(GameTime gameTime)
            {
                if (!Focused && (Selected || SelectedSprite.Visible))
                    ClearSelection();

                base.Update(gameTime);
            }

            protected override void CalculateContainerX()
            {
                base.CalculateContainerX();

                if (InputText != null && InputText.Width + 12 <= Width)
                    ContentContainer.X = (Width - InputText.Width) / 2f - InputText.X;
            }
        }
    }
}

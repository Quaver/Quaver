using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Quaver.Shared.Screens.V2.UI;
using Quaver.Shared.Skinning.V2;
using Wobble.Graphics;
using Wobble.Graphics.Animations;
using Wobble.Graphics.Shaders;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.Sprites.Text;
using Wobble.Graphics.UI.Dialogs;
using Wobble.Input;
using Wobble.Managers;

namespace Quaver.Shared.Screens.V2.Selection.UI.Filter
{
    /// <summary>
    ///     Lists Song Select's supported search operators, filter names and flags
    /// </summary>
    internal sealed class SelectionSearchHelpDialog : DialogScreen
    {
        private const float PanelWidth = 780;
        private const float PanelHeight = 592;
        private const float Padding = 15;
        private const float CornerRadius = 6;
        private const float OperatorHeight = 64;
        private const float SectionGap = 10;
        private const float TableGap = 5;

        private static readonly Color PanelColor = SkinV2Color.Parse("#273038FF");
        private static readonly Color RowColor = SkinV2Color.Parse("#181D25FF");
        private static readonly Color PrimaryTextColor = SkinV2Color.Parse("#FFFFFFFF");
        private static readonly Color SecondaryTextColor = SkinV2Color.Parse("#A3B2CDFF");

        private Sprite Panel { get; set; } = null!;
        private bool IsDownloadSearch { get; }
        private bool Closing { get; set; }

        private static IReadOnlyList<SearchHelpRow> Rows { get; } = new List<SearchHelpRow>
        {
            new("BPM:", "bpm | b", "number", "bpm>170 | b>170", 32),
            new("Difficulty:", "difficulty | d", "number", "difficulty>50.99 | d>50.99", 32),
            new("Game:", "game | g", "quaver | q, osu | o,\netterna | e, stepmania | s", "game=quaver | g=q", 48),
            new("Keys:", "keys | k", "4 or 7", "keys=4 | k=4", 32),
            new("Length:", "length | l", "number in seconds", "length>60 | l>60", 32),
            new("LNs:", "lns | ln", "number or percentage", "lns>452 | ln>50%", 32),
            new("NPS:", "nps | n", "number", "nps>9 | n>9", 32),
            new("Status:", "status | s", "ranked | r, unranked | u,\nnotsubmitted | n", "status=ranked | s=r", 48),
            new("Times\nPlayed:", "timesplayed | t", "number", "timesplayed>9999 |\nt>9999", 48)
        };

        private static IReadOnlyList<SearchHelpRow> DownloadRows { get; } = new List<SearchHelpRow>
        {
            new("BPM:", "b", "number", "b>170", 32),
            new("Difficulty:", "d", "number", "d<=10", 32),
            new("Game mode:", "k", "1–10, equals only", "k=4", 32),
            new("Map length:", "l", "number", "l>=90", 32),
            new("Long-note %:", "ln", "number", "ln<30", 32),
            new("Ranked status:", "s", "r, u, or c", "s=r | s=u | s=c", 32),
            new("Play count:", "pc", "whole number", "pc>=100", 32),
            new("Tag:", "t", "supported tag;\nmultiple allowed", "t=sv", 48)
        };

        internal SelectionSearchHelpDialog(bool isDownloadSearch = false) : base(0)
        {
            IsDownloadSearch = isDownloadSearch;
            FadeTo(0.85f, Easing.Linear, 150);
            CreateContent();
        }

        internal static void Show() => DialogManager.Show(new SelectionSearchHelpDialog());

        internal static void ShowDownloading() => DialogManager.Show(new SelectionSearchHelpDialog(true));

        public override void CreateContent()
        {
            if (Panel != null)
                return;

            Container.Size = Size;
            var panelHeight = IsDownloadSearch ? PanelHeight - 32 - TableGap : PanelHeight;
            Panel = new Sprite
            {
                Parent = Container,
                Alignment = Alignment.MidCenter,
                Size = new ScalableVector2(PanelWidth, panelHeight),
                Image = RoundedRectTextureCache.Get(PanelWidth, panelHeight, CornerRadius),
                Tint = PanelColor
            };

            AddText(Panel, "SEARCH FILTERS", Padding, 12, SkinV2FontSizesConfig.TextLg, PrimaryTextColor);
            var operatorsHeader = AddText(Panel, "Operators:", Padding, 51, SkinV2FontSizesConfig.TextLg, PrimaryTextColor);
            var operatorTop = operatorsHeader.Y + operatorsHeader.Height + SectionGap;

            if (IsDownloadSearch)
            {
                CreateOperatorCard(Padding, operatorTop, 240, ("=", "equal"));
                CreateOperatorCard(Padding + 245, operatorTop, 240, (">", "greater"), (">=", "greater than or equal"));
                CreateOperatorCard(Padding + 490, operatorTop, 260, ("<", "less"), ("<=", "less than or equal"));
            }
            else
            {
                CreateOperatorCard(Padding, operatorTop, 125, ("=", "equal"), ("!=", "not equal"));
                CreateOperatorCard(Padding + 130, operatorTop, 220, (">", "greater"), (">=", "greater than or equal"));
                CreateOperatorCard(Padding + 355, operatorTop, 194, ("<", "less"), ("<=", "less than or equal"));
                CreateOperatorCard(Padding + 554, operatorTop, 74, ("/", "or"), (",", "and"));
                CreateOperatorCard(Padding + 633, operatorTop, 117, (":", "contains"));
            }

            var filtersHeader = AddText(Panel, "Filters", 15, 163, SkinV2FontSizesConfig.TextLg, PrimaryTextColor);
            var flagsHeader = AddText(Panel, "Flags", 155, 163, SkinV2FontSizesConfig.TextLg, PrimaryTextColor);
            var argumentsHeader = AddText(Panel, "Arguments", 310, 163, SkinV2FontSizesConfig.TextLg, PrimaryTextColor);
            var exampleHeader = AddText(Panel, "Example", 535, 163, SkinV2FontSizesConfig.TextLg, PrimaryTextColor);

            var tableHeaderHeight = Math.Max(Math.Max(filtersHeader.Height, flagsHeader.Height), Math.Max(argumentsHeader.Height, exampleHeader.Height));
            var y = filtersHeader.Y + tableHeaderHeight + SectionGap;
            foreach (var row in IsDownloadSearch ? DownloadRows : Rows)
            {
                CreateFilterRow(row, y);
                y += row.Height + TableGap;
            }
        }

        public override void Update(GameTime gameTime)
        {
            Container.Size = Size;
            base.Update(gameTime);
        }

        public override void HandleInput(GameTime gameTime)
        {
            if (Closing)
                return;

            if (KeyboardManager.IsUniqueKeyPress(Keys.Escape) ||
                MouseManager.IsUniquePress(MouseButton.Left) && !Panel.IsHovered())
                Close();
        }

        private void Close()
        {
            if (Closing)
                return;

            Closing = true;
            DialogManager.Dismiss(this);
        }

        private void CreateOperatorCard(float x, float y, float width, params (string Symbol, string Description)[] entries)
        {
            var card = new Sprite
            {
                Parent = Panel,
                Position = new ScalableVector2(x, y),
                Size = new ScalableVector2(width, OperatorHeight),
                Image = RoundedRectTextureCache.Get(width, OperatorHeight, CornerRadius),
                Tint = RowColor
            };

            for (var i = 0; i < entries.Length; i++)
            {
                var rowHeight = OperatorHeight / entries.Length;
                var row = new Container
                {
                    Parent = card,
                    Position = new ScalableVector2(0, i * rowHeight),
                    Size = new ScalableVector2(width, rowHeight)
                };
                AddCenteredText(row, entries[i].Symbol, 10, SkinV2FontSizesConfig.TextSm, PrimaryTextColor);
                AddCenteredText(row, entries[i].Description, 42, SkinV2FontSizesConfig.TextSm, SecondaryTextColor);
            }
        }

        private void CreateFilterRow(SearchHelpRow row, float y)
        {
            var background = new Sprite
            {
                Parent = Panel,
                Position = new ScalableVector2(Padding, y),
                Size = new ScalableVector2(PanelWidth - Padding * 2, row.Height),
                Image = RoundedRectTextureCache.Get(PanelWidth - Padding * 2, row.Height, CornerRadius),
                Tint = RowColor
            };

            AddCenteredText(background, row.Filter, 10, SkinV2FontSizesConfig.TextBase, PrimaryTextColor);
            AddCenteredText(background, row.Flags, 140, SkinV2FontSizesConfig.TextBase, SecondaryTextColor);
            AddCenteredText(background, row.Arguments, 295, SkinV2FontSizesConfig.TextBase, SecondaryTextColor);
            AddCenteredText(background, row.Example, 520, SkinV2FontSizesConfig.TextBase, SecondaryTextColor);
        }

        private static SpriteTextPlus AddText(Drawable parent, string text, float x, float y, int fontSize, Color color) => 
            new(FontManager.GetWobbleFont(SkinV2FontWeightsConfig.Bold), text, fontSize)
        {
            Parent = parent,
            Position = new ScalableVector2(x, y),
            Tint = color,
            UsePreviousSpriteBatchOptions = true
        };

        private static SpriteTextPlus AddCenteredText(Drawable parent, string text, float x, int fontSize, Color color)
        {
            var label = AddText(parent, text, x, 0, fontSize, color);
            label.Alignment = Alignment.MidLeft;
            label.X = x;
            label.Y = 0;
            label.TextAlignment = TextAlignment.Left;
            return label;
        }

        private sealed record SearchHelpRow(string Filter, string Flags, string Arguments, string Example, float Height);

    }
}

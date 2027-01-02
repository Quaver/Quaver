using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Quaver.Shared.Config;
using Quaver.Shared.Graphics.Form.Dropdowns;
using Quaver.Shared.Graphics.Form.Dropdowns.Custom;
using Quaver.Shared.Helpers;
using Quaver.Shared.Screens.Selection;
using Quaver.Shared.Skinning;
using Wobble.Bindables;
using Wobble.Graphics;

namespace Quaver.Shared.Screens.Selection.UI.Leaderboard.Components
{
    public class LeaderboardTypeDropdown : LabelledDropdown
    {
        public LeaderboardTypeDropdown() : base(SelectionLocalization.Get("Ranking:"), 20, new Dropdown(GetDropdownItems(),
            new ScalableVector2(125, 30), 18, SkinManager.Skin?.SongSelect?.LeaderboardDropdownColor ?? ColorHelper.HexToColor($"#10C8F6"),
            GetSelectedIndex()))
        {
            Label.Tint = SkinManager.Skin!.SongSelect?.LeaderboardRankingTitleColor ?? Color.White;

            Dropdown.ItemSelected += OnItemSelected;
            ConfigManager.LeaderboardSection.ValueChanged += OnLeaderboardSectionChanged;
        }

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        public override void Destroy()
        {
            // ReSharper disable once DelegateSubtraction
            ConfigManager.LeaderboardSection.ValueChanged -= OnLeaderboardSectionChanged;
            base.Destroy();
        }

        /// <summary>
        /// </summary>
        /// <returns></returns>
        private static List<string> GetDropdownItems() => Enum.GetNames(typeof(LeaderboardType)).Select(SelectionLocalization.Get).ToList();

        /// <summary>
        ///     Retrieves the index of the selected value
        /// </summary>
        /// <returns></returns>
        private static int GetSelectedIndex() => ConfigManager.LeaderboardSection != null ? (int) ConfigManager.LeaderboardSection.Value : (int) LeaderboardType.Global;

        /// <summary>
        ///     Called when a dropdown item has been selected
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void OnItemSelected(object? sender, DropdownClickedEventArgs e)
        {
            if (ConfigManager.LeaderboardSection == null)
                return;

            ConfigManager.LeaderboardSection.Value = (LeaderboardType) e.Index;
        }

        /// <summary>
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void OnLeaderboardSectionChanged(object? sender, BindableValueChangedEventArgs<LeaderboardType> e)
        {
            Dropdown.SelectedIndex = (int) e.Value;
            Dropdown.SelectedText.Text = Dropdown.Options[(int) e.Value];
        }
    }
}

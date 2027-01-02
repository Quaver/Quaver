using System;
using Microsoft.Xna.Framework;
using Quaver.API.Helpers;
using Quaver.Shared.Database.Maps;
using Quaver.Shared.Helpers;
using Quaver.Shared.Modifiers;
using Wobble.Bindables;

namespace Quaver.Shared.Screens.Selection.UI.FilterPanel.MapInformation.Metadata
{
    public class FilterMetadataBpm : TextKeyValue
    {
        public Bindable<Map> Map { get; }

        public FilterMetadataBpm(Bindable<Map>? map = null) : base("BPM:", "000", 16, ColorHelper.HexToColor($"#ffe76b"))
        {
            Map = map ?? MapManager.Selected;

            if (Map.Value != null)
                Value.Text = $"{GetBpm()}";

            ModManager.ModsChanged += OnModsChanged;
            Map.ValueChanged += OnMapChanged;
        }

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        public override void Destroy()
        {
            // ReSharper disable once DelegateSubtraction
            Map.ValueChanged -= OnMapChanged;
            ModManager.ModsChanged -= OnModsChanged;

            base.Destroy();
        }

        private void OnMapChanged(object? sender, BindableValueChangedEventArgs<Map> e) => ScheduleUpdate(SetText);

        private void OnModsChanged(object? sender, ModsChangedEventArgs e) => ScheduleUpdate(SetText);

        private int GetBpm()
        {
            if (Map.Value == null)
                return 0;

            return (int) Math.Round(Map.Value.Bpm * ModHelper.GetRateFromMods(ModManager.Mods),
                MidpointRounding.AwayFromZero);
        }

        private void SetText() => Value.Text = GetBpm().ToString();
    }
}

using System.Collections.Generic;
using System.Linq;
using MonoGame.Extended;
using Quaver.Shared.Config;
using Quaver.Shared.Graphics;
using Quaver.Shared.Graphics.Form.Dropdowns;
using Wobble;
using Wobble.Bindables;
using Wobble.Graphics;
using Wobble.Timing;

namespace Quaver.Shared.Screens.Options.Items.Custom
{
    public class OptionsItemFrameLimiter : OptionsItemDropdown
    {
        private FrameSyncManager? FrameSync { get; }

        public OptionsItemFrameLimiter(RectangleF containerRect, string name) : base(containerRect, name,
            new Dropdown(GetOptions(), new ScalableVector2(300, 35), 20, Colors.MainAccent, GetSelectedIndex(), 240))
        {
            FrameSync = GameBase.Game?.FrameSync;

            Dropdown.ItemSelected += (sender, args) =>
            {
                if (ConfigManager.FpsLimiterType == null)
                    return;

                var availableTypes = QuaverGame.GetAvailableFpsLimitTypes();
                if (args.Index < 0 || args.Index >= availableTypes.Count)
                    return;

                ConfigManager.FpsLimiterType.Value = availableTypes[args.Index];
            };

            if (FrameSync != null)
                FrameSync.DisplayChanged += OnDisplayChanged;

            if (ConfigManager.FpsLimiterType != null)
                ConfigManager.FpsLimiterType.ValueChanged += OnFpsLimiterTypeChanged;
        }

        /// <inheritdoc />
        public override void Destroy()
        {
            if (FrameSync != null)
                FrameSync.DisplayChanged -= OnDisplayChanged;

            if (ConfigManager.FpsLimiterType != null)
                ConfigManager.FpsLimiterType.ValueChanged -= OnFpsLimiterTypeChanged;

            base.Destroy();
        }

        private void OnDisplayChanged(object? sender, DisplayModeInfo info)
        {
            var updatedOptions = GetOptions();
            if (updatedOptions.SequenceEqual(Dropdown.Options))
                return;

            Dropdown.SetOptions(updatedOptions, GetSelectedIndex());
        }

        private void OnFpsLimiterTypeChanged(object? sender, BindableValueChangedEventArgs<FpsLimitType> e)
        {
            var index = GetSelectedIndex();
            if (index >= 0 && index < Dropdown.Items.Count && Dropdown.SelectedIndex != index)
                Dropdown.SelectItem(Dropdown.Items[index], false);
        }

        /// <summary>
        /// </summary>
        /// <returns></returns>
        private static List<string> GetOptions() =>
            QuaverGame.GetAvailableFpsLimitTypes()
                .Select(GetOptionLabel)
                .ToList();

        /// <summary>
        /// </summary>
        /// <param name="limitType"></param>
        /// <returns></returns>
        private static string GetOptionLabel(FpsLimitType limitType) =>
            limitType == FpsLimitType.Vrr
                ? QuaverGame.GetVrrLabel(GameBase.Game?.FrameSync)
                : limitType.ToString();

        /// <summary>
        /// </summary>
        /// <returns></returns>
        private static int GetSelectedIndex()
        {
            if (ConfigManager.FpsLimiterType == null)
                return 0;

            var index = QuaverGame.GetAvailableFpsLimitTypes().IndexOf(ConfigManager.FpsLimiterType.Value);
            return index == -1 ? 0 : index;
        }
    }
}

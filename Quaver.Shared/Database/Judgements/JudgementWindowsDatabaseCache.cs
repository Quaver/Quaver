using System;
using System.Collections.Generic;
using System.Linq;
using Quaver.API.Enums;
using Quaver.API.Maps.Processors.Scoring;
using Quaver.Shared.Config;
using SQLite;
using Wobble.Bindables;
using Wobble.Logging;

namespace Quaver.Shared.Database.Judgements
{
    [Table("JudgementWindowBadges")]
    public class JudgementWindowBadge
    {
        [PrimaryKey]
        public int JudgementWindowId { get; set; }

        public string Badge { get; set; } = string.Empty;
    }

    public static class JudgementWindowsDatabaseCache
    {
        public const int MaxBadgeLength = 4;

        /// <summary>
        ///     The list of preset judgement windows
        /// </summary>
        public static List<JudgementWindows> Presets { get; private set; } = new List<JudgementWindows>();

        /// <summary>
        ///     The currently selected judgement windows
        /// </summary>
        public static Bindable<JudgementWindows> Selected { get; private set; } = null!;

        /// <summary>
        ///     Standard judgement windows
        /// </summary>
        public static JudgementWindows Standard { get; private set; } = null!;

        /// <summary>
        ///     Synchronizes access to <see cref="CustomBadges"/> across UI and background persistence threads.
        /// </summary>
        private static readonly object CustomBadgesLock = new object();

        /// <summary>
        ///     Stored short badge labels for custom presets, keyed by <see cref="JudgementWindows.Id"/>.
        /// </summary>
        private static Dictionary<int, string> CustomBadges { get; } = new Dictionary<int, string>();

        /// <summary>
        ///     Fired when presets are created, renamed, deleted, or their badge changes.
        /// </summary>
        public static event EventHandler? PresetsChanged;

        /// <summary>
        ///     Loads the database of presets & adds Quaver defaults
        /// </summary>
        public static void Load()
        {
            CreateTable();
            InitializeDefaultPresetWindows();

            Presets = Presets.Concat(FetchAllWindows()).ToList();
            LoadCustomBadges();

            Selected = new Bindable<JudgementWindows>(Standard)
            {
                Value = Standard
            };

            // Find value from config
            foreach (var window in Presets)
            {
                if (ConfigManager.JudgementWindows.Value != window.Name)
                    continue;

                Selected.Value = window;
                break;
            }

            Selected.ValueChanged += (sender, args) => ConfigManager.JudgementWindows.Value = args.Value.Name;
        }

        /// <summary>
        ///     Creates the `JudgementWindows` database table.
        /// </summary>
        private static void CreateTable()
        {
            try
            {
                DatabaseManager.Connection.CreateTable<JudgementWindows>();
                DatabaseManager.Connection.CreateTable<JudgementWindowBadge>();
                Logger.Important($"JudgementWindows table has been created", LogType.Runtime);
            }
            catch (Exception e)
            {
                Logger.Error(e, LogType.Runtime);
                throw;
            }
        }

        private static void LoadCustomBadges()
        {
            try
            {
                lock (CustomBadgesLock)
                {
                    CustomBadges.Clear();
                    foreach (var entry in DatabaseManager.Connection.Table<JudgementWindowBadge>())
                        CustomBadges[entry.JudgementWindowId] = NormalizeBadge(entry.Badge);
                }
            }
            catch (Exception e)
            {
                Logger.Error(e, LogType.Runtime);
            }
        }

        public static string NormalizeBadge(string badge)
        {
            var normalized = (badge ?? string.Empty).Trim();
            if (normalized.Length > MaxBadgeLength)
                normalized = normalized.Substring(0, MaxBadgeLength);
            return normalized;
        }

        /// <summary>
        ///     Returns the editable badge text for a preset (built-in label for defaults, stored value or empty for custom).
        /// </summary>
        public static string GetRawBadge(JudgementWindows windows)
        {
            if (windows == null)
                return string.Empty;

            if (windows.IsDefault)
                return GetBuiltInBadge(windows.Name);

            lock (CustomBadgesLock)
                return CustomBadges.TryGetValue(windows.Id, out var badge) ? badge : string.Empty;
        }

        /// <summary>
        ///     Returns the badge label to display on the pill (falls back to "CUST" for untagged custom presets).
        /// </summary>
        public static string GetBadge(JudgementWindows windows)
        {
            var raw = GetRawBadge(windows);
            if (!string.IsNullOrWhiteSpace(raw))
                return raw;

            return "CUST";
        }

        public static string GetBuiltInBadge(string name) => name?.TrimEnd('*') switch
        {
            "Peaceful" => "PEAC",
            "Lenient" => "LEN",
            "Chill" => "CHILL",
            "Standard" => "STD*",
            "Strict" => "STR",
            "Tough" => "TOU",
            "Extreme" => "EXT",
            "Impossible" => "IMP",
            _ => "CUST"
        };

        public static bool IsNameTaken(string name, JudgementWindows? exclude = null)
        {
            var candidate = (name ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(candidate))
                return false;

            foreach (var preset in Presets)
            {
                if (ReferenceEquals(preset, exclude))
                    continue;

                if (string.Equals((preset.Name ?? string.Empty).Trim(), candidate, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        public static void SetBadge(JudgementWindows windows, string badge, bool persist = true)
        {
            if (windows == null || windows.IsDefault || windows.Id <= 0)
                return;

            var normalized = NormalizeBadge(badge);
            lock (CustomBadgesLock)
                CustomBadges[windows.Id] = normalized;

            if (persist)
                SaveBadge(windows.Id, normalized);

            NotifyPresetsChanged();
        }

        private static void SaveBadge(int windowId, string badge)
        {
            try
            {
                DatabaseManager.Connection.InsertOrReplace(new JudgementWindowBadge
                {
                    JudgementWindowId = windowId,
                    Badge = badge
                });
            }
            catch (Exception e)
            {
                Logger.Error(e, LogType.Runtime);
            }
        }

        public static void NotifyPresetsChanged() => PresetsChanged?.Invoke(null, EventArgs.Empty);

        /// <summary>
        ///     Sets a few defaults the players to use
        /// </summary>
        private static void InitializeDefaultPresetWindows()
        {
            Standard = CreatePresetWindows("Standard*", 0);

            Presets.Add(CreatePresetWindows("Peaceful", -3));
            Presets.Add(CreatePresetWindows("Lenient", -2));
            Presets.Add(CreatePresetWindows("Chill", -1));
            Presets.Add(Standard);
            Presets.Add(CreatePresetWindows("Strict", 1));
            Presets.Add(CreatePresetWindows("Tough", 2));
            Presets.Add(CreatePresetWindows("Extreme", 3));
            Presets.Add(CreatePresetWindows("Impossible", 8));
        }

        /// <summary>
        /// </summary>
        private static List<JudgementWindows> FetchAllWindows()
        {
            var windows = DatabaseManager.Connection.Table<JudgementWindows>().ToList();
            foreach (var w in windows)
                w.LNMissJudgement ??= Judgement.Good;
            return windows;
        }

        /// <summary>
        /// </summary>
        /// <param name="name"></param>
        /// <returns></returns>
        private static JudgementWindows CreatePresetWindows(string name, int n)
        {
            var windows = new JudgementWindows
            {
                Name = name,
                IsDefault = true,
            };

            const float constant = 1.1f;

            windows.Marvelous /= (float)Math.Pow(constant, n);
            windows.Perfect /= (float)Math.Pow(constant, n);
            windows.Great /= (float)Math.Pow(constant, n);
            windows.Good /= (float)Math.Pow(constant, n);
            // Only scale the miss timing on easier windows because scaling the bad timings
            // on harder windows enables for less penalty than what easier window players would recieve.
            if (n < 0)
            {
                windows.Okay /= (float)Math.Pow(constant, n);
                windows.Miss /= (float)Math.Pow(constant, n);
            }

            windows.Marvelous = (int)windows.Marvelous;
            windows.Perfect = (int)windows.Perfect;
            windows.Great = (int)windows.Great;
            windows.Good = (int)windows.Good;
            windows.Okay = (int)windows.Okay;
            windows.Miss = (int)windows.Miss;

            Logger.Important($"Created preset judgement windows `{windows.Name}` " +
                             $"- Marv: {windows.Marvelous} | Perf: {windows.Perfect} | " +
                             $"Great: {windows.Great} | Good: {windows.Good} | " +
                             $"Okay: {windows.Okay} | Miss: {windows.Miss}", LogType.Runtime);

            return windows;
        }

        /// <summary>
        /// </summary>
        public static int Insert(JudgementWindows windows)
        {
            try
            {
                return DatabaseManager.Connection.Insert(windows);
            }
            catch (Exception e)
            {
                Logger.Error(e, LogType.Runtime);
                return -1;
            }
        }

        /// <summary>
        /// </summary>
        public static void Update(JudgementWindows windows)
        {
            try
            {
                DatabaseManager.Connection.Update(windows);
            }
            catch (Exception e)
            {
                Logger.Error(e, LogType.Runtime);
            }
        }

        /// <summary>
        /// </summary>
        /// <param name="windows"></param>
        public static void Delete(JudgementWindows windows) => TryDelete(windows);

        /// <summary>
        ///     Deletes a custom judgement window preset from the database and removes any stored badge.
        ///     Returns true only if the preset row was deleted.
        /// </summary>
        public static bool TryDelete(JudgementWindows windows)
        {
            if (windows == null)
                return false;

            try
            {
                if (DatabaseManager.Connection.Delete(windows) <= 0)
                    return false;
            }
            catch (Exception e)
            {
                Logger.Error(e, LogType.Runtime);
                return false;
            }

            try
            {
                DatabaseManager.Connection.Delete<JudgementWindowBadge>(windows.Id);
            }
            catch (Exception e)
            {
                Logger.Error(e, LogType.Runtime);
            }

            lock (CustomBadgesLock)
                CustomBadges.Remove(windows.Id);

            return true;
        }

        /// <summary>
        /// </summary>
        public static void UpdateAll()
        {
            foreach (var preset in Presets.ToList())
            {
                if (preset.IsDefault)
                    continue;

                Update(preset);

                string? badge = null;
                var hasBadge = false;
                lock (CustomBadgesLock)
                    hasBadge = CustomBadges.TryGetValue(preset.Id, out badge);

                if (hasBadge)
                    SaveBadge(preset.Id, badge!);
            }
        }
    }
}

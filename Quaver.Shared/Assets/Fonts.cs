/*
 * This Source Code Form is subject to the terms of the Mozilla Public
 * License, v. 2.0. If a copy of the MPL was not distributed with this
 * file, You can obtain one at http://mozilla.org/MPL/2.0/.
 * Copyright (c) Swan & The Quaver Team <support@quavergame.com>.
 */

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Quaver.Shared.Config;
using Quaver.Shared.Localization;
using Wobble;
using Wobble.Graphics.Sprites.Text;
using Wobble.Graphics.UI.Tooltips;
using Wobble.Logging;
using Wobble.Managers;

namespace Quaver.Shared.Assets
{
    public static class Fonts
    {
        private const int NotoCjkWeight = FontWeight.Medium;
        private const int InterImplicitFontSizeReduction = 0;
        private const int InterDefaultSize = 20;
        private const long MaxCustomFontFileSizeBytes = 50L * 1024 * 1024;
        private const string Folder = "Quaver.Resources/Fonts";
        private const string CustomFontsReadmeFileName = "README.txt";
        private const string CustomImGuiFontFileName = "imgui-custom.ttf";
        private const string CustomFontsReadmeText =
@"Quaver Custom UI Fonts (Experimental)
=====================================

HOW TO USE
----------
1. Drop a font file (.ttf, .otf, or .ttc) into this folder.
2. Restart Quaver for changes to take effect.
3. To revert to the default font (Inter), remove your font files and restart.

VARIABLE VS. STATIC FONTS
-------------------------
- Recommended: Drop a single variable .ttf font (for example, from Google Fonts).
  Quaver will automatically adjust font weights (Medium, SemiBold, Bold, etc.).
- Static font packs: You can also drop separate files named by weight, e.g.:
    MyFont-Medium.ttf, MyFont-SemiBold.ttf, MyFont-Bold.ttf
    (or simply medium.ttf, semibold.ttf, bold.ttf)
  Italic/oblique files are ignored automatically when upright files are present,
  and any missing weights fall back to the nearest provided weight.
- A single static font file also works, but all UI weights will look the same.

THINGS TO KEEP IN MIND
----------------------
- Layout: Quaver's UI is sized around Inter. Wide, tall, or decorative fonts
  may clip, wrap unexpectedly, or overflow buttons and panels.
- Numbers: Fonts without tabular (monospaced) digits may cause live numbers
  (timers, scores, accuracy, BPM) to jitter slightly.
";
        private const string ChatEmotes = "ChatEmotes";
        private const string Emoji = "Emoji";
        private const string Cjk = "CJK";
        private const string Inter = "Inter";

        private static readonly HashSet<string> SupportedCustomFontExtensions =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".ttf", ".otf", ".ttc" };

        private static readonly (string Suffix, int Weight, int Priority)[] WeightSuffixes =
        {
            ("extrabold", FontWeight.ExtraBold, 2),
            ("extra-bold", FontWeight.ExtraBold, 2),
            ("extra_bold", FontWeight.ExtraBold, 2),
            ("ultrabold", FontWeight.ExtraBold, 1),
            ("ultra-bold", FontWeight.ExtraBold, 1),
            ("ultra_bold", FontWeight.ExtraBold, 1),
            ("heavy", FontWeight.ExtraBold, 2),
            ("semibold", FontWeight.SemiBold, 2),
            ("semi-bold", FontWeight.SemiBold, 2),
            ("semi_bold", FontWeight.SemiBold, 2),
            ("demibold", FontWeight.SemiBold, 1),
            ("demi-bold", FontWeight.SemiBold, 1),
            ("demi_bold", FontWeight.SemiBold, 1),
            ("extralight", FontWeight.Light, 1),
            ("extra-light", FontWeight.Light, 1),
            ("extra_light", FontWeight.Light, 1),
            ("ultralight", FontWeight.Light, 1),
            ("ultra-light", FontWeight.Light, 1),
            ("ultra_light", FontWeight.Light, 1),
            ("thin", FontWeight.Light, 1),
            ("light", FontWeight.Light, 2),
            ("regular", FontWeight.Regular, 2),
            ("normal", FontWeight.Regular, 1),
            ("book", FontWeight.Regular, 1),
            ("medium", FontWeight.Medium, 2),
            ("bold", FontWeight.Bold, 2),
            ("extrablack", FontWeight.Black, 1),
            ("extra-black", FontWeight.Black, 1),
            ("extra_black", FontWeight.Black, 1),
            ("black", FontWeight.Black, 2)
        };

        private static Dictionary<int, byte[]> CustomFontsByWeight { get; set; } = new Dictionary<int, byte[]>();

        internal static bool HasCustomFont => CustomFontsByWeight.Count > 0;

        internal static string? CustomImGuiFontPath { get; private set; }

        #region NEW_FONTS

        public static string InterRegular { get; } = "Inter-Regular";
        public static string InterMedium { get; } = "Inter-Medium";
        public static string InterSemiBold { get; } = "Inter-Semibold";
        public static string InterBold { get; } = "Inter-Bold";
        public static string InterLight { get; } = "Inter-Light";
        public static string InterHeavy { get; } = "Inter-Heavy";
        public static string InterBlack { get; } = "Inter-Black";

        #endregion

        private static readonly (string Name, int Weight)[] UiFonts =
        {
            (InterRegular, FontWeight.Regular),
            (InterMedium, FontWeight.Medium),
            (InterSemiBold, FontWeight.SemiBold),
            (InterBold, FontWeight.Bold),
            (InterLight, FontWeight.Light),
            (InterHeavy, FontWeight.ExtraBold),
            (InterBlack, FontWeight.Black)
        };

        /// <summary>
        /// </summary>
        public static void LoadWobbleFonts()
        {
            var cultureName = ConfigManager.Language?.Value ?? QuaverLocalization.DefaultCultureName;
            var interFont = GameBase.Game.Resources.Get($"{Folder}/Inter/{Inter}.ttf");
            var baseFallbacks = CreateBaseFallbacks(cultureName);

            EnsureCustomFontsDirectory();

            if (CustomFontsByWeight.Count == 0 && !FontManager.WobbleFonts.ContainsKey(InterRegular))
                CustomFontsByWeight = LoadCustomFonts(ConfigManager.CustomFontsDirectory);

            foreach (var (name, weight) in UiFonts)
            {
                if (FontManager.WobbleFonts.ContainsKey(name))
                    continue;

                FontManager.CacheWobbleFont(name, CreateFontStore(weight, interFont, baseFallbacks));
            }

            TooltipManager.Theme.Fonts = new Dictionary<int, WobbleFontStore>
            {
                { FontWeight.Regular, FontManager.GetWobbleFont(InterRegular) },
                { FontWeight.Light, FontManager.GetWobbleFont(InterLight) },
                { FontWeight.Medium, FontManager.GetWobbleFont(InterMedium) },
                { FontWeight.SemiBold, FontManager.GetWobbleFont(InterSemiBold) },
                { FontWeight.Bold, FontManager.GetWobbleFont(InterBold) },
                { FontWeight.ExtraBold, FontManager.GetWobbleFont(InterHeavy) },
                { FontWeight.Black, FontManager.GetWobbleFont(InterBlack) }
            };
            TooltipManager.Theme.TextWeight = FontWeight.Medium;

            var dir = Path.Join(WobbleGame.WorkingDirectory, "Fonts");
            Directory.CreateDirectory(dir);

            // Copy over managed fonts used by ImGui / editor
            File.WriteAllBytes(Path.Join(dir, "inter.ttf"), interFont);
            File.WriteAllBytes(Path.Join(dir, "noto-sans-cjk.ttc"),
                GameBase.Game.Resources.Get($@"{Folder}/NotoCJK/NotoSansCJK-VF.ttf.ttc"));
            File.WriteAllBytes(Path.Join(dir, "lato-black.ttf"), interFont);

            UpdateCustomImGuiFont(dir);
        }

        private static void UpdateCustomImGuiFont(string dir)
        {
            var customImGuiPath = Path.Join(dir, CustomImGuiFontFileName);
            CustomImGuiFontPath = null;

            byte[]? customFont = null;
            if (CustomFontsByWeight.TryGetValue(FontWeight.Regular, out var regular))
                customFont = regular;
            else if (CustomFontsByWeight.TryGetValue(FontWeight.Medium, out var medium))
                customFont = medium;

            if (customFont == null)
            {
                try
                {
                    if (File.Exists(customImGuiPath))
                        File.Delete(customImGuiPath);
                }
                catch (Exception e)
                {
                    Logger.Warning($"Failed to remove stale custom ImGui font '{customImGuiPath}': {e.Message}",
                        LogType.Runtime);
                }

                return;
            }

            try
            {
                File.WriteAllBytes(customImGuiPath, customFont);
                CustomImGuiFontPath = customImGuiPath;
            }
            catch (Exception e)
            {
                Logger.Warning($"Failed to write custom ImGui font '{customImGuiPath}', falling back to Inter: {e.Message}",
                    LogType.Runtime);
            }
        }

        public static void ReloadCjkFontFace(string cultureName)
        {
            var interFont = GameBase.Game.Resources.Get($"{Folder}/Inter/{Inter}.ttf");
            var baseFallbacks = CreateBaseFallbacks(cultureName);

            foreach (var (name, weight) in UiFonts)
                ReloadUiFont(name, weight, interFont, baseFallbacks);
        }

        private static WobbleFontStore CreateFontStore(int weight, byte[] interFont,
            Dictionary<string, WobbleFontFace> baseFallbacks)
        {
            var (primary, fallbacks) = BuildFontConfiguration(weight, interFont, baseFallbacks);

            try
            {
                return new WobbleFontStore(InterDefaultSize, primary, InterImplicitFontSizeReduction, fallbacks);
            }
            catch (Exception e)
            {
                Logger.Warning($"Failed to create custom font store for weight {weight}, falling back to Inter: {e.Message}",
                    LogType.Runtime);

                return new WobbleFontStore(InterDefaultSize,
                    new WobbleFontFace(interFont, weight: weight, enableTabularNumbers: true),
                    InterImplicitFontSizeReduction,
                    new Dictionary<string, WobbleFontFace>(baseFallbacks));
            }
        }

        private static void ReloadUiFont(string name, int weight, byte[] interFont,
            Dictionary<string, WobbleFontFace> baseFallbacks)
        {
            if (!FontManager.WobbleFonts.TryGetValue(name, out var font))
                return;

            var (primary, fallbacks) = BuildFontConfiguration(weight, interFont, baseFallbacks);

            try
            {
                font.Reload(primary, InterImplicitFontSizeReduction, fallbacks);
            }
            catch (Exception e)
            {
                Logger.Warning($"Failed to reload custom font '{name}', falling back to Inter: {e.Message}",
                    LogType.Runtime);

                font.Reload(new WobbleFontFace(interFont, weight: weight, enableTabularNumbers: true),
                    InterImplicitFontSizeReduction,
                    new Dictionary<string, WobbleFontFace>(baseFallbacks));
            }
        }

        private static (WobbleFontFace Primary, Dictionary<string, WobbleFontFace> Fallbacks) BuildFontConfiguration(
            int weight, byte[] interFont, Dictionary<string, WobbleFontFace> baseFallbacks)
        {
            var interFace = new WobbleFontFace(interFont, weight: weight, enableTabularNumbers: true);

            if (!CustomFontsByWeight.TryGetValue(weight, out var customFont))
                return (interFace, new Dictionary<string, WobbleFontFace>(baseFallbacks));

            var fallbacks = new Dictionary<string, WobbleFontFace>
            {
                { Inter, interFace }
            };

            foreach (var fallback in baseFallbacks)
                fallbacks[fallback.Key] = fallback.Value;

            return (new WobbleFontFace(customFont, weight: weight, enableTabularNumbers: true), fallbacks);
        }

        private static Dictionary<string, WobbleFontFace> CreateBaseFallbacks(string cultureName)
        {
            var chatEmoteFont = GameBase.Game.Resources.Get($@"{Folder}/ChatEmotes/QuaverChatEmotes.ttf");
            var emojiFont = GameBase.Game.Resources.Get($@"{Folder}/NotoColorEmoji/NotoColorEmoji.ttf");
            var notoCjkFont = new WobbleFontFace(
                GameBase.Game.Resources.Get($@"{Folder}/NotoCJK/NotoSansCJK-VF.ttf.ttc"),
                index: QuaverLocalization.GetNotoCjkFaceIndex(cultureName),
                weight: NotoCjkWeight);

            return new Dictionary<string, WobbleFontFace>
            {
                { ChatEmotes, new WobbleFontFace(chatEmoteFont) },
                { Emoji, new WobbleFontFace(emojiFont) },
                { Cjk, notoCjkFont }
            };
        }

        private static void EnsureCustomFontsDirectory()
        {
            try
            {
                Directory.CreateDirectory(ConfigManager.CustomFontsDirectory);

                var readmePath = Path.Join(ConfigManager.CustomFontsDirectory, CustomFontsReadmeFileName);
                if (!File.Exists(readmePath))
                    File.WriteAllText(readmePath, CustomFontsReadmeText);
            }
            catch (Exception e)
            {
                Logger.Warning($"Unable to prepare CustomFonts directory '{ConfigManager.CustomFontsDirectory}': {e.Message}",
                    LogType.Runtime);
            }
        }

        internal static Dictionary<int, byte[]> LoadCustomFonts(string directory)
        {
            var resolved = new Dictionary<int, byte[]>();

            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
                return resolved;

            string[] candidateFiles;

            try
            {
                candidateFiles = Directory.EnumerateFiles(directory)
                    .Where(path =>
                    {
                        var fileName = Path.GetFileName(path);
                        return !string.IsNullOrEmpty(fileName)
                               && !fileName.StartsWith(".", StringComparison.Ordinal)
                               && SupportedCustomFontExtensions.Contains(Path.GetExtension(path));
                    })
                    .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
                    .ToArray();
            }
            catch (Exception e)
            {
                Logger.Warning($"Failed to scan CustomFonts directory '{directory}': {e.Message}", LogType.Runtime);
                return resolved;
            }

            if (candidateFiles.Length == 0)
                return resolved;

            var nonItalicFiles = candidateFiles.Where(path => !IsItalicFileName(path)).ToArray();
            var filesToConsider = nonItalicFiles.Length > 0 ? nonItalicFiles : candidateFiles;

            var validatedByPath = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);

            foreach (var path in filesToConsider)
            {
                var bytes = TryLoadValidatedFontBytes(path);
                if (bytes != null)
                    validatedByPath[path] = bytes;
            }

            if (validatedByPath.Count == 0)
                return resolved;

            var matchedByWeight = new Dictionary<int, (string Path, byte[] Bytes, int Priority)>();
            var unmatchedFiles = new List<(string Path, byte[] Bytes)>();

            foreach (var pair in validatedByPath)
            {
                if (TryParseWeightFromFileName(pair.Key, out var weight, out var priority))
                {
                    if (!matchedByWeight.TryGetValue(weight, out var existing) || priority > existing.Priority)
                        matchedByWeight[weight] = (pair.Key, pair.Value, priority);
                }
                else
                {
                    unmatchedFiles.Add((pair.Key, pair.Value));
                }
            }

            (string Path, byte[] Bytes)? defaultFont = null;

            if (unmatchedFiles.Count > 0)
            {
                defaultFont = unmatchedFiles.FirstOrDefault(x =>
                    string.Equals(Path.GetFileNameWithoutExtension(x.Path), "font", StringComparison.OrdinalIgnoreCase));

                if (defaultFont.Value.Bytes == null)
                    defaultFont = unmatchedFiles[0];
            }

            var resolvedFileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var (_, weight) in UiFonts)
            {
                if (matchedByWeight.TryGetValue(weight, out var exact))
                {
                    resolved[weight] = exact.Bytes;
                    resolvedFileNames.Add(Path.GetFileName(exact.Path));
                    continue;
                }

                if (defaultFont.HasValue)
                {
                    resolved[weight] = defaultFont.Value.Bytes;
                    resolvedFileNames.Add(Path.GetFileName(defaultFont.Value.Path));
                    continue;
                }

                if (matchedByWeight.Count > 0)
                {
                    var nearest = matchedByWeight
                        .OrderBy(kvp => Math.Abs(kvp.Key - weight))
                        .ThenBy(kvp => kvp.Key)
                        .First();

                    resolved[weight] = nearest.Value.Bytes;
                    resolvedFileNames.Add(Path.GetFileName(nearest.Value.Path));
                }
            }

            if (resolved.Count > 0)
            {
                Logger.Important(
                    $"Loaded custom UI font(s) from '{directory}': {string.Join(", ", resolvedFileNames.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))}",
                    LogType.Runtime);
            }

            return resolved;
        }

        private static byte[]? TryLoadValidatedFontBytes(string path)
        {
            var fileName = Path.GetFileName(path);

            try
            {
                var info = new FileInfo(path);

                if (info.Length <= 0)
                {
                    Logger.Warning($"Skipping empty custom font file '{fileName}'.", LogType.Runtime);
                    return null;
                }

                if (info.Length > MaxCustomFontFileSizeBytes)
                {
                    Logger.Warning(
                        $"Skipping custom font file '{fileName}' because it exceeds the {MaxCustomFontFileSizeBytes / (1024 * 1024)} MB limit.",
                        LogType.Runtime);
                    return null;
                }

                var bytes = File.ReadAllBytes(path);

                using var probe = new WobbleFontStore(InterDefaultSize,
                    new WobbleFontFace(bytes, weight: FontWeight.Regular, enableTabularNumbers: true),
                    InterImplicitFontSizeReduction);

                // Exercise FreeType glyph loading and sizing early so corrupt or unsupported bitmap-only fonts fail safely here.
                probe.Store.TextBounds("H0a", Vector2.Zero);
                return bytes;
            }
            catch (Exception e)
            {
                Logger.Warning($"Failed to load custom font '{fileName}', skipping: {e.Message}", LogType.Runtime);
                return null;
            }
        }

        private static bool IsItalicFileName(string path)
        {
            var stem = Path.GetFileNameWithoutExtension(path);
            return stem.Contains("italic", StringComparison.OrdinalIgnoreCase)
                   || stem.Contains("oblique", StringComparison.OrdinalIgnoreCase);
        }

        private static bool TryParseWeightFromFileName(string path, out int weight, out int priority)
        {
            var stem = Path.GetFileNameWithoutExtension(path).Trim();

            foreach (var entry in WeightSuffixes)
            {
                if (!stem.EndsWith(entry.Suffix, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (stem.Length == entry.Suffix.Length)
                {
                    weight = entry.Weight;
                    priority = entry.Priority;
                    return true;
                }

                var boundaryChar = stem[stem.Length - entry.Suffix.Length - 1];
                if (boundaryChar == '-' || boundaryChar == '_' || boundaryChar == ' ')
                {
                    weight = entry.Weight;
                    priority = entry.Priority;
                    return true;
                }
            }

            weight = 0;
            priority = 0;
            return false;
        }
    }
}

using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.IO;
using Microsoft.Xna.Framework;
using MonoGame.Extended;
using Quaver.Shared.Assets;
using Quaver.Shared.Screens.V2.SkinEditor;
using Wobble.Graphics;
using Wobble.Graphics.Sprites;

namespace Quaver.Shared.Skinning.V2
{
    /// <summary>
    ///     A user-added custom image element anchored inside a V2 screen's safe area.
    /// </summary>
    public sealed class SkinV2CustomImageConfig
    {
        [SkinEditorIgnore]
        public string Id { get; set; } = "";

        [SkinEditorIgnore]
        public string AnchorTo { get; set; } = "";

        public string Name { get; set; } = "";

        [SkinAssetPath]
        public string Image { get; set; } = "";

        [Required]
        public SkinV2PlacementConfig Placement { get; set; } = new(Alignment.MidCenter);

        [Range(0.05, 10)]
        public float Scale { get; set; } = 1f;

        [Range(0, 1)]
        public float Opacity { get; set; } = 1f;

        [Range(-180, 180)]
        public float RotationDegrees { get; set; }

        [SkinColor]
        public string Tint { get; set; } = "#FFFFFFFF";

        public SkinV2AnimationConfig Animation { get; set; } = new();
    }

    [AttributeUsage(AttributeTargets.Property)]
    public sealed class SkinV2CustomImagesAttribute : ValidationAttribute
    {
        private static readonly SkinColorAttribute ColorValidator = new SkinColorAttribute();
        private static readonly SkinAssetPathAttribute AssetPathValidator = new SkinAssetPathAttribute();

        public override bool IsValid(object? value)
        {
            if (value is not IReadOnlyList<SkinV2CustomImageConfig> elements)
                return false;

            var seenIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var element in elements)
            {
                if (element == null ||
                    !AssetPathValidator.IsValid(element.Image) ||
                    element.Placement == null ||
                    !Enum.IsDefined(typeof(Alignment), element.Placement.Anchor) ||
                    !IsFiniteInRange(element.Placement.OffsetX, -4096f, 4096f) ||
                    !IsFiniteInRange(element.Placement.OffsetY, -4096f, 4096f) ||
                    element.Placement.Layer < SkinV2PlacementConfig.MinLayer ||
                    element.Placement.Layer > SkinV2PlacementConfig.MaxLayer ||
                    !IsFiniteInRange(element.Scale, 0.05f, 10f) ||
                    !IsFiniteInRange(element.Opacity, 0f, 1f) ||
                    !IsFiniteInRange(element.RotationDegrees, -180f, 180f) ||
                    !ColorValidator.IsValid(element.Tint) ||
                    (element.Animation != null && !element.Animation.IsValid()))
                {
                    return false;
                }

                if (!string.IsNullOrWhiteSpace(element.Id) && !seenIds.Add(element.Id))
                    return false;
            }

            return true;
        }

        private static bool IsFiniteInRange(float value, float min, float max) =>
            !float.IsNaN(value) && !float.IsInfinity(value) && value >= min && value <= max;

        public override string FormatErrorMessage(string name) =>
            $"{name} entries must have valid images, placements, numeric ranges, #RRGGBB/#RRGGBBAA tints, animation settings, and unique IDs.";
    }

    internal static class SkinV2CustomElements
    {
        public const string GroupId = "Custom Elements";

        /// <summary>
        ///     Validates and repairs individual custom image entries in place so a single bad field
        ///     (such as an out-of-range animation setting) does not discard valid sibling images.
        /// </summary>
        public static void Sanitize(
            IList<SkinV2CustomImageConfig>? elements,
            string? collectionPath = null,
            ICollection<string>? warnings = null)
        {
            if (elements == null || elements.Count == 0)
                return;

            var colorValidator = new SkinColorAttribute();
            var assetValidator = new SkinAssetPathAttribute();
            var seenIds = new HashSet<string>(StringComparer.Ordinal);
            var prefix = string.IsNullOrWhiteSpace(collectionPath) ? "CustomElements" : collectionPath;

            for (var i = elements.Count - 1; i >= 0; i--)
            {
                if (elements[i] == null)
                {
                    warnings?.Add($"Null entry '{prefix}[{i}]' was ignored.");
                    elements.RemoveAt(i);
                }
            }

            var reservedIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var element in elements)
            {
                if (!string.IsNullOrWhiteSpace(element.Id))
                    reservedIds.Add(element.Id);
            }

            var nextIndex = 1;
            for (var i = 0; i < elements.Count; i++)
            {
                var element = elements[i];
                var itemPath = $"{prefix}[{i}]";

                if (!string.IsNullOrWhiteSpace(element.Id) && !seenIds.Add(element.Id))
                {
                    var oldId = element.Id;
                    element.Id = NextAvailableId(reservedIds, ref nextIndex);
                    seenIds.Add(element.Id);
                    warnings?.Add($"Duplicate custom element ID '{oldId}' at '{itemPath}' was reassigned to '{element.Id}'.");
                }

                if (!assetValidator.IsValid(element.Image))
                {
                    warnings?.Add($"Invalid image path at '{itemPath}.Image' was reset.");
                    element.Image = string.Empty;
                }

                if (element.Placement == null)
                {
                    element.Placement = new SkinV2PlacementConfig(Alignment.MidCenter);
                }
                else
                {
                    if (!Enum.IsDefined(typeof(Alignment), element.Placement.Anchor))
                    {
                        warnings?.Add($"Invalid anchor at '{itemPath}.Placement.Anchor' was reset to MidCenter.");
                        element.Placement.Anchor = Alignment.MidCenter;
                    }

                    element.Placement.OffsetX = SanitizeFloat(element.Placement.OffsetX, -4096f, 4096f, 0f,
                        $"{itemPath}.Placement.OffsetX", warnings!);
                    element.Placement.OffsetY = SanitizeFloat(element.Placement.OffsetY, -4096f, 4096f, 0f,
                        $"{itemPath}.Placement.OffsetY", warnings!);
                    if (element.Placement.Layer < SkinV2PlacementConfig.MinLayer ||
                        element.Placement.Layer > SkinV2PlacementConfig.MaxLayer)
                    {
                        warnings?.Add($"Out-of-range layer at '{itemPath}.Placement.Layer' was clamped.");
                        element.Placement.Layer = Math.Clamp(element.Placement.Layer,
                            SkinV2PlacementConfig.MinLayer, SkinV2PlacementConfig.MaxLayer);
                    }
                }

                element.Scale = SanitizeFloat(element.Scale, 0.05f, 10f, 1f, $"{itemPath}.Scale", warnings!);
                element.Opacity = SanitizeFloat(element.Opacity, 0f, 1f, 1f, $"{itemPath}.Opacity", warnings!);
                element.RotationDegrees = SanitizeFloat(element.RotationDegrees, -180f, 180f, 0f,
                    $"{itemPath}.RotationDegrees", warnings!);

                if (!colorValidator.IsValid(element.Tint))
                {
                    warnings?.Add($"Invalid tint at '{itemPath}.Tint' was reset to #FFFFFFFF.");
                    element.Tint = "#FFFFFFFF";
                }

                if (element.Animation == null)
                {
                    element.Animation = new SkinV2AnimationConfig();
                }
                else
                {
                    if (!Enum.IsDefined(typeof(SkinV2AnimationLoopMode), element.Animation.LoopMode))
                    {
                        warnings?.Add($"Invalid loop mode at '{itemPath}.Animation.LoopMode' was reset to Auto.");
                        element.Animation.LoopMode = SkinV2AnimationLoopMode.Auto;
                    }

                    if (element.Animation.LoopCount < 1 || element.Animation.LoopCount > 1000)
                    {
                        warnings?.Add($"Invalid loop count '{element.Animation.LoopCount}' at '{itemPath}.Animation.LoopCount' was reset to 1.");
                        element.Animation.LoopCount = 1;
                    }

                    element.Animation.Speed = SanitizeFloat(element.Animation.Speed, 0.1f, 10f, 1f,
                        $"{itemPath}.Animation.Speed", warnings!);
                }
                if (string.IsNullOrWhiteSpace(element.Id))
                    element.Id = NextAvailableId(reservedIds, ref nextIndex);
            }
        }

        private static float SanitizeFloat(float value, float min, float max, float fallback,
            string path, ICollection<string> warnings)
        {
            if (!float.IsNaN(value) && !float.IsInfinity(value) && value >= min && value <= max)
                return value;

            warnings?.Add($"Invalid value '{value}' at '{path}' was reset to {fallback}.");
            return fallback;
        }

        private static string NextAvailableId(HashSet<string> usedIds, ref int nextIndex)
        {
            string candidate;
            do
            {
                candidate = $"unnamed-{nextIndex++}";
            }
            while (!usedIds.Add(candidate));

            return candidate;
        }

        /// <summary>
        ///     Assigns deterministic unique IDs to any custom image entries with a missing or blank ID,
        ///     avoiding collisions with existing explicit IDs in the list.
        /// </summary>
        public static void EnsureUniqueIds(IReadOnlyList<SkinV2CustomImageConfig> elements)
        {
            if (elements == null || elements.Count == 0)
                return;

            var usedIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var element in elements)
            {
                if (element != null && !string.IsNullOrWhiteSpace(element.Id))
                    usedIds.Add(element.Id);
            }

            var nextIndex = 1;
            foreach (var element in elements)
            {
                if (element == null)
                    continue;

                element.Animation ??= new SkinV2AnimationConfig();
                if (!string.IsNullOrWhiteSpace(element.Id))
                    continue;

                element.Id = NextAvailableId(usedIds, ref nextIndex);
            }
        }

        public static List<(SkinV2CustomImageConfig Config, Sprite Sprite)> Build(
            SkinStoreV2Lease skin, Container container, IReadOnlyList<SkinV2CustomImageConfig> elements)
        {
            var result = new List<(SkinV2CustomImageConfig, Sprite)>();
            if (container == null || elements == null || elements.Count == 0)
                return result;

            EnsureUniqueIds(elements);

            foreach (var config in elements)
            {
                if (config == null)
                    continue;

                var sequence = skin.LoadAnimatedTexture(config.Image, UserInterface.NoPreviewImage);
                var scale = Math.Clamp(config.Scale, 0.05f, 10f);
                var width = Math.Max(1f, sequence!.FrameWidth * scale);
                var height = Math.Max(1f, sequence.FrameHeight * scale);
                var tint = SkinV2Color.Parse(config.Tint);

                config.Animation ??= new SkinV2AnimationConfig();
                Sprite sprite = sequence.IsAnimated
                    ? new SkinV2AnimatedSprite(sequence, config.Animation)
                    {
                        Parent = container,
                        Size = new ScalableVector2(width, height),
                        Alpha = Math.Clamp(config.Opacity, 0f, 1f),
                        Rotation = MathHelper.ToRadians(config.RotationDegrees),
                        Tint = tint
                    }
                    : new Sprite
                    {
                        Parent = container,
                        Image = sequence.FirstAtlas,
                        Size = new ScalableVector2(width, height),
                        Alpha = Math.Clamp(config.Opacity, 0f, 1f),
                        Rotation = MathHelper.ToRadians(config.RotationDegrees),
                        Tint = tint
                    };
                config.Placement ??= new SkinV2PlacementConfig(Alignment.MidCenter);
                config.Placement.Apply(sprite);
                result.Add((config, sprite));
            }

            return result;
        }

        public static bool IsAnchorTargetVisible(Drawable target)
        {
            if (target == null || target.IsDisposed)
                return false;

            var rect = target.ScreenRectangle;
            if (rect.Width <= 0 || rect.Height <= 0)
                return false;

            for (var current = target; current != null; current = current.Parent)
            {
                if (!current.Visible)
                    return false;
            }

            return true;
        }

        public static bool ShouldRefreshPlacements(
            Container safeArea,
            IReadOnlyList<(SkinV2CustomImageConfig Config, Sprite Sprite)> entries,
            IReadOnlyDictionary<string, Drawable> anchorTargets,
            Dictionary<Sprite, (string AnchorId, RectangleF TargetRect, RectangleF SafeRect, Vector2 SpriteSize)> state)
        {
            if (safeArea == null || entries == null || entries.Count == 0)
            {
                state.Clear();
                return false;
            }

            var changed = state.Count != entries.Count;
            var safeRect = safeArea.ScreenRectangle;

            foreach (var (config, sprite) in entries)
            {
                var anchorId = config.AnchorTo ?? string.Empty;
                var targetVisible = true;
                var targetRect = RectangleF.Empty;
                if (!string.IsNullOrWhiteSpace(anchorId) &&
                    anchorTargets != null &&
                    anchorTargets.TryGetValue(anchorId, out var target) &&
                    target != null && !target.IsDisposed)
                {
                    targetVisible = IsAnchorTargetVisible(target);
                    targetRect = target.ScreenRectangle;
                }

                var current = (anchorId, targetRect, safeRect, new Vector2(sprite.Width, sprite.Height));
                if (sprite.Visible != targetVisible ||
                    !state.TryGetValue(sprite, out var previous) ||
                    !previous.Equals(current))
                {
                    changed = true;
                    break;
                }
            }

            return changed;
        }

        public static void RecordPlacementState(
            Container safeArea,
            IReadOnlyList<(SkinV2CustomImageConfig Config, Sprite Sprite)> entries,
            IReadOnlyDictionary<string, Drawable> anchorTargets,
            Dictionary<Sprite, (string AnchorId, RectangleF TargetRect, RectangleF SafeRect, Vector2 SpriteSize)> state)
        {
            state.Clear();
            if (safeArea == null || entries == null)
                return;

            var safeRect = safeArea.ScreenRectangle;
            foreach (var (config, sprite) in entries)
            {
                var anchorId = config.AnchorTo ?? string.Empty;
                var targetRect = RectangleF.Empty;
                if (!string.IsNullOrWhiteSpace(anchorId) &&
                    anchorTargets != null &&
                    anchorTargets.TryGetValue(anchorId, out var target) &&
                    target != null && !target.IsDisposed)
                {
                    targetRect = target.ScreenRectangle;
                }

                state[sprite] = (anchorId, targetRect, safeRect, new Vector2(sprite.Width, sprite.Height));
            }
        }

        public static void ApplyPlacements(
            Container safeArea,
            IReadOnlyList<(SkinV2CustomImageConfig Config, Sprite Sprite)> entries,
            IReadOnlyDictionary<string, Drawable> anchorTargets)
        {
            if (safeArea == null || entries == null)
                return;

            foreach (var (config, sprite) in entries)
            {
                config.Placement ??= new SkinV2PlacementConfig(Alignment.MidCenter);
                if (!string.IsNullOrWhiteSpace(config.AnchorTo) &&
                    anchorTargets != null &&
                    anchorTargets.TryGetValue(config.AnchorTo, out var target) &&
                    target != null && !target.IsDisposed)
                {
                    var visible = IsAnchorTargetVisible(target);
                    sprite.Visible = visible;
                    if (visible)
                    {
                        ApplyRelativeToTarget(sprite, safeArea, target,
                            config.Placement.Anchor, config.Placement.OffsetX, config.Placement.OffsetY);
                    }
                }
                else
                {
                    sprite.Visible = true;
                    config.Placement.Apply(sprite);
                }
            }
        }

        public static void ApplyRelativeToTarget(
            Drawable sprite,
            Drawable safeArea,
            Drawable target,
            Alignment anchor,
            float offsetX,
            float offsetY)
        {
            if (target == null || target == safeArea)
            {
                sprite.Alignment = anchor;
                sprite.Position = new ScalableVector2(offsetX, offsetY);
                return;
            }

            var targetRect = target.ScreenRectangle;
            var safeRect = safeArea.ScreenRectangle;
            var localX = targetRect.X - safeRect.X;
            var localY = targetRect.Y - safeRect.Y;

            var anchorX = localX + anchor switch
            {
                Alignment.TopLeft or Alignment.MidLeft or Alignment.BotLeft => 0f,
                Alignment.TopCenter or Alignment.MidCenter or Alignment.BotCenter => targetRect.Width / 2f,
                _ => targetRect.Width
            };
            var anchorY = localY + anchor switch
            {
                Alignment.TopLeft or Alignment.TopCenter or Alignment.TopRight => 0f,
                Alignment.MidLeft or Alignment.MidCenter or Alignment.MidRight => targetRect.Height / 2f,
                _ => targetRect.Height
            };
            var selfX = anchor switch
            {
                Alignment.TopLeft or Alignment.MidLeft or Alignment.BotLeft => 0f,
                Alignment.TopCenter or Alignment.MidCenter or Alignment.BotCenter => sprite.Width / 2f,
                _ => sprite.Width
            };
            var selfY = anchor switch
            {
                Alignment.TopLeft or Alignment.TopCenter or Alignment.TopRight => 0f,
                Alignment.MidLeft or Alignment.MidCenter or Alignment.MidRight => sprite.Height / 2f,
                _ => sprite.Height
            };

            sprite.Alignment = Alignment.TopLeft;
            sprite.Position = new ScalableVector2(anchorX + offsetX - selfX, anchorY + offsetY - selfY);
        }

        public static IEnumerable<SkinEditorTarget> CreateEditorTargets(
            IReadOnlyList<(SkinV2CustomImageConfig Config, Sprite Sprite)> entries,
            Container safeArea,
            IReadOnlyDictionary<string, Drawable>? anchorTargets = null,
            Action<string>? revealAnchorTarget = null)
        {
            if (entries == null || entries.Count == 0)
                yield break;

            yield return SkinEditorTarget.Group(GroupId, GroupId);

            foreach (var (config, sprite) in entries)
            {
                var label = string.IsNullOrWhiteSpace(config.Name)
                    ? (string.IsNullOrWhiteSpace(config.Image) ? "Custom Image" : Path.GetFileName(config.Image))
                    : config.Name;
                var id = GetTargetId(config);
                var placementPath = id + ".Placement";
                var customProps = SkinEditorConfigDescriptor.DiscoverForInstance(config, id);
                var baseWidth = sprite is SkinV2AnimatedSprite animated
                    ? Math.Max(1f, animated.Sequence.FrameWidth)
                    : Math.Max(1f, sprite.Image?.Width ?? 1f);
                var baseHeight = sprite is SkinV2AnimatedSprite animatedHeight
                    ? Math.Max(1f, animatedHeight.Sequence.FrameHeight)
                    : Math.Max(1f, sprite.Image?.Height ?? 1f);
                Drawable anchorContainer = safeArea;
                if (!string.IsNullOrWhiteSpace(config.AnchorTo) &&
                    anchorTargets != null &&
                    anchorTargets.TryGetValue(config.AnchorTo, out var targetDrawable) &&
                    targetDrawable != null)
                {
                    anchorContainer = targetDrawable;
                }

                var anchorId = config.AnchorTo;
                Action? revealAction = !string.IsNullOrWhiteSpace(anchorId) && revealAnchorTarget != null
                    ? () => revealAnchorTarget(anchorId)
                    : null;

                yield return new SkinEditorTarget(id, label, id, revealAction!, sprite)
                {
                    ParentId = GroupId,
                    AnchorContainer = anchorContainer,
                    LayerContainer = safeArea,
                    SelectedSurface = () => sprite,
                    PlacementPath = placementPath,
                    PlacementOverride = config.Placement,
                    CustomProperties = customProps,
                    CustomElementId = id,
                    Resize = new SkinEditorResizeBinding
                    {
                        PropertyPath = id + ".Scale",
                        Axis = SkinEditorResizeAxis.Scale,
                        MinValue = 0.05f,
                        MaxValue = 10f,
                        Properties = customProps,
                        ApplyLive = (drawable, scale) =>
                            drawable.Size = new ScalableVector2(Math.Max(1f, baseWidth * scale), Math.Max(1f, baseHeight * scale))
                    }
                };
            }
        }

        public static string GetTargetId(SkinV2CustomImageConfig config) =>
            $"custom-image:{(string.IsNullOrWhiteSpace(config.Id) ? "unnamed" : config.Id)}";
    }
}

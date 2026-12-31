using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGame.Extended;
using Wobble;
using Wobble.Graphics;
using Wobble.Graphics.Sprites;
using Wobble.Graphics.Sprites.Text;
using Wobble.Window;

namespace Quaver.Shared.Graphics.Form
{
    internal sealed class SharedTextAtlasDefinition
    {
        internal string Key { get; }
        internal string Text { get; }
        internal WobbleFontStore Font { get; }
        internal int FontSize { get; }

        internal SharedTextAtlasDefinition(string key, string text, WobbleFontStore font, int fontSize)
        {
            Key = key;
            Text = text;
            Font = font;
            FontSize = fontSize;
        }
    }

    /// <summary>
    ///     Stores a label's texture region and its layout size
    /// </summary>
    internal sealed class SharedTextAtlasEntry
    {
        internal Rectangle Source { get; }
        internal Vector2 DisplaySize { get; }
        internal Vector2 ContentSize { get; }
        internal Vector2 ContentInset { get; }
        internal Vector2 LayoutSize { get; }
        internal float CapTopOffset { get; }

        internal SharedTextAtlasEntry(Rectangle source, float scale, float contentWidth, float contentHeight, Vector2 contentInset, float layoutWidth, float layoutHeight, float capTopOffset)
        {
            Source = source;
            DisplaySize = new Vector2(source.Width / scale, source.Height / scale);
            ContentSize = new Vector2(contentWidth / scale, contentHeight / scale);
            ContentInset = contentInset / scale;
            LayoutSize = new Vector2(layoutWidth / scale, layoutHeight / scale);
            CapTopOffset = capTopOffset / scale;
        }
    }

    /// <summary>
    ///     Renders a set collection of labels once so that every label can share a single texture
    /// </summary>
    internal sealed class SharedTextAtlas : IDisposable
    {
        private const int EntryGap = 2;
        private const int MaximumAtlasWidth = 4096;
        private static readonly Color TransparentWhite = new(255, 255, 255, 0);

        private sealed class LayoutEntry
        {
            internal SharedTextAtlasDefinition Definition { get; }
            internal Vector2 DrawPosition { get; }

            internal LayoutEntry(SharedTextAtlasDefinition definition, Vector2 drawPosition)
            {
                Definition = definition;
                DrawPosition = drawPosition;
            }
        }

        private sealed class MeasuredEntry
        {
            internal SharedTextAtlasDefinition Definition { get; }
            internal Vector2 DrawOffset { get; }
            internal float ContentWidth { get; }
            internal float ContentHeight { get; }
            internal Vector2 ContentInset { get; }
            internal float LayoutWidth { get; }
            internal float LayoutHeight { get; }
            internal float CapTopOffset { get; }
            internal int Width { get; }
            internal int Height { get; }

            internal MeasuredEntry(SharedTextAtlasDefinition definition, Vector2 drawOffset,
                float contentWidth, float contentHeight, Vector2 contentInset, float layoutWidth,
                float layoutHeight, float capTopOffset, int width, int height)
            {
                Definition = definition;
                DrawOffset = drawOffset;
                ContentWidth = contentWidth;
                ContentHeight = contentHeight;
                ContentInset = contentInset;
                LayoutWidth = layoutWidth;
                LayoutHeight = layoutHeight;
                CapTopOffset = capTopOffset;
                Width = width;
                Height = height;
            }
        }

        private object SyncRoot { get; } = new();
        private List<SharedTextAtlasDefinition> Definitions { get; }
        private Dictionary<string, SharedTextAtlasEntry> Entries { get; } = new();
        private List<LayoutEntry> Layout { get; } = new();
        private float RenderScale { get; set; }
        private int AtlasWidth { get; set; }
        private int AtlasHeight { get; set; }
        private int LayoutVersion { get; set; }
        private int TextureVersion { get; set; }
        private bool BuildScheduled { get; set; }
        private RenderTarget2D? Texture { get; set; }
        private bool IsDisposed { get; set; }

        internal event EventHandler? TextureChanged;

        /// <summary>
        ///     Measures and packs the labels before scheduling their texture creation
        /// </summary>
        internal SharedTextAtlas(IReadOnlyList<SharedTextAtlasDefinition> definitions)
        {
            if (definitions == null || definitions.Count == 0)
                throw new ArgumentException("A text atlas needs at least one label.", nameof(definitions));

            Definitions = new List<SharedTextAtlasDefinition>(definitions);
            lock (SyncRoot)
                RebuildLayoutLocked(GetRenderScale());

            WindowManager.ResolutionChanged += OnResolutionChanged;
            WindowManager.VirtualScreenSizeChanged += OnVirtualScreenSizeChanged;
            ScheduleBuild();
        }

        private static float GetRenderScale()
        {
            var graphics = GameBase.Game?.Graphics;
            var scale = graphics != null &&
                        graphics.PreferredBackBufferWidth > 0 &&
                        graphics.PreferredBackBufferHeight > 0 &&
                        WindowManager.VirtualScreen.X > 0 &&
                        WindowManager.VirtualScreen.Y > 0
                ? Math.Max(
                    graphics.PreferredBackBufferWidth / WindowManager.VirtualScreen.X,
                    graphics.PreferredBackBufferHeight / WindowManager.VirtualScreen.Y)
                : Math.Max(WindowManager.ScreenScale.X, WindowManager.ScreenScale.Y);
            return scale > 0 ? Math.Max(0.25f, scale) : 1f;
        }

        private void OnResolutionChanged(object? sender, WindowResolutionChangedEventArgs e) =>
            InvalidateForScaleChange();

        private void OnVirtualScreenSizeChanged(object? sender, WindowVirtualScreenSizeChangedEventArgs e) =>
            InvalidateForScaleChange();

        private void InvalidateForScaleChange()
        {
            var shouldSchedule = false;

            lock (SyncRoot)
            {
                if (IsDisposed)
                    return;

                var newScale = GetRenderScale();
                if (Math.Abs(newScale - RenderScale) <= 0.001f)
                    return;

                RebuildLayoutLocked(newScale);
                if (!BuildScheduled)
                {
                    BuildScheduled = true;
                    shouldSchedule = true;
                }
            }

            if (shouldSchedule)
                GameBase.Game.ScheduleRenderTargetDraw(Build);
        }

        private void ScheduleBuild()
        {
            lock (SyncRoot)
            {
                if (IsDisposed || BuildScheduled)
                    return;

                BuildScheduled = true;
            }

            GameBase.Game.ScheduleRenderTargetDraw(Build);
        }

        private void RebuildLayoutLocked(float renderScale)
        {
            Entries.Clear();
            Layout.Clear();

            RenderScale = renderScale;
            var previousSizes = Definitions.Select(x => x.Font).Distinct().ToDictionary(font => font, font => font.FontSize);
            var measuredEntries = new List<MeasuredEntry>(Definitions.Count);
            var keys = new HashSet<string>();

            try
            {
                foreach (var definition in Definitions)
                {
                    if (!keys.Add(definition.Key))
                        throw new ArgumentException($"Duplicate text atlas key: {definition.Key}", nameof(Definitions));

                    var scaledFontSize = Math.Max(1f, definition.FontSize * RenderScale);
                    definition.Font.FontSize = scaledFontSize;
                    var bounds = definition.Font.Store.TextBounds(definition.Text, Vector2.Zero);
                    var lineBounds = definition.Font.Store.TextBounds("H", Vector2.Zero);
                    var padding = (int) Math.Ceiling(Math.Max(2f, scaledFontSize * 0.25f));

                    // Snap draw offsets to integer texels so glyphs rasterize crisply into the atlas.
                    var drawOffset = new Vector2(
                        (float) Math.Round(padding - bounds.X),
                        (float) Math.Round(padding - lineBounds.Y));
                    var contentInset = new Vector2(drawOffset.X + bounds.X, drawOffset.Y + lineBounds.Y);

                    var measured = definition.Font.Store.MeasureString(definition.Text);
                    var contentWidth = Math.Max(measured.X, bounds.X2 - bounds.X);
                    var contentHeight = Math.Max(1, lineBounds.Y2 - lineBounds.Y);

                    var fullBounds = definition.Font.Store.TextBounds("Hgj", Vector2.Zero);
                    var fullHeight = fullBounds.Y2 - fullBounds.Y;

                    var extensionHeight = Math.Max(0, fullHeight - contentHeight);
                    var layoutHeight = Math.Max(definition.Font.Store.LineHeight, contentHeight + extensionHeight * 2f);

                    var capTopOffset = (layoutHeight - contentHeight) / 2f;
                    var layoutWidth = (float) Math.Ceiling(measured.X);
                    var entryWidth = Math.Max(1, (int) Math.Ceiling(contentWidth + contentInset.X + padding));
                    var entryHeight = Math.Max(1, (int) Math.Ceiling(contentHeight + contentInset.Y + padding));
                    measuredEntries.Add(new MeasuredEntry(definition, drawOffset, contentWidth, contentHeight, contentInset, layoutWidth, layoutHeight, capTopOffset, entryWidth, entryHeight));
                }
            }
            finally
            {
                foreach (var pair in previousSizes)
                    pair.Key.FontSize = pair.Value;
            }

            var x = 0;
            var y = 0;
            var rowHeight = 0;
            var atlasWidth = 1;

            foreach (var measured in measuredEntries)
            {
                if (x > 0 && x + measured.Width > MaximumAtlasWidth)
                {
                    x = 0;
                    y += rowHeight + EntryGap;
                    rowHeight = 0;
                }

                var source = new Rectangle(x, y, measured.Width, measured.Height);
                Entries.Add(measured.Definition.Key, new SharedTextAtlasEntry(source, RenderScale, measured.ContentWidth, measured.ContentHeight, measured.ContentInset, measured.LayoutWidth, measured.LayoutHeight, measured.CapTopOffset));
                Layout.Add(new LayoutEntry(measured.Definition, new Vector2(x, y) + measured.DrawOffset));

                x += measured.Width + EntryGap;
                rowHeight = Math.Max(rowHeight, measured.Height);
                atlasWidth = Math.Max(atlasWidth, x - EntryGap);
            }

            AtlasWidth = atlasWidth;
            AtlasHeight = Math.Max(1, y + rowHeight);
            LayoutVersion++;
        }

        internal SharedTextAtlasEntry GetEntry(string key)
        {
            lock (SyncRoot)
                return Entries.TryGetValue(key, out var entry)
                    ? entry
                    : throw new KeyNotFoundException($"Text atlas key not found: {key}");
        }

        /// <summary>
        ///     Returns a label's region once the atlas texture matches the current layout
        /// </summary>
        internal TextureRegion? GetRegion(string key)
        {
            lock (SyncRoot)
            {
                var texture = Texture;
                if (texture is null || texture.IsDisposed || TextureVersion != LayoutVersion)
                    return null;

                var source = Entries.TryGetValue(key, out var entry)
                    ? entry.Source
                    : throw new KeyNotFoundException($"Text atlas key not found: {key}");

                if (!texture.Bounds.Contains(source))
                    return null;

                return new TextureRegion(texture, source);
            }
        }

        /// <summary>
        ///     Draws every label into one render during the draw phase
        /// </summary>
        private void Build()
        {
            List<LayoutEntry> layout;
            float renderScale;
            int atlasWidth;
            int atlasHeight;
            int buildVersion;

            lock (SyncRoot)
            {
                BuildScheduled = false;
                if (IsDisposed)
                    return;

                var currentScale = GetRenderScale();
                if (Math.Abs(currentScale - RenderScale) > 0.001f)
                    RebuildLayoutLocked(currentScale);

                layout = new List<LayoutEntry>(Layout);
                renderScale = RenderScale;
                atlasWidth = AtlasWidth;
                atlasHeight = AtlasHeight;
                buildVersion = LayoutVersion;
            }

            _ = GameBase.Game.TryEndBatch();
            var graphicsDevice = GameBase.Game.GraphicsDevice;
            var previousTargets = graphicsDevice.GetRenderTargets();
            var previousScissor = graphicsDevice.ScissorRectangle;

            var previousSizes = layout.Select(x => x.Definition.Font).Distinct().ToDictionary(font => font, font => font.FontSize);
            var texture = new RenderTarget2D(graphicsDevice, atlasWidth, atlasHeight, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);

            try
            {
                graphicsDevice.SetRenderTarget(texture);
                graphicsDevice.ScissorRectangle = new Rectangle(0, 0, atlasWidth, atlasHeight);
                // Clear with transparent white so bilinear filtering against empty texels never introduces dark halos.
                graphicsDevice.Clear(TransparentWhite);

                new SpriteBatchOptions
                {
                    DoNotScale = true,
                    BlendState = BlendState.AlphaBlend
                }.Begin();

                foreach (var item in layout)
                {
                    item.Definition.Font.FontSize = Math.Max(1f, item.Definition.FontSize * renderScale);
                    item.Definition.Font.Store.DrawText(GameBase.Game.SpriteBatch, item.Definition.Text, item.DrawPosition, Color.White);
                }

                _ = GameBase.Game.TryEndBatch();
            }
            catch
            {
                texture.Dispose();
                throw;
            }
            finally
            {
                foreach (var pair in previousSizes)
                    pair.Key.FontSize = pair.Value;

                graphicsDevice.SetRenderTargets(previousTargets);
                graphicsDevice.ScissorRectangle = previousScissor;
            }

            RenderTarget2D? previousTexture = null;
            EventHandler? textureChanged = null;
            var reschedule = false;

            lock (SyncRoot)
            {
                if (IsDisposed)
                {
                    texture.Dispose();
                    return;
                }

                if (buildVersion != LayoutVersion)
                {
                    texture.Dispose();
                    if (!BuildScheduled)
                    {
                        BuildScheduled = true;
                        reschedule = true;
                    }
                }
                else
                {
                    previousTexture = Texture;
                    Texture = texture;
                    TextureVersion = buildVersion;
                    textureChanged = TextureChanged;
                }
            }

            if (reschedule)
            {
                GameBase.Game.ScheduleRenderTargetDraw(Build);
                return;
            }

            try
            {
                textureChanged?.Invoke(this, EventArgs.Empty);
            }
            finally
            {
                previousTexture?.Dispose();
            }
        }

        public void Dispose()
        {
            RenderTarget2D? texture;

            lock (SyncRoot)
            {
                if (IsDisposed)
                    return;

                IsDisposed = true;
                TextureChanged = null;
                texture = Texture;
                Texture = null;
            }

            WindowManager.ResolutionChanged -= OnResolutionChanged;
            WindowManager.VirtualScreenSizeChanged -= OnVirtualScreenSizeChanged;

            if (texture is null || texture.IsDisposed)
                return;

            if (System.Threading.Thread.CurrentThread.ManagedThreadId == GameBase.Game.MainThreadId)
                texture.Dispose();
            else
                GameBase.Game.ScheduleRenderTargetDraw(texture.Dispose);
        }
    }

    /// <summary>
    ///     Displays one label from a shared text atlas while preserving its text bounds
    /// </summary>
    internal sealed class SharedTextAtlasSprite : Sprite
    {
        private SharedTextAtlas Atlas { get; }
        internal SharedTextAtlasEntry Entry { get; private set; } = null!;
        private string Key { get; set; } = string.Empty;
        private bool Displayed { get; set; } = true;

        internal float ContentWidth => Entry.ContentSize.X;
        internal float ContentHeight => Entry.ContentSize.Y;
        internal Vector2 ContentInset => Entry.ContentInset;
        internal float LayoutWidth => Entry.LayoutSize.X;
        internal float LayoutHeight => Entry.LayoutSize.Y;
        internal float CapTopOffset => Entry.CapTopOffset;

        internal SharedTextAtlasSprite(SharedTextAtlas atlas, string key)
        {
            Atlas = atlas ?? throw new ArgumentNullException(nameof(atlas));
            Atlas.TextureChanged += OnTextureChanged;
            SetKey(key);
        }

        /// <summary>
        ///     Switches the sprite to another label stored in the same atlas
        /// </summary>
        internal void SetKey(string key)
        {
            Key = key;
            Entry = Atlas.GetEntry(key);
            Size = new ScalableVector2(Entry.DisplaySize.X, Entry.DisplaySize.Y);
            RefreshRegion();
        }

        private void OnTextureChanged(object? sender, EventArgs args)
        {
            if (IsDisposed)
                return;

            Entry = Atlas.GetEntry(Key);
            Size = new ScalableVector2(Entry.DisplaySize.X, Entry.DisplaySize.Y);
            RefreshRegion();
        }

        /// <summary>
        ///     Snaps the draw position to integer backbuffer pixels so cached glyphs stay crisp.
        /// </summary>
        protected override void OnRectangleRecalculated()
        {
            base.OnRectangleRecalculated();

            if (Image == null || Rotation != 0 || (Parent?.AbsoluteRotation ?? 0) != 0)
                return;

            var scaleX = WindowManager.ScreenScale.X;
            var scaleY = WindowManager.ScreenScale.Y;
            if (scaleX <= 0 || scaleY <= 0)
                return;

            var snappedX = (float) Math.Round(ScreenRectangle.X * scaleX) / scaleX;
            var snappedY = (float) Math.Round(ScreenRectangle.Y * scaleY) / scaleY;

            RenderRectangle = new RectangleF(
                snappedX + ScreenRectangle.Width * Pivot.X,
                snappedY + ScreenRectangle.Height * Pivot.Y,
                ScreenRectangle.Width,
                ScreenRectangle.Height);
        }

        /// <summary>
        ///     Preserves the requested visibility when the deferred atlas texture becomes available
        /// </summary>
        internal void SetDisplayed(bool displayed)
        {
            Displayed = displayed;
            RefreshRegion();
        }

        /// <summary>
        ///     Connects the sprite to its texture region after the deferred atlas build completes
        /// </summary>
        private void RefreshRegion()
        {
            var region = Atlas.GetRegion(Key);

            Visible = Displayed && region.HasValue;
            if (region.HasValue)
                Region = region.Value;
        }

        public override void Destroy()
        {
            Atlas.TextureChanged -= OnTextureChanged;
            base.Destroy();
        }
    }
}

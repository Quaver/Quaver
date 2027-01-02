using System.Collections.Generic;
using Quaver.API.Enums;
using Quaver.API.Maps;
using Quaver.Shared.Graphics.Graphs;
using Quaver.Shared.Scheduling;
using Quaver.Shared.Screens.Edit.Actions;
using Quaver.Shared.Screens.Edit.Actions.HitObjects.Flip;
using Quaver.Shared.Screens.Edit.Actions.HitObjects.Move;
using Quaver.Shared.Screens.Edit.Actions.HitObjects.Place;
using Quaver.Shared.Screens.Edit.Actions.HitObjects.PlaceBatch;
using Quaver.Shared.Screens.Edit.Actions.HitObjects.Remove;
using Quaver.Shared.Screens.Edit.Actions.HitObjects.RemoveBatch;
using Quaver.Shared.Screens.Edit.Actions.HitObjects.Resize;
using Quaver.Shared.Screens.Edit.Actions.HitObjects.Reverse;
using Quaver.Shared.Screens.Edit.Actions.HitObjects.Swap;
using Wobble.Audio.Tracks;
using Wobble.Graphics;

namespace Quaver.Shared.Screens.Edit.UI.Playfield.Seek
{
    public class EditorDifficultySeekBar : DifficultySeekBar
    {
        private EditorActionManager ActionManager { get; set; }

        public EditorDifficultySeekBar(EditorActionManager actionManager, Qua map, ModIdentifier mods, ScalableVector2 size,
            int maxBars = 120, int barSize = 3, IAudioTrack? track = null, bool alignRightToLeft = false, float barWidthScale = 1)
            : base(map, mods, size, maxBars, barSize, track, alignRightToLeft, barWidthScale, cacheBars: true)
        {
            ActionManager = actionManager;
            ActionManager.HitObjectPlaced += OnHitObjectPlaced;
            ActionManager.HitObjectRemoved += OnHitObjectRemoved;
            ActionManager.HitObjectsMoved += OnHitObjectsMoved;
            ActionManager.HitObjectsFlipped += OnHitObjectsFlipped;
            ActionManager.LanesSwapped += OnLanesSwapped;
            ActionManager.HitObjectsReversed += OnHitObjectsReversed;
            ActionManager.HitObjectBatchPlaced += OnHitObjectBatchPlaced;
            ActionManager.HitObjectBatchRemoved += OnHitObjectBatchRemoved;
            ActionManager.LongNoteResized += OnLongNoteResized;
        }

        /// <inheritdoc />
        /// <summary>
        /// </summary>
        public override void Destroy()
        {
            ActionManager.HitObjectPlaced -= OnHitObjectPlaced;
            ActionManager.HitObjectRemoved -= OnHitObjectRemoved;
            ActionManager.HitObjectsMoved -= OnHitObjectsMoved;
            ActionManager.HitObjectsFlipped -= OnHitObjectsFlipped;
            ActionManager.LanesSwapped -= OnLanesSwapped;
            ActionManager.HitObjectsReversed -= OnHitObjectsReversed;
            ActionManager.HitObjectBatchPlaced -= OnHitObjectBatchPlaced;
            ActionManager.HitObjectBatchRemoved -= OnHitObjectBatchRemoved;
            ActionManager.LongNoteResized -= OnLongNoteResized;
            base.Destroy();
            ActionManager = null!;
        }

        public void Refresh() => ScheduleCreateBars();

        private void OnHitObjectPlaced(object? sender, EditorHitObjectPlacedEventArgs e) => Refresh();

        private void OnHitObjectRemoved(object? sender, EditorHitObjectRemovedEventArgs e) => Refresh();

        private void OnHitObjectsMoved(object? sender, EditorHitObjectsMovedEventArgs e) => Refresh();

        private void OnHitObjectsFlipped(object? sender, EditorHitObjectsFlippedEventArgs e) => Refresh();

        private void OnLanesSwapped(object? sender, EditorLanesSwappedEventArgs e) => Refresh();

        private void OnHitObjectsReversed(object? sender, EditorHitObjectsReversedEventArgs e) => Refresh();

        private void OnHitObjectBatchPlaced(object? sender, EditorHitObjectBatchPlacedEventArgs e) => Refresh();

        private void OnHitObjectBatchRemoved(object? sender, EditorHitObjectBatchRemovedEventArgs e) => Refresh();

        private void OnLongNoteResized(object? sender, EditorLongNoteResizedEventArgs e) => Refresh();
    }
}

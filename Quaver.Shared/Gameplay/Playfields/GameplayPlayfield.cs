using Quaver.Shared.Gameplay.Rulesets;
using Quaver.Shared.Skinning.V2;
using Wobble.Graphics;

namespace Quaver.Shared.Gameplay.Playfields;

internal class GameplayPlayfield : Container
{
    public GameplayMap Map { get; }
    public GameplayHitObjectSnaps Snaps { get; }
    public PlayfieldVisibilityTracker Tracker { get; }
    public GameplayPlayfieldLayout Layout { get; }
    public GameplayPlayfieldSkin Skin { get; }
    public GameplayPlayfieldPresentation Presentation { get; }
    public GameplayPlayfieldLane[] Lanes { get; }

    public GameplayPlayfield(GameplayMap map, PlayfieldVisibilityIndex visibility,
        SkinStoreV2Lease skin)
    {
        Map = map;
        Snaps = new GameplayHitObjectSnaps(map);
        Tracker = visibility.CreateTracker();
        Layout = new GameplayPlayfieldLayout(skin.Config.Screens.Gameplay.Playfield);
        Skin = new GameplayPlayfieldSkin(map.LaneCountWithoutScratch, map.HasScratchKey, skin);
        Presentation = new GameplayPlayfieldPresentation(map.Objects.Length);
        Lanes = new GameplayPlayfieldLane[map.LaneCount];
        for (var i = 0; i < Lanes.Length; i++)
        {
            Lanes[i] = new GameplayPlayfieldLane(i, this) { Parent = this };
        }

        Tracker.Entered += TrackerOnEntered;
        Tracker.Exited += TrackerOnExited;
    }

    /// <inheritdoc />
    public override void Dispose()
    {
        base.Dispose();
        Tracker.Entered -= TrackerOnEntered;
        Tracker.Exited -= TrackerOnExited;
    }

    private void TrackerOnEntered(GameplayHitObjectId id)
    {
        var obj = Map[id];
        var lane = obj.Info.Lane - 1;
        Lanes[lane].Bind(id);
    }

    private void TrackerOnExited(GameplayHitObjectId id)
    {
        var obj = Map[id];
        var lane = obj.Info.Lane - 1;
        Lanes[lane].Unbind(id);
    }
}
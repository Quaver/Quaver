using Quaver.Shared.Gameplay.Rulesets;
using Wobble.Graphics;

namespace Quaver.Shared.Gameplay.Playfields;

internal class GameplayPlayfield : Container
{
    public GameplayMap Map { get; }
    public GameplayHitObjectSnaps Snaps { get; }
    public PlayfieldVisibilityTracker Tracker { get; }
    public GameplayPlayfieldLayout Layout { get; }
    public PlayfieldPresentation Presentation { get; }
}

internal class GameplayHitObjectSnaps
{
    public GameplayHitObjectSnaps(GameplayMap map)
    {
        snaps = new int[map.Objects.Length];
        InitializeSnaps(map);
    }

    private void InitializeSnaps(GameplayMap map)
    {
        throw new System.NotImplementedException();
    }

    public int GetSnap(GameplayHitObjectId id) => snaps[id.Value];
    private readonly int[] snaps;
}
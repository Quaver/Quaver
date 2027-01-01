using Quaver.Shared.Gameplay.Rulesets;
using HitObjectManager = Quaver.Shared.Screens.Gameplay.Rulesets.HitObjects.HitObjectManager;

namespace Quaver.Shared.Gameplay.Playfields;

internal class GameplayHitObjectSnaps
{
    public GameplayHitObjectSnaps(GameplayMap map)
    {
        snaps = new int[map.Objects.Length];
        InitializeSnaps(map);
    }

    private void InitializeSnaps(GameplayMap map)
    {
        foreach (var note in map.Objects)
        {
            var timingPoint = note.Info.GetTimingPoint(map.Source.TimingPoints);
            snaps[note.Id.Value] = HitObjectManager.GetBeatSnap(note.Info, timingPoint);
        }
    }

    public int GetSnap(GameplayHitObjectId id) => snaps[id.Value];
    private readonly int[] snaps;
}
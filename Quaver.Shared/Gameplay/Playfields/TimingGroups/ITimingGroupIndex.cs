namespace Quaver.Shared.Gameplay.Playfields.TimingGroups;

/// <summary>Shared data for one group. Each playfield gets independent tracking state.</summary>
internal interface ITimingGroupIndex
{
    string Id { get; }
    ITimingGroupTracker CreateTracker(IVisibilitySink sink);
}

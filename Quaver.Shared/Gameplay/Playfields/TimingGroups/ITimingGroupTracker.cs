namespace Quaver.Shared.Gameplay.Playfields.TimingGroups;

internal interface ITimingGroupTracker
{
    void AdvanceTo(double visualTime, double baseRadius);
}

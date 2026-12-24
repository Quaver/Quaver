using Quaver.Shared.Gameplay.Rulesets;

namespace Quaver.Shared.Gameplay.Playfields;

internal interface IVisibilitySink
{
    void SetVisible(GameplayHitObjectId id, bool visible);
}

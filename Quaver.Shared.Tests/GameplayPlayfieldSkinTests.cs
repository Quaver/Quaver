using Quaver.API.Enums;
using Quaver.API.Maps;
using Quaver.Shared.Gameplay.Playfields;
using Quaver.Shared.Gameplay.Rulesets;
using Xunit;

namespace Quaver.Shared.Tests;

public sealed class GameplayPlayfieldSkinTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReusesOptionsOnlyForMatchingLaneSnapAndType(bool hasScratchKey)
    {
        var map = new GameplayMap(new Qua { Mode = GameMode.Keys4, HasScratchKey = hasScratchKey });
        Assert.Equal(hasScratchKey ? 5 : 4, map.LaneCount);
        var calls = 0;
        var skin = new GameplayPlayfieldSkin(map.LaneCountWithoutScratch, map.HasScratchKey,
            (keys, scratch, lane, snap, type) =>
            {
                Assert.Equal(4, keys);
                Assert.Equal(hasScratchKey, scratch);
                calls++;
                return new GameplayHitObjectOptions(new([]), new([]), new([]));
            });

        var first = skin.GetHitObjectOptions(0, 1, HitObjectType.Normal);
        if (hasScratchKey)
        {
            var scratch = skin.GetHitObjectOptions(4, 1, HitObjectType.Normal);
            Assert.NotSame(first, scratch);
            Assert.Same(scratch, skin.GetHitObjectOptions(4, 1, HitObjectType.Normal));
        }

        Assert.NotSame(first, skin.GetHitObjectOptions(1, 1, HitObjectType.Normal));
        Assert.NotSame(first, skin.GetHitObjectOptions(0, 2, HitObjectType.Normal));
        Assert.NotSame(first, skin.GetHitObjectOptions(0, 1, HitObjectType.Mine));
        Assert.Same(first, skin.GetHitObjectOptions(0, 1, HitObjectType.Normal));
        Assert.Equal(hasScratchKey ? 5 : 4, calls);
    }
}

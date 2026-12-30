using Quaver.API.Enums;
using Quaver.Shared.Skinning.V2;

namespace Quaver.Shared.Screens.V2.Selection.UI.List
{
    internal sealed class MapsetPillFills
    {
        internal SkinV2Fill FourKeys { get; }
        internal SkinV2Fill SevenKeys { get; }
        internal SkinV2Fill MixedKeys { get; }
        internal SkinV2Fill Ranked { get; }
        internal SkinV2Fill Unranked { get; }
        internal SkinV2Fill Unsubmitted { get; }
        internal SkinV2Fill Length { get; }
        internal SkinV2Fill Bpm { get; }
        internal SkinV2Fill FourSevenKeys { get; }
        internal SkinV2Fill Various { get; }
        internal SkinV2Fill Osu { get; }
        internal SkinV2Fill Etterna { get; }

        internal MapsetPillFills(SkinStoreV2Lease skin, SkinV2SelectionMapsetRowConfig config)
        {
            FourKeys = SkinV2FillRenderer.Resolve(skin, config.FourKeysPill);
            SevenKeys = SkinV2FillRenderer.Resolve(skin, config.SevenKeysPill);
            MixedKeys = SkinV2FillRenderer.Resolve(skin, config.MixedKeysPill);
            Ranked = SkinV2FillRenderer.Resolve(skin, config.RankedPill);
            Unranked = SkinV2FillRenderer.Resolve(skin, config.UnrankedPill);
            Unsubmitted = SkinV2FillRenderer.Resolve(skin, config.UnsubmittedPill);
            Length = SkinV2FillRenderer.Resolve(skin, config.LengthPill);
            Bpm = SkinV2FillRenderer.Resolve(skin, config.BpmPill);
            FourSevenKeys = SkinV2FillRenderer.Resolve(skin, config.FourSevenKeysPill);
            Various = SkinV2FillRenderer.Resolve(skin, config.VariousPill);
            Osu = SkinV2FillRenderer.Resolve(skin, config.OsuPill);
            Etterna = SkinV2FillRenderer.Resolve(skin, config.EtternaPill);
        }

        internal SkinV2Fill ForMode(GameMode mode) => mode switch
        {
            GameMode.Keys4 => FourKeys,
            GameMode.Keys7 => SevenKeys,
            _ => MixedKeys
        };
    }
}

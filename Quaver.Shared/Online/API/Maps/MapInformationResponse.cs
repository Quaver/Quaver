using Newtonsoft.Json;
using Quaver.API.Enums;

namespace Quaver.Shared.Online.API.Maps
{
    public class MapInformationResponse
    {
        [JsonProperty("status")]
        public int Status { get; set; }

        [JsonProperty("map")]
        public MapInformationResponseMap Map { get; set; } = null!;
    }

    public class MapInformationResponseMap
    {
        [JsonProperty("id")]
        public int Id { get; set; }

        [JsonProperty("mapset_id")]
        public int MapsetId { get; set; }

        [JsonProperty("md5")]
        public string Md5 { get; set; } = null!;

        [JsonProperty("alternative_md5")]
        public string AlternativeMd5 { get; set; } = null!;

        [JsonProperty("creator_id")]
        public int CreatorId { get; set; }

        [JsonProperty("creator_username")]
        public string CreatorUsername { get; set; } = null!;

        [JsonProperty("game_mode")]
        public GameMode GameMode { get; set; }

        [JsonProperty("ranked_status")]
        public RankedStatus RankedStatus { get; set; }

        [JsonProperty("artist")]
        public string Artist { get; set; } = null!;

        [JsonProperty("title")]
        public string Title { get; set; } = null!;

        [JsonProperty("source")]
        public string Source { get; set; } = null!;

        [JsonProperty("tags")]
        public string Tags { get; set; } = null!;

        [JsonProperty("description")]
        public string Description { get; set; } = null!;

        [JsonProperty("difficulty_name")]
        public string DifficultyName { get; set; } = null!;
    }
}
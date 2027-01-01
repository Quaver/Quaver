using System.Collections.Generic;
using Newtonsoft.Json;

namespace Quaver.Shared.Online.API.MapsetSearch
{
    public class APIResponseMapsetSearch
    {
        [JsonProperty("total")]
        public long Total { get; set; }

        [JsonProperty("mapsets")]
        public List<DownloadableMapset> Mapsets { get; set; } = null!;

        [JsonIgnore]
        public bool RequestFailed { get; set; }
    }
}
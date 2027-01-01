using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json;

namespace Quaver.Shared.Online.API.News
{
    public class APIResponseNewsFeed
    {
        [JsonProperty("code")]
        public int Code { get; set; }

        [JsonProperty("items")]
        public List<NewsFeedItem> Items { get; set; } = null!;

        [JsonIgnore]
        public Texture2D RecentPostBanner { get; set; } = null!;
    }

    public class NewsFeedItem
    {
        [JsonProperty("id")]
        public string Id { get; set; } = null!;

        [JsonProperty("title")]
        public string Title { get; set; } = null!;

        [JsonProperty("author")]
        public string Author { get; set; } = null!;

        [JsonProperty("short_text")]
        public string ShortText { get; set; } = null!;

        [JsonProperty("url")]
        public string Url { get; set; } = null!;

        [JsonProperty("image")]
        public string Image { get; set; } = null!;

        [JsonProperty("ingame_thumbnail")]
        public string IngameThumbnail { get; set; } = null!;

        [JsonProperty("website_v2_thumbnail")]
        public string WebsiteThumbnail { get; set; } = null!;

        [JsonProperty("date_published")]
        public DateTime DatePublished { get; set; }

        [JsonProperty("date_modified")]
        public DateTime DateModified { get; set; }
    }
}

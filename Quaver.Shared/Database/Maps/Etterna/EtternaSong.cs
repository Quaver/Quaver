using SQLite;

namespace Quaver.Shared.Database.Maps.Etterna
{
    [Table("songs")]
    public class EtternaSong
    {
        [PrimaryKey]
        [AutoIncrement]
        public int Id { get; set; }

        [Column("VERSION")]
        public double Version { get; set; }

        [Column("TITLE")]
        public string Title { get; set; } = null!;

        [Column("SUBTITLE")]
        public string Subtitle { get; set; } = null!;

        [Column("ARTIST")]
        public string Artist { get; set; } = null!;

        [Column("TITLETRANSLIT")]
        public string TitleTranslit { get; set; } = null!;

        [Column("SUBTITLETRANSLIT")]
        public string SubtitleTranslit { get; set; } = null!;

        [Column("ARTISTTRANSLIT")]
        public string ArtistTranslit { get; set; } = null!;

        [Column("GENRE")]
        public string Genre { get; set; } = null!;

        [Column("ORIGIN")]
        public string Origin { get; set; } = null!;

        [Column("CREDIT")]
        public string Credit { get; set; } = null!;

        [Column("BANNERPATH")]
        public string BannerPath { get; set; } = null!;

        [Column("BACKGROUNDPATH")]
        public string BackgroundPath { get; set; } = null!;

        [Column("MUSICPATH")]
        public string MusicPath { get; set; } = null!;

        [Column("SAMPLESTART")]
        public float SampleStart { get; set; }

        [Column("DISPLAYBPMMIN")]
        public float DisplayBPMMin { get; set; }

        [Column("SONGFILENAME")]
        public string SongFileName { get; set; } = null!;

        [Column("MUSICLENGTH")]
        public double MusicLength { get; set; }
    }
}
using SQLite;

namespace Quaver.Shared.Database.Maps.Etterna
{
    [Table("steps")]
    public class EtternaStep
    {
        [Column("STEPSTYPE")]
        public string StepsType { get; set; } = null!;

        [Column("CHARTKEY")]
        public string ChartKey { get; set; } = null!;

        [Column("DIFFICULTY")]
        public StepManiaDifficulty Difficulty { get; set; }

        [Column("CREDIT")]
        public string Credit { get; set; } = null!;

        [Column("STEPFILENAME")]
        public string StepFileName { get; set; } = null!;
    }
}
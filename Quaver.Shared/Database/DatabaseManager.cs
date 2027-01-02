using System;
using Quaver.Shared.Config;
using SQLite;
using Wobble.Logging;

namespace Quaver.Shared.Database
{
    public class DatabaseManager
    {
        /// <summary>
        ///     The path of the local database
        /// </summary>
        public static readonly string DatabasePath = ConfigManager.GameDirectory + "/quaver.db";

        /// <summary>
        /// </summary>
        public static SQLiteConnection Connection { get; private set; } = null!;

        /// <summary>
        /// </summary>
        public static void Initialize()
        {
            Connection = new SQLiteConnection(DatabasePath)
            {
                BusyTimeout = TimeSpan.FromSeconds(5)
            };

            try
            {
                // Ensure databases previously opened with WAL mode are switched back to SQLite's default DELETE mode.
                Connection.ExecuteScalar<string>("PRAGMA journal_mode = DELETE;");
            }
            catch (Exception e)
            {
                Logger.Warning($"Failed to reset SQLite journal mode to DELETE: {e.Message}", LogType.Runtime);
            }
        }
    }
}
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
        public static SQLiteConnection Connection { get; private set; }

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
                Connection.EnableWriteAheadLogging();
                Connection.Execute("PRAGMA synchronous = NORMAL;");
            }
            catch (Exception e)
            {
                Logger.Warning($"Failed to enable SQLite WAL mode; continuing with default journal mode: {e.Message}", LogType.Runtime);
            }
        }

        /// <summary>
        ///     Cleanly closes the SQLite connection so WAL changes are checkpointed on shutdown.
        /// </summary>
        public static void Close()
        {
            var connection = Connection;
            if (connection == null)
                return;

            Connection = null;

            try
            {
                connection.Close();
                connection.Dispose();
            }
            catch (Exception e)
            {
                Logger.Warning($"Failed to close SQLite connection cleanly: {e.Message}", LogType.Runtime);
            }
        }
    }
}
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FlipRoom.EditorTools
{
    /// <summary>
    /// Unity keeps backups of open scenes in Temp/__Backupscenes and deletes them at the very end
    /// of a normal shutdown. If the editor hangs while closing and gets killed, they stay behind
    /// and the next start asks "Recovering Scene Backups". By the time the quitting event fires,
    /// Unity has already asked to save modified scenes, so the backups are no longer needed:
    /// delete them here, early in the shutdown.
    /// </summary>
    [InitializeOnLoad]
    internal static class SceneBackupCleaner
    {
        static SceneBackupCleaner()
        {
            EditorApplication.quitting += DeleteBackups;
        }

        private static void DeleteBackups()
        {
            try
            {
                string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Temp", "__Backupscenes");
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
            catch (IOException) { }
            catch (System.UnauthorizedAccessException) { }
        }
    }
}

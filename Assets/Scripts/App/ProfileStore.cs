using System;
using System.IO;
using Treadmill.Core.Profiles;
using Treadmill.Core.Workout;
using UnityEngine;

namespace Treadmill.App
{
    /// <summary>
    /// Saves the hikers and their hike history to profiles.json in the app's own
    /// storage (backed up with the iPad). The first launch makes two hikers and
    /// moves the old single-user settings into the first one.
    /// </summary>
    public static class ProfileStore
    {
        public const string FirstName = "Mitch";
        public const string SecondName = "Hiker 2";

        static string PathOf { get { return Path.Combine(Application.persistentDataPath, "profiles.json"); } }

        public static ProfileBook Load()
        {
            ProfileBook book = null;
            string path = PathOf;
            try
            {
                if (File.Exists(path)) book = JsonUtility.FromJson<ProfileBook>(File.ReadAllText(path));
            }
            catch (Exception e)
            {
                Debug.LogWarning("Could not read " + path + ": " + e.Message);
                // Keep the unreadable file for rescue instead of overwriting it with a fresh book.
                try { File.Copy(path, path + ".broken-" + DateTime.Now.ToString("yyyyMMddHHmmss"), true); } catch (Exception) { }
            }

            if (book == null)
            {
                book = ProfileBook.Create(FirstName, SecondName);
                UserProfile first = book.Profiles[0];
                // Settings the app kept before there were profiles.
                first.MaxHeartRate = PlayerPrefs.GetInt("maxHeartRate", first.MaxHeartRate);
                first.WeightKg = PlayerPrefs.GetFloat("weightKg", (float)WorkoutSession.DefaultWeightKg);
                book.Sanitize(FirstName);
                Save(book);
                return book;
            }
            book.Sanitize(FirstName);
            return book;
        }

        /// <summary>Writes the whole book; a crash mid-write leaves the old file in place.</summary>
        public static void Save(ProfileBook book)
        {
            string path = PathOf, temp = path + ".tmp";
            try
            {
                File.WriteAllText(temp, JsonUtility.ToJson(book));
                if (!File.Exists(path)) File.Move(temp, path);
                else
                {
                    try { File.Replace(temp, path, null); }
                    catch (PlatformNotSupportedException)
                    {
                        File.Copy(temp, path, true);
                        File.Delete(temp);
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("Could not save " + path + ": " + e.Message);
            }
        }
    }
}

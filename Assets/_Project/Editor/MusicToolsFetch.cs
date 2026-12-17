using System;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using ModernDrone.Core;
using UnityEditor;
using UnityEngine;

namespace ModernDrone.Editor
{
    /// <summary>
    /// Puts yt-dlp and ffmpeg into StreamingAssets/Tools so the radio on the workbench plays with nothing installed
    /// on the player's machine. Both are downloaded, never committed (see .gitignore): the binaries are large and
    /// they go stale, so a build fetches whatever is current.
    ///
    /// yt-dlp is public domain (Unlicense). ffmpeg comes from BtbN's LGPL build, not a GPL one: that keeps the game
    /// free of GPL obligations, and the LGPL is met by shipping the licence text beside an unmodified executable the
    /// player can replace. Both licences and the exact source are written next to the binaries.
    /// </summary>
    public static class MusicToolsFetch
    {
        const string YtDlpUrl = "https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe";
        const string YtDlpLicenseUrl = "https://raw.githubusercontent.com/yt-dlp/yt-dlp/master/LICENSE";
        const string FfmpegUrl = "https://github.com/BtbN/FFmpeg-Builds/releases/download/latest/ffmpeg-master-latest-win64-lgpl.zip";
        const string FfmpegSourceUrl = "https://github.com/BtbN/FFmpeg-Builds";

        public static string Directory => Path.Combine(Application.streamingAssetsPath, MusicTools.Folder);
        static string YtDlp => Path.Combine(Directory, MusicTools.YtDlpName);
        static string Ffmpeg => Path.Combine(Directory, MusicTools.FfmpegName);

        public static bool Present => File.Exists(YtDlp) && File.Exists(Ffmpeg);

        [MenuItem("Modern Drone/Setup/Fetch Music Tools")]
        public static void FetchMenu()
        {
            if (Ensure(true)) EditorUtility.DisplayDialog("Modern Drone", "yt-dlp и ffmpeg лежат в StreamingAssets/Tools.", "OK");
        }

        /// <summary>Downloads whatever is missing. Returns true when both tools are in place.</summary>
        public static bool Ensure(bool force = false)
        {
            if (!force && Present) return true;
            System.IO.Directory.CreateDirectory(Directory);
            try
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(20) };
                if (force || !File.Exists(YtDlp))
                {
                    Report("yt-dlp", 0.05f);
                    File.WriteAllBytes(YtDlp, http.GetByteArrayAsync(YtDlpUrl).Result);
                    File.WriteAllText(Path.Combine(Directory, "LICENSE-yt-dlp.txt"),
                        http.GetStringAsync(YtDlpLicenseUrl).Result);
                }
                if (force || !File.Exists(Ffmpeg))
                {
                    Report("ffmpeg", 0.4f);
                    string zip = Path.Combine(Path.GetTempPath(), "modern-drone-ffmpeg-lgpl.zip");
                    File.WriteAllBytes(zip, http.GetByteArrayAsync(FfmpegUrl).Result);
                    Report("ffmpeg", 0.85f);
                    ExtractFfmpeg(zip);
                    File.Delete(zip);
                }
            }
            catch (Exception e)
            {
                EditorUtility.ClearProgressBar();
                Debug.LogError($"[ModernDrone] Music tools could not be fetched: {e.Message}");
                return false;
            }
            EditorUtility.ClearProgressBar();
            File.WriteAllText(Path.Combine(Directory, "README.txt"),
                "Инструменты для радио на верстаке. Скачиваются скриптом Editor/MusicToolsFetch.cs, в git не хранятся.\n\n" +
                $"yt-dlp — общественное достояние (Unlicense): {YtDlpUrl}\n" +
                $"ffmpeg — сборка LGPL-3.0 без GPL-кода: {FfmpegUrl}\n" +
                $"Исходный код этой сборки ffmpeg: {FfmpegSourceUrl}\n\n" +
                "Оба файла не изменены и запускаются как отдельные программы. Их можно заменить своими копиями.\n");
            AssetDatabase.Refresh();
            return Present;
        }

        /// <summary>Only bin/ffmpeg.exe and the licence: ffplay and ffprobe add 280 MB the game never calls.</summary>
        static void ExtractFfmpeg(string zip)
        {
            using var archive = ZipFile.OpenRead(zip);
            foreach (var entry in archive.Entries)
            {
                string name = Path.GetFileName(entry.FullName);
                if (name.Equals(MusicTools.FfmpegName, StringComparison.OrdinalIgnoreCase))
                    entry.ExtractToFile(Ffmpeg, true);
                else if (name.Equals("LICENSE.txt", StringComparison.OrdinalIgnoreCase))
                    entry.ExtractToFile(Path.Combine(Directory, "LICENSE-ffmpeg.txt"), true);
            }
        }

        static void Report(string what, float progress)
        {
            if (!Application.isBatchMode) EditorUtility.DisplayProgressBar("Modern Drone", $"Загрузка {what}…", progress);
            else Debug.Log($"[ModernDrone] Fetching {what}…");
        }
    }
}

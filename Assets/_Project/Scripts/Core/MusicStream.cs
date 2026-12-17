using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace ModernDrone.Core
{
    /// <summary>
    /// One song played straight off the network, with nothing kept on disk. yt-dlp writes the container it fetched
    /// to its standard output, ffmpeg turns that into bare float samples, and a reader thread fills a ring the
    /// audio thread empties. Both programs ship with the game (StreamingAssets/Tools).
    ///
    /// ffmpeg is in the chain because Unity decodes MP3, Ogg Vorbis and WAV and nothing else, while YouTube serves
    /// Opus and AAC (https://docs.unity3d.com/ScriptReference/AudioType.html).
    /// </summary>
    public sealed class MusicStream : IDisposable
    {
        const int ChunkBytes = 1 << 16;

        readonly PcmRing _ring;
        readonly int _prebuffer;
        readonly List<Process> _processes = new();
        readonly StringBuilder _errors = new();
        Thread _pump, _reader;
        volatile bool _done;      // nothing more will arrive
        volatile bool _disposed;
        volatile string _error;

        /// <summary>Samples held back before the first note, so a slow start is silence rather than stutter.</summary>
        public MusicStream(string ytDlp, string ffmpeg, string searchPath, string videoId,
                           int sampleRate, int channels, float bufferSeconds = 6f, float prebufferSeconds = 1.5f)
        {
            int frame = Math.Max(1, sampleRate * channels);
            _ring = new PcmRing((int)(frame * Math.Max(1f, bufferSeconds)));
            _prebuffer = (int)(frame * Math.Max(0.1f, prebufferSeconds));
            try
            {
                var fetch = Start(ytDlp, YtDlpPlaylist.StreamArguments(videoId), searchPath, stdin: false);
                var decode = Start(ffmpeg, FfmpegDecode.Arguments(sampleRate, channels), searchPath, stdin: true);
                _pump = Run("music-fetch", () => Pump(fetch, decode));
                _reader = Run("music-decode", () => ReadSamples(decode));
            }
            catch (Exception e)
            {
                _error = e.Message;
                _done = true;
            }
        }

        /// <summary>Enough sound in hand to start, or no more coming.</summary>
        public bool Ready => _error == null && (_done || _ring.Count >= _prebuffer);

        /// <summary>The song is over: the programs finished and the ring has been emptied.</summary>
        public bool Ended => _done && _ring.Count == 0;

        /// <summary>Why it stopped, or null while all is well.</summary>
        public string Error => _error;

        /// <summary>Called on the audio thread: it takes what is there and never waits.</summary>
        public int Read(float[] data) => _ring.Read(data);

        // ---- the two programs

        Process Start(string exe, string arguments, string searchPath, bool stdin)
        {
            var info = new ProcessStartInfo(exe, arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                RedirectStandardInput = stdin,
            };
            // Standard output carries audio, not text, so no encoding is set on it: it is read as bytes.
            foreach (var key in info.EnvironmentVariables.Keys.Cast<string>().ToList())
                if (string.Equals(key, "PATH", StringComparison.OrdinalIgnoreCase)) info.EnvironmentVariables.Remove(key);
            info.EnvironmentVariables["PATH"] = searchPath;
            var process = new Process { StartInfo = info };
            process.Start();
            _processes.Add(process);
            Run("music-errors", () => Collect(process));
            return process;
        }

        Thread Run(string name, Action body)
        {
            var thread = new Thread(() =>
            {
                try { body(); }
                catch (Exception e) { if (!_disposed) _error ??= e.Message; }
            }) { IsBackground = true, Name = name };
            thread.Start();
            return thread;
        }

        void Collect(Process process)
        {
            string line;
            while ((line = process.StandardError.ReadLine()) != null)
                lock (_errors) if (_errors.Length < 2000) _errors.AppendLine(line);
        }

        /// <summary>Carries the container from one program to the other; .NET cannot join two pipes directly.</summary>
        void Pump(Process from, Process to)
        {
            var buffer = new byte[ChunkBytes];
            try
            {
                int read;
                while (!_disposed && (read = from.StandardOutput.BaseStream.Read(buffer, 0, buffer.Length)) > 0)
                    to.StandardInput.BaseStream.Write(buffer, 0, read);
            }
            catch (IOException) { /* ffmpeg closed first: the song was skipped */ }
            finally
            {
                try { to.StandardInput.Close(); } catch (IOException) { }
            }
        }

        void ReadSamples(Process decode)
        {
            var bytes = new byte[ChunkBytes];
            var samples = new float[ChunkBytes / sizeof(float)];
            var stream = decode.StandardOutput.BaseStream;
            int carried = 0;
            while (!_disposed)
            {
                int read = stream.Read(bytes, carried, bytes.Length - carried);
                if (read <= 0) break;
                int have = carried + read;
                int whole = have / sizeof(float);
                // f32le is what the machine itself uses, so the bytes are the samples.
                Buffer.BlockCopy(bytes, 0, samples, 0, whole * sizeof(float));
                int written = 0;
                while (written < whole && !_disposed)
                {
                    written += _ring.Write(samples, written, whole - written);
                    if (written < whole) Thread.Sleep(5);  // the ring is full: let the song play on
                }
                carried = have - whole * sizeof(float);
                if (carried > 0) Buffer.BlockCopy(bytes, whole * sizeof(float), bytes, 0, carried);
            }
            if (!_disposed && _error == null && !Drained(decode)) _error = LastError();
            _done = true;
        }

        /// <summary>A clean finish: ffmpeg left of its own accord with nothing to complain about.</summary>
        bool Drained(Process decode)
        {
            if (!decode.WaitForExit(5000)) return false;
            return decode.ExitCode == 0;
        }

        string LastError()
        {
            lock (_errors)
            {
                var lines = _errors.ToString().Split('\n').Where(l => l.Trim().Length > 0).ToArray();
                return lines.Length > 0 ? lines[lines.Length - 1].Trim() : "поток оборвался";
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _done = true;
            foreach (var process in _processes)
            {
                try { if (!process.HasExited) process.Kill(); } catch (Exception) { }
                try { process.Dispose(); } catch (Exception) { }
            }
            _processes.Clear();
            _ring.Clear();
        }
    }
}

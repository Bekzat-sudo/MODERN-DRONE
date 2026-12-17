using System;
using System.Threading;

namespace ModernDrone.Core
{
    /// <summary>
    /// A ring of PCM samples between the thread that decodes a song and the audio thread that plays it.
    /// Plain C# with no engine types, so the rules can be unit-tested.
    ///
    /// One writer and one reader only. Each owns its own index and touches the other's not at all, so neither ever
    /// waits on the other: the audio thread must never block on a lock held by a thread waiting on a socket.
    /// </summary>
    public sealed class PcmRing
    {
        readonly float[] _buffer;
        int _head;   // where the writer puts the next sample
        int _tail;   // where the reader takes the next one
        int _count;  // samples held, the one number both threads touch

        public PcmRing(int capacity)
        {
            if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            _buffer = new float[capacity];
        }

        public int Capacity => _buffer.Length;
        public int Count => Volatile.Read(ref _count);
        public int Free => Capacity - Count;

        /// <summary>Writes what fits and returns how many samples that was: a full ring holds the decoder back.</summary>
        public int Write(float[] source, int offset, int count)
        {
            int n = Math.Min(count, Free);
            for (int i = 0; i < n; i++)
            {
                _buffer[_head] = source[offset + i];
                if (++_head == _buffer.Length) _head = 0;
            }
            Interlocked.Add(ref _count, n);
            return n;
        }

        /// <summary>
        /// Fills the whole of <paramref name="destination"/> and returns how much of it was real sound. A short
        /// read is silence rather than a gap of old samples: an underrun should be heard as a pause, not a buzz.
        /// </summary>
        public int Read(float[] destination)
        {
            int n = Math.Min(destination.Length, Count);
            for (int i = 0; i < n; i++)
            {
                destination[i] = _buffer[_tail];
                if (++_tail == _buffer.Length) _tail = 0;
            }
            for (int i = n; i < destination.Length; i++) destination[i] = 0f;
            Interlocked.Add(ref _count, -n);
            return n;
        }

        /// <summary>Drops everything held, for when the song is skipped.</summary>
        public void Clear()
        {
            _head = _tail = 0;
            Interlocked.Exchange(ref _count, 0);
        }
    }
}

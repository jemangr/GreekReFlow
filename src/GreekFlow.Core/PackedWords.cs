using System.IO.MemoryMappedFiles;
using System.Text;

// GreekReFlow for iPhone
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Core
{
    /// <summary>
    /// The big Greek word list as a ready-made index in a file. The file is mapped, not read: the system brings in
    /// only the pages a lookup touches and can drop them again, so the 830,000 words don't count as the app's memory.
    /// </summary>
    /// <remarks>
    /// Little-endian: the magic number, then for each of the two indexes its number of entries, distinct keys, key bytes,
    /// word bytes and letters; the letters (UTF-16, in order); where each key and each word starts; the keys and
    /// the words, a byte per letter. Letters are numbered in order, so comparing bytes compares the words.
    /// </remarks>
    public static class PackedWords
    {
        private const int Magic = 0x31574647; // "GFW1"

        /// <summary>Writes the file for the words embedded in this assembly.</summary>
        public static void Write(string path)
        {
            (IPhoneticIndex greek, IPhoneticIndex capitalizedOnly) = GreeklishConverter.LoadEmbedded().Indexes;
            using BinaryWriter writer = new BinaryWriter(File.Create(path));
            writer.Write(Magic);
            WriteIndex(writer, (PhoneticIndex)greek);
            WriteIndex(writer, (PhoneticIndex)capitalizedOnly);
        }

        private static void WriteIndex(BinaryWriter writer, PhoneticIndex index)
        {
            List<(string Key, string Word)> entries = index.Entries().ToList();
            char[] letters = entries.SelectMany(entry => entry.Key + entry.Word).Distinct().Order().ToArray();
            if (letters.Length > 256) throw new InvalidOperationException("Too many different letters for one byte each.");
            // An even number of letters keeps the numbers after them aligned.
            char[] stored = letters.Length % 2 == 0 ? letters : letters.Append('\uFFFF').ToArray();

            writer.Write(entries.Count);
            writer.Write(index.KeyCount);
            writer.Write(entries.Sum(entry => entry.Key.Length));
            writer.Write(entries.Sum(entry => entry.Word.Length));
            writer.Write(stored.Length);
            foreach (char letter in stored) writer.Write((ushort)letter);
            WriteStarts(writer, entries.Select(entry => entry.Key));
            WriteStarts(writer, entries.Select(entry => entry.Word));
            foreach ((string key, _) in entries) WriteLetters(writer, letters, key);
            foreach ((_, string word) in entries) WriteLetters(writer, letters, word);
            while (writer.BaseStream.Position % 4 != 0) writer.Write((byte)0);
        }

        private static void WriteStarts(BinaryWriter writer, IEnumerable<string> texts)
        {
            int position = 0;
            writer.Write(position);
            foreach (string text in texts) writer.Write(position += text.Length);
        }

        private static void WriteLetters(BinaryWriter writer, char[] letters, string text)
        {
            foreach (char c in text) writer.Write((byte)Array.BinarySearch(letters, c));
        }

        internal static (IPhoneticIndex Greek, IPhoneticIndex CapitalizedOnly) Open(string path)
        {
            MappedFile file = new MappedFile(path);
            if (file.Length < 4 || file.Read<int>(0, 1)[0] != Magic) throw new InvalidDataException("Not a word index: " + path);
            long position = 4;
            MappedIndex greek = new MappedIndex(file, ref position);
            MappedIndex capitalizedOnly = new MappedIndex(file, ref position);
            return (greek, capitalizedOnly);
        }

        private sealed unsafe class MappedFile
        {
            private readonly MemoryMappedViewAccessor _view; // keeps the pointer valid
            private readonly byte* _start;

            public long Length { get; }

            public MappedFile(string path)
            {
                Length = new FileInfo(path).Length;
                using MemoryMappedFile file = MemoryMappedFile.CreateFromFile(path, FileMode.Open, null, 0, MemoryMappedFileAccess.Read);
                _view = file.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
                _view.SafeMemoryMappedViewHandle.AcquirePointer(ref _start);
            }

            public ReadOnlySpan<T> Read<T>(long position, int count) where T : unmanaged
            {
                if (position < 0 || count < 0 || position + (long)count * sizeof(T) > Length)
                    throw new InvalidDataException("The word index is cut short.");
                return new ReadOnlySpan<T>(_start + position, count);
            }
        }

        private sealed class MappedIndex : IPhoneticIndex
        {
            private readonly MappedFile _file;
            private readonly int _entries, _keyLength, _wordLength;
            private readonly char[] _letters;
            private readonly long _keyStarts, _wordStarts, _keys, _words;

            public int KeyCount { get; }

            public MappedIndex(MappedFile file, ref long position)
            {
                _file = file;
                ReadOnlySpan<int> header = file.Read<int>(position, 5);
                (_entries, KeyCount, _keyLength, _wordLength) = (header[0], header[1], header[2], header[3]);
                position += 20;
                _letters = file.Read<char>(position, header[4]).ToArray();
                position += header[4] * 2L;
                _keyStarts = position;
                _wordStarts = _keyStarts + (_entries + 1) * 4L;
                _keys = _wordStarts + (_entries + 1) * 4L;
                _words = _keys + _keyLength;
                position = (_words + _wordLength + 3) / 4 * 4;
                file.Read<byte>(_words, _wordLength); // checks that all of it is there
            }

            public bool ContainsKey(string key) => FindFirst(key) >= 0;

            public List<string> WordsFor(string key)
            {
                List<string> result = new List<string>();
                int first = FindFirst(key);
                if (first < 0) return result;
                ReadOnlySpan<byte> wanted = Text(_keyStarts, _keys, _keyLength, first);
                for (int i = first; i < _entries && Text(_keyStarts, _keys, _keyLength, i).SequenceEqual(wanted); i++)
                {
                    StringBuilder word = new StringBuilder();
                    foreach (byte letter in Text(_wordStarts, _words, _wordLength, i)) word.Append(_letters[letter]);
                    result.Add(word.ToString());
                }
                return result;
            }

            private ReadOnlySpan<byte> Text(long starts, long texts, int length, int entry)
            {
                ReadOnlySpan<int> ends = _file.Read<int>(starts + entry * 4L, 2);
                return _file.Read<byte>(texts, length)[ends[0]..ends[1]];
            }

            /// <summary>Index of the first entry with this key, or -1.</summary>
            private int FindFirst(string key)
            {
                Span<byte> wanted = key.Length <= 128 ? stackalloc byte[key.Length] : new byte[key.Length];
                for (int i = 0; i < key.Length; i++)
                {
                    int letter = Array.BinarySearch(_letters, key[i]);
                    if (letter < 0) return -1;
                    wanted[i] = (byte)letter;
                }

                int low = 0, high = _entries;
                while (low < high)
                {
                    int mid = (low + high) >>> 1;
                    if (Text(_keyStarts, _keys, _keyLength, mid).SequenceCompareTo(wanted) < 0) low = mid + 1;
                    else high = mid;
                }
                return low < _entries && Text(_keyStarts, _keys, _keyLength, low).SequenceEqual(wanted) ? low : -1;
            }
        }
    }
}

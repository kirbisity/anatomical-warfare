// A story's save on the disk, so that a write cut off (the power gone, the game killed) never costs the night: the text is sealed with its
// length, written to a second file and swapped in; the save before it is kept beside it. A file that is not whole is not read: the one
// before it is, and where neither reads the caller is told that a night was there and is lost. Both stories keep their nights by it.
using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace Hacs.Story
{
    /// <summary>What the disk holds of a night: its text where one reads; <see cref="Older"/> where that is the save before the last; <see cref="Lost"/> where files are there and none reads.</summary>
    public struct StoryKept
    {
        public string Text;
        public bool Older;
        public bool Lost;
    }

    public static class StorySaveFile
    {
        private const string Tail = "\n{\"kind\": \"story-kept\", \"length\": ";

        /// <summary>The save before the last, kept beside it.</summary>
        public static string Before(string path) => path + ".last";

        /// <summary>The file a save is written to before it is swapped in.</summary>
        public static string Next(string path) => path + ".new";

        /// <summary>The text with its seal: its own length on a last line, so a file cut anywhere is known.</summary>
        public static string Sealed(string text) => text + Tail + text.Length.ToString(CultureInfo.InvariantCulture) + "}\n";

        /// <summary>
        /// A file's text without its seal, or null where it is not whole. A file with no seal at all (written before there was one) is taken
        /// only where <paramref name="reads"/> says it reads; a sealed one must pass it too where it is given.
        /// </summary>
        public static string Opened(string file, Func<string, bool> reads = null)
        {
            if (string.IsNullOrEmpty(file)) return null;
            string text = null;
            int tail = file.LastIndexOf(Tail, StringComparison.Ordinal);
            if (tail >= 0 && file.EndsWith("}\n", StringComparison.Ordinal))
            {
                string count = file.Substring(tail + Tail.Length, file.Length - 2 - tail - Tail.Length);
                if (int.TryParse(count, NumberStyles.None, CultureInfo.InvariantCulture, out int length) && length == tail) text = file.Substring(0, tail);
            }
            else if (tail < 0 && reads != null) text = file;
            if (text == null) return null;
            return reads == null || reads(text) ? text : null;
        }

        private static string Whole(string path, Func<string, bool> reads)
        {
            try { return File.Exists(path) ? Opened(File.ReadAllText(path, Encoding.UTF8), reads) : null; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        /// <summary>Writes a save: to the second file, down to the disk, then swapped in. The save it replaces stays as the one before, unless it was itself broken (a broken file never takes the good one's place).</summary>
        public static void Write(string path, string text, Func<string, bool> reads = null)
        {
            string next = Next(path);
            byte[] bytes = new UTF8Encoding(false).GetBytes(Sealed(text));
            using (var stream = new FileStream(next, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
            if (!File.Exists(path)) { File.Move(next, path); return; }
            if (Whole(path, reads) != null) { File.Replace(next, path, Before(path)); return; }
            File.Delete(path);
            File.Move(next, path);
        }

        /// <summary>Reads a night: the last save where it is whole, else the one before it; lost where files are there and neither reads.</summary>
        public static StoryKept Read(string path, Func<string, bool> reads = null)
        {
            string text = Whole(path, reads);
            if (text != null) return new StoryKept { Text = text };
            text = Whole(Before(path), reads);
            if (text != null) return new StoryKept { Text = text, Older = true };
            return new StoryKept { Lost = File.Exists(path) || File.Exists(Before(path)) };
        }

        /// <summary>The night is forgotten: every file of it.</summary>
        public static void Forget(string path)
        {
            foreach (string file in new[] { path, Before(path), Next(path) })
                if (File.Exists(file)) File.Delete(file);
        }
    }
}

using System;
using System.IO;
using NUnit.Framework;

namespace Hacs.Story.Tests
{
    /// <summary>
    /// A night kept on the disk outlives a write cut off in the middle (the power gone, the game killed): the save before it is read, a broken
    /// file never takes the good one's place, and where nothing reads the caller is told a night was there and is lost.
    /// </summary>
    public class StorySaveFileTests
    {
        private static string Folder()
        {
            string folder = Path.Combine(Path.GetTempPath(), "hacs-story-save-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            return folder;
        }

        private static void Cut(string file)
        {
            byte[] all = File.ReadAllBytes(file);
            byte[] half = new byte[all.Length / 2];
            Array.Copy(all, half, half.Length);
            File.WriteAllBytes(file, half);
        }

        private static string[] TwoSaves()
        {
            StoryLevel level = StoryLevel.Load(StoryFiles.Content, "yard");
            StoryRun run = StoryRun.Begin(level);
            string first = run.Save();
            run.Facts.Deaths++;
            string second = run.Save();
            Assert.That(second, Is.Not.EqualTo(first));
            return new[] { first, second };
        }

        [Test]
        public void AFileCutInTheMiddleFallsBackToTheSaveBeforeIt()
        {
            string folder = Folder();
            try
            {
                string path = Path.Combine(folder, "story-yard.json");
                string[] saves = TwoSaves();
                StorySaveFile.Write(path, saves[0], StoryRun.Reads);
                Assert.That(StorySaveFile.Read(path, StoryRun.Reads).Text, Is.EqualTo(saves[0]));
                StorySaveFile.Write(path, saves[1], StoryRun.Reads);
                StoryKept whole = StorySaveFile.Read(path, StoryRun.Reads);
                Assert.That(whole.Text, Is.EqualTo(saves[1]));
                Assert.That(whole.Older, Is.False);
                Assert.That(File.Exists(StorySaveFile.Next(path)), Is.False, "the second file is swapped in, not left");

                Cut(path);
                StoryKept kept = StorySaveFile.Read(path, StoryRun.Reads);
                Assert.That(kept.Text, Is.EqualTo(saves[0]), "the save before the last is read");
                Assert.That(kept.Older, Is.True);
                Assert.That(kept.Lost, Is.False);
                Assert.That(StoryRun.Load(StoryLevel.Load(StoryFiles.Content, "yard"), kept.Text).Facts.Deaths, Is.EqualTo(0));

                // The next rest writes over the broken file; the good one stays the one before.
                StorySaveFile.Write(path, saves[1], StoryRun.Reads);
                Assert.That(StorySaveFile.Read(path, StoryRun.Reads).Text, Is.EqualTo(saves[1]));
                Assert.That(StorySaveFile.Opened(File.ReadAllText(StorySaveFile.Before(path)), StoryRun.Reads), Is.EqualTo(saves[0]));
            }
            finally { Directory.Delete(folder, true); }
        }

        [Test]
        public void WhereNeitherReadsTheNightIsLostAndSaidSo()
        {
            string folder = Folder();
            try
            {
                string path = Path.Combine(folder, "story-yard.json");
                Assert.That(StorySaveFile.Read(path, StoryRun.Reads).Lost, Is.False, "no file: no night, none lost");
                string[] saves = TwoSaves();
                StorySaveFile.Write(path, saves[0], StoryRun.Reads);
                StorySaveFile.Write(path, saves[1], StoryRun.Reads);
                Cut(path);
                Cut(StorySaveFile.Before(path));
                StoryKept kept = StorySaveFile.Read(path, StoryRun.Reads);
                Assert.That(kept.Text, Is.Null);
                Assert.That(kept.Lost, Is.True);
                StorySaveFile.Forget(path);
                Assert.That(Directory.GetFiles(folder), Is.Empty);
                Assert.That(StorySaveFile.Read(path, StoryRun.Reads).Lost, Is.False);
            }
            finally { Directory.Delete(folder, true); }
        }

        [Test]
        public void AWriteKilledBeforeTheSwapLeavesTheNightAsItWas()
        {
            string folder = Folder();
            try
            {
                string path = Path.Combine(folder, "story-yard.json");
                string[] saves = TwoSaves();
                StorySaveFile.Write(path, saves[0], StoryRun.Reads);
                string sealedNext = StorySaveFile.Sealed(saves[1]);
                File.WriteAllText(StorySaveFile.Next(path), sealedNext.Substring(0, sealedNext.Length / 2));
                StoryKept kept = StorySaveFile.Read(path, StoryRun.Reads);
                Assert.That(kept.Text, Is.EqualTo(saves[0]));
                Assert.That(kept.Older, Is.False);
                StorySaveFile.Write(path, saves[1], StoryRun.Reads);
                Assert.That(StorySaveFile.Read(path, StoryRun.Reads).Text, Is.EqualTo(saves[1]));
            }
            finally { Directory.Delete(folder, true); }
        }

        [Test]
        public void ASealIsItsLengthAndAnUnsealedFileIsTakenOnlyWhereItReads()
        {
            string[] saves = TwoSaves();
            string whole = StorySaveFile.Sealed(saves[0]);
            Assert.That(StorySaveFile.Opened(whole), Is.EqualTo(saves[0]));
            for (int cut = 1; cut < whole.Length; cut += Math.Max(1, whole.Length / 40))
                Assert.That(StorySaveFile.Opened(whole.Substring(0, cut)), Is.Null, "cut at " + cut);
            Assert.That(StorySaveFile.Opened(saves[0]), Is.Null, "no seal and nobody to say it reads");
            Assert.That(StorySaveFile.Opened(saves[0], StoryRun.Reads), Is.EqualTo(saves[0]), "a save of before the seal");
            Assert.That(StorySaveFile.Opened("half a line", StoryRun.Reads), Is.Null);
            Assert.That(StoryRun.Reads(null), Is.False);
        }
    }
}

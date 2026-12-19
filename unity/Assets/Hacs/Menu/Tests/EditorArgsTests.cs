using System;
using System.IO;
using Hacs.Prefs;
using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    /// <summary>The live bridge's args shim: the job's arguments packed and read back like a command line, the real command line when no job runs, a quit only recorded under a job.</summary>
    public class EditorArgsTests
    {
        [TearDown]
        public void Clear() => EditorArgs.End();

        [Test]
        public void JobArgumentsComeBackAfterTheProgramName()
        {
            string exit = Path.Combine(Path.GetTempPath(), "hacs-args-test-exit.txt");
            EditorArgs.Begin(new[] { "-uiFitOut", "C:/a b/out", "-uiFitSizes", "1920x1080" }, exit);
            Assert.That(EditorArgs.Bridged, Is.True);
            string[] args = EditorArgs.Get();
            Assert.That(args, Is.EqualTo(new[] { "Unity", "-uiFitOut", "C:/a b/out", "-uiFitSizes", "1920x1080" }));
            Assert.That(Array.IndexOf(args, "-uiFitSizes"), Is.EqualTo(3));
        }

        [Test]
        public void ANoArgumentJobIsStillAJobAndEndingItGivesTheRealCommandLine()
        {
            EditorArgs.Begin(new string[0], Path.Combine(Path.GetTempPath(), "hacs-args-test-exit.txt"));
            Assert.That(EditorArgs.Bridged, Is.True);
            Assert.That(EditorArgs.Get(), Is.EqualTo(new[] { "Unity" }));
            EditorArgs.End();
            Assert.That(EditorArgs.Bridged, Is.False);
            Assert.That(EditorArgs.Get(), Is.EqualTo(Environment.GetCommandLineArgs()));
        }

        [Test]
        public void AQuitUnderAJobIsWrittenDownNotDone()
        {
            string exit = Path.Combine(Path.GetTempPath(), "hacs-args-test-exit2.txt");
            EditorArgs.Begin(new[] { "-x" }, exit);
            Assert.That(EditorArgs.ExitCode(exit), Is.Null);
            EditorArgs.Exit(3);
            Assert.That(EditorArgs.ExitCode(exit), Is.EqualTo(3));
            File.Delete(exit);
        }
    }
}

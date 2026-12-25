// What the story's tests read: the content pack (stories/<id>/...), the simulation's tables and the fight AI's data, each loaded once.
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using System;
using System.IO;
using Hacs.Content;
using Hacs.Sim;
using Hacs.Sim.AI;

namespace Hacs.Story.Tests
{
    internal static class StoryFiles
    {
        private static readonly Lazy<DataFolder> ContentOnce = new Lazy<DataFolder>(DataFolder.Content);
        private static readonly Lazy<Tables> TablesOnce = new Lazy<Tables>(() => HacsPack.LoadTables(name => File.ReadAllText(Path.Combine(SimRoot, "Data", name))));
        private static readonly Lazy<AiData> AiOnce = new Lazy<AiData>(() => AiData.Load(name => File.ReadAllText(Path.Combine(SimRoot, "Data", name))));

        public static DataFolder Content => ContentOnce.Value;

        /// <summary>unity/Assets.</summary>
        public static string Assets => Path.GetFullPath(Path.Combine(Content.Root, "..", ".."));

        public static string SimRoot => Path.Combine(Assets, "Hacs", "Sim");

        public static string StoryRoot => Path.Combine(Assets, "Hacs", "Story");

        public static Tables Tables => TablesOnce.Value;

        public static AiData Ai => AiOnce.Value;
    }
}

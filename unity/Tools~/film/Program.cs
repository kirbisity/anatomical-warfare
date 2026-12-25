using System;
using System.Globalization;
using System.IO;
using Hacs.Game.Host;

string repo = Path.GetFullPath(args[0]), assets = Path.Combine(repo, "unity", "Assets"), film = Path.Combine(assets, "StreamingAssets", "Film");
Environment.SetEnvironmentVariable("HACS_CONTENT", Path.Combine(assets, "StreamingAssets", "Content"));
var data = new LiveHostData(name => File.ReadAllText(Path.Combine(assets, "Hacs", "Sim", "Data", name)), path => File.ReadAllText(Path.Combine(repo, "assets", path)));
Hacs.Player.DuelPick.Pick(data, "mingGuandao", "ronin", "pyongyang", 0, 2, int.Parse(args[1], CultureInfo.InvariantCulture),
    new[] { Path.Combine(film, "pyongyang-duel.txt"), Path.Combine(film, "pyongyang-take.txt") }, args[2], Console.WriteLine);

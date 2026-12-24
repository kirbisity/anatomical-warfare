// livesim.mjs's packets after a tick's steps (slice B4): feel (:341), look (:351, look.mjs lookPlayer), banner (:327), player (:366), status (:388),
// and the stop's recording (:422).
using System;
using System.Collections.Generic;
using System.Text;
using Hacs.Game.Frames;
using Hacs.Game.Tutorial;
using Hacs.Sim;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Game.Host
{
    public sealed partial class LiveHost
    {
        /// <summary>livesim.mjs:341 feelPacket: the world's new events as the page's pace and camera read them (feel.mjs feelRecord).</summary>
        private void FeelPacket(World world)
        {
            var list = new List<string>();
            for (; _bout.FeelSeen < world.Events.Count; _bout.FeelSeen++)
            {
                string record = HrplFeel.Record(_data.T, world.Events[_bout.FeelSeen]);
                if (record != null) list.Add(record);
            }
            if (list.Count > 0) TextPacket(LivePackets.Feel, "{\"events\":[" + string.Join(",", list) + "]}");
        }

        /// <summary>livesim.mjs:351 lookPacket: the new blows, and the man played when what is said of him changed.</summary>
        private void LookPacket(World world)
        {
            var blows = new List<string>();
            for (; _bout.LookSeen < world.Events.Count; _bout.LookSeen++)
            {
                string record = HrplLook.Blow(world.Events[_bout.LookSeen]);
                if (record != null) blows.Add(record);
            }
            int? id = _bout.Host.Command.Player;
            Fighter player = id != null && id.Value >= 0 && id.Value < world.Fighters.Count ? world.Fighters[id.Value] : null;
            string me = LookPlayer(world, player);
            bool changed = me != (_bout.LookMe ?? "null");
            if (blows.Count == 0 && !changed) return;
            _bout.LookMe = me;
            TextPacket(LivePackets.Look, "{\"blows\":[" + string.Join(",", blows) + "],\"has\":" + (changed ? "true" : "false") + ",\"me\":" + (me == "null" ? "{\"none\":true}" : me) + "}");
        }

        /// <summary>The weapons left in wounds as <see cref="LooseWeapons"/> writes them; sent when they changed (and once empty after the last).</summary>
        private void LoosePacket(World world)
        {
            LooseFrame typed = LooseRent?.Invoke();
            if (typed != null)
            {
                // (in-process: the rows beside an empty packet, sent under the text's own rule: when they changed, and once empty after the last)
                int rows = LooseWeapons.Fill(_data.T, world, typed, world.Engine.Physics.Vec);
                if (rows == 0 && !_bout.LooseSent || typed.Same(_bout.LooseLast)) { typed.Release(); return; }
                _bout.LooseSent = rows > 0;
                typed.CopyTo(_bout.LooseLast ?? (_bout.LooseLast = new LooseFrame()));
                LooseSend(typed);
                _send(LivePackets.Loose, Array.Empty<byte>(), 0);
                return;
            }
            string text = LooseWeapons.Json(_data.T, world, true, out int count, _bout.Loose);
            if (count == 0 && !_bout.LooseSent) return;
            if (text == _bout.LooseText) return;
            _bout.LooseSent = count > 0;
            _bout.LooseText = text;
            TextPacket(LivePackets.Loose, text);
        }

        /// <summary>
        /// (hud-rest, C# only) What the fight HUD shows that no other packet carries, as JSON, sent when it changes: `s` the men whose nausea or chill shows
        /// (afflictview.js paintAfflictions: three numbers each, flat: id, nausea, chill; either 0.01 or more), `g` the sides' generals in a Battle Mode fight (the card's General
        /// badge: main.js updateHud), `p` 1 while a defeat stands called but not yet the verdict (battleend.js verdictPending: the Conclude button),
        /// `r` in the sandbox only each man's fighting rating (main.js renderHud: roster.js ratingOf; flat: id, rating; a man not rated is left out).
        /// </summary>
        private void HudPacket(World world)
        {
            var json = new JsJson().Open();
            json.Key("s").OpenArray();
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter f = world.Fighters[i];
                if (f.State == "out") continue;
                double sick = Afflictions.NauseaOf(f), chill = Afflictions.ChillOf(f);
                if (sick < 0.01 && chill < 0.01) continue;
                json.Number(f.Id).Number(R(sick)).Number(R(chill));
            }
            json.CloseArray();
            json.Key("g").OpenArray();
            if (world.BattleMode == true)
                for (int i = 0; i < world.Fighters.Count; i++)
                    if (world.Fighters[i].State != "out" && BattleGeneralFns.IsCommander(world, world.Fighters[i])) json.Number(world.Fighters[i].Id);
            json.CloseArray();
            json.Value("p", world.VerdictPending != null && world.Verdict == null ? 1 : 0);
            if (_bout.Entry != null && _bout.Entry.Mode == GameModes.Sandbox)
            {
                json.Key("r").OpenArray();
                for (int i = 0; i < world.Fighters.Count; i++)
                {
                    double? rating = _data.Game.Roster.RatingOf(world.Fighters[i].Body.Inputs);
                    if (rating.HasValue) json.Number(world.Fighters[i].Id).Number(rating.Value);
                }
                json.CloseArray();
            }
            string text = json.Close().Text;
            if (text == _bout.HudText) return;
            _bout.HudText = text;
            TextPacket(LivePackets.Hud, text);
        }

        /// <summary>
        /// look.mjs lookPlayer(world, player) as JSON.stringify writes it ("null" with nobody played): the overdraft's fade and the stamina bar's two parts,
        /// his afflictions, the men whose stroke at him cannot be deflected, the men to be executed with the share of their moment left and where the mark is.
        /// </summary>
        private string LookPlayer(World world, Fighter player)
        {
            if (player == null) return "null";
            Tables t = _data.T;
            bool up = player.State == "up";
            bool live = player.State != "out";
            StaminaBar bar = Overdraft.StaminaBarOf(t.Config, player.Stamina);
            var peril = new List<int>();
            var execute = new List<double[]>();
            foreach (Fighter man in world.Fighters) // js-for-of
            {
                if (man == player) continue;
                if (up && man.State == "up" && IntentFns.Undeflectable(world, man, player)) peril.Add(man.Id);
                if (up && player.Finisher == null && FinisherFns.Executable(world, man))
                {
                    // (executemark.js: on his face, from the head's centre toward where he faces, at eye height)
                    double out_ = man.Body.Lengths.HeadRadius;
                    double yaw = man.Yaw;
                    execute.Add(new[]
                    {
                        man.Id, R(Js.Max(0, Js.Min(1, ((man.ExecutableUntil ?? double.NaN) - world.Time) / t.Config.World.Deflect.Big.Open))),
                        R(man.X[P.Head * 3] + JsMath.Cos(yaw) * out_ * 1.05), R(man.X[P.Head * 3 + 1] + out_ * 0.15), R(man.X[P.Head * 3 + 2] - JsMath.Sin(yaw) * out_ * 1.05),
                    });
                }
            }
            var json = new JsJson().Open()
                .Value("fade", R(player.Player == true ? Overdraft.FadeOf(t.Config, player) : 0))
                .Value("fill", R(bar.Fill)).Value("debt", R(bar.Debt))
                .Value("sick", R(live ? Afflictions.NauseaOf(player) : 0))
                .Value("heave", R(live ? Afflictions.HeaveOf(player, world.Time) : 0))
                .Value("chill", R(live ? Afflictions.ChillOf(player) : 0))
                .Value("cap", R(1 - Afflictions.StaminaCeiling(player)));
            json.Key("peril").OpenArray();
            foreach (int id in peril) json.Number(id); // js-for-of
            json.CloseArray();
            json.Key("execute").OpenArray();
            foreach (double[] e in execute) // js-for-of
            {
                json.Open().Value("id", e[0]).Value("left", e[1]);
                json.Key("at").OpenArray().Number(e[2]).Number(e[3]).Number(e[4]).CloseArray();
                json.Close();
            }
            json.CloseArray();
            return json.Close().Text;
        }

        /// <summary>look.mjs round: to 4 places as toFixed, 0 for a number not finite.</summary>
        private static double R(double value) => HrplLook.RoundFixed(value, 4);

        /// <summary>
        /// livesim.mjs:327 bannerPacket: the fight's end as the page's banner says it, once (main.js 1499-1516): a duel's "&lt;how&gt; — &lt;name&gt; wins",
        /// how it ended being the last ending event of a man not of the winning side; a battle (more than one man a side) has its summary instead.
        /// The words are the page's English (src/i18n/ui-fight.js: fight.wins, fight.end.*, fight.redTeam, fight.blueTeam; words.js tname is the name
        /// itself in English).
        /// </summary>
        private void BannerPacket(World world)
        {
            _bout.Bannered = true;
            string winner = world.Verdict.Winner;
            bool battle = false;
            foreach (string corner in new[] { "red", "blue" }) // js-for-of
            {
                int count = 0;
                foreach (Fighter f in world.Fighters) if (f.Corner == corner) count++; // js-for-of
                battle |= count > 1;
            }
            var team = new List<Fighter>();
            foreach (Fighter f in world.Fighters) if (f.Corner == winner) team.Add(f); // js-for-of
            string kind = "knockout";
            for (int i = world.Events.Count - 1; i >= 0; i--)
            {
                SimEvent e = world.Events[i];
                if (EndWord(e.Kind) == null) continue;
                Fighter of = e.Fighter is double d && d >= 0 && d < world.Fighters.Count && d == Math.Floor(d) ? world.Fighters[(int)d] : null;
                // (`world.fighters[event.fighter]?.corner !== winner`: a man not found is undefined, never the winner)
                if (of != null && of.Corner == winner) continue;
                kind = e.Kind;
                break;
            }
            string name = team.Count > 1 ? (winner == "red" ? "Red team" : "Blue team") : team.Count > 0 ? team[0].Body.Inputs.Name ?? "" : "";
            string text = battle || team.Count == 0 ? "" : EndWord(kind) + " — " + name + " wins";
            TextPacket(LivePackets.Banner, new JsJson().Open().Key("winner").String(winner).Value("battle", battle).Value("kind", kind).Value("name", name).Value("text", text).Close().Text);
        }

        /// <summary>ui-fight.js fight.end.* in English, for the ending events (null: not an ending).</summary>
        private static string EndWord(string kind)
        {
            switch (kind)
            {
                case "severed": return "Cut down";
                case "killed": return "Killed";
                case "bledOut": return "Bled out";
                case "drowned": return "Lost to the sea";
                case "knockout": return "KO";
                case "stopped": return "Stopped";
                case "pinned": return "Held down";
                default: return null;
            }
        }

        /// <summary>livesim.mjs:366 playerPacket: the man played, for the follow camera and the HUD (HostPad.State); nothing with nobody played.</summary>
        private void PlayerPacket()
        {
            PadState me = _bout.Host.Pad.State();
            if (me == null) return;
            HrplWriter o = Begin();
            o.U16(me.Id);
            o.U8((me.Down ? LivePackets.PlayerDown : 0) | (me.Running ? LivePackets.PlayerRunning : 0) | (me.Moving ? LivePackets.PlayerMoving : 0) | (me.Foe != null ? LivePackets.PlayerLocked : 0)
                | (me.Walking ? LivePackets.PlayerWalking : 0) | (me.Crawling ? LivePackets.PlayerCrawling : 0) | (me.Guard ? LivePackets.PlayerGuard : 0) | (me.AimBody ? LivePackets.PlayerAimBody : 0));
            o.U8((me.ArtPrimed ? LivePackets.MoreArt : 0) | (me.SwapReady ? LivePackets.MoreSwap : 0) | (me.CanJump ? LivePackets.MoreJump : 0) | (me.CanStepOut ? LivePackets.MoreStepOut : 0) | (me.Deflects ? LivePackets.MoreDeflects : 0));
            foreach (double value in me.Me) o.F64(value); // js-for-of
            o.F64(me.Facing);
            o.F64(me.Velocity[0]);
            o.F64(me.Velocity[1]);
            o.F64(me.Intent != null ? me.Intent[0] : double.NaN);
            o.F64(me.Intent != null ? me.Intent[1] : double.NaN);
            for (int axis = 0; axis < 3; axis++) o.F64(me.Foe != null ? me.Foe[axis] : double.NaN);
            o.Str(me.Action);
            End(LivePackets.Player);
        }

        /// <summary>f32(): a number that is not finite is 0.</summary>
        private static double F32(double value) => double.IsNaN(value) || double.IsInfinity(value) ? 0 : value;

        /// <summary>livesim.mjs:388 status: the clock, the verdict, the HUD's numbers for every man (with a man played, the player packet first).</summary>
        private void Status(int steps, bool cut, double started, double simMs, double recMs)
        {
            World world = _bout.World;
            Tables t = _data.T;
            PlayerPacket();
            Verdict verdict = world.Verdict;
            HrplWriter o = Begin();
            o.U32(_bout.Frames);
            o.U16(steps);
            o.U8((cut ? LivePackets.StatusCut : 0) | (verdict != null ? LivePackets.StatusVerdict : 0));
            o.F32(_bout.Host.Accumulator / SimStep.Step);
            o.F32(_clock() - started);
            o.F32(simMs);
            o.F32(recMs);
            o.F32(MemoryMb?.Invoke() ?? 0);
            o.F64(world.Time);
            o.U32(WorldHash.Value(world));
            o.U8(verdict == null ? LivePackets.WinnerNone : verdict.Winner == "red" ? LivePackets.WinnerRed : verdict.Winner == "blue" ? LivePackets.WinnerBlue : LivePackets.WinnerDraw);
            o.Str(verdict?.How ?? "");
            o.F64(verdict?.Since ?? 0);
            int? locked = _bout.Host.Orders.Orders.Lock;
            o.I16(locked ?? -1);
            o.U16(world.Fighters.Count);
            if (_health.Length < world.Fighters.Count) _health = new double[world.Fighters.Count];
            foreach (Fighter fighter in world.Fighters) // js-for-of
            {
                o.U8(HrplFrames.StateCode(fighter.State));
                o.U8((fighter.Player == true ? LivePackets.ManPlayer : 0) | (fighter.Panicked == true ? LivePackets.ManPanicked : 0) | (fighter.Dazed > 0 ? LivePackets.ManDazed : 0)
                    | (fighter.Stagger > 0 ? LivePackets.ManReeling : 0) | (Maiming.BleedingFast(t, fighter) ? LivePackets.ManBleedingFast : 0));
                o.U8(Js.Min(255, fighter.Knockdowns));
                double health = 1 - AiFns.HurtShare(_data.Ai, t, fighter);
                _health[fighter.Id] = health;
                o.F32(F32(health));
                o.F32(F32(1 - AiFns.HurtDueShare(_data.Ai, t, fighter)));
                o.F32(F32(fighter.Stamina));
                o.F32(F32(fighter.Concussion / Wounding.ConcussionCapacity(t, fighter)));
                o.F32(F32((fighter.BloodLost ?? 0) / Wounding.CollapseAt(t)));
                o.F32(F32(fighter.Fear ?? 0));
                o.F32(F32(fighter.Adrenaline ?? 0));
                o.F32(F32(fighter.AiConfidence ?? 0));
                o.F32(F32(fighter.Stats?.LastHandSpeed ?? 0));
            }
            EndRented(LivePackets.Status);
            // (slice S5: the battle HUD's read, published whole for the player's frame thread; no packet)
            _data.Battle = _bout.Tally.Read(_data.Ai, world, _bout.Host.Command.Player, _health);
        }

        /// <summary>Each man's health as the status sent it last, by his id: the battle HUD's reading counts the hurt from it.</summary>
        private double[] _health = System.Array.Empty<double>();

        /// <summary>
        /// livesim.mjs:422 finish: the bout's recording (sim.js createRecorder's shape, HostRecording.cs's encoding: D41). Its setup is the start's named
        /// duel (`{ fight, seed }`), from which livesim.mjs NAMED makes createSim's setup: the C# holds no writer of the roster's inputs as JSON.
        /// </summary>
        private void Finish()
        {
            Bout done = _bout;
            _bout = null;
            if (done.Guide != null) _data.Tutorial.Publish(null);
            string setupJson = done.SetupJson;
            if (setupJson == null)
            {
                var setup = new JsJson().Open().Value("fight", done.Fight);
                if (done.Seed != null) setup.Value("seed", done.Seed.Value);
                setupJson = setup.Close().Text;
            }
            TextPacket(LivePackets.Recording, done.Host.Recorder.Finish(done.World, setupJson));
        }
    }
}

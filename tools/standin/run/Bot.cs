using System; using System.Collections.Generic; using System.Linq; using DarkestDungeon3; using DarkestDungeon3.Core.Campaign; using DarkestDungeon3.Core.Campaign.Town; using DarkestDungeon3.Core.Dungeon; using DarkestDungeon3.Core.Expedition; using DarkestDungeon3.Dd2; using DarkestDungeon3.Runtime; using DarkestDungeon3.Ui; using Sim; using UnityEngine;
namespace Run
{
    /// <summary>A pretend player: plays whole weeks through the mod's own driver and pages, and tells where the loop stops.</summary>
    public static class Bot
    {
        static Driver D => Driver.Instance; static Session S => Session.Current; static Estate E => S.Save.Estate;
        static System.Random dice; static string last = ""; static double since; static int stuck, quests, fights, wiped, camps, curios; static readonly Dictionary<string, int> seen = new(); public static float Fight = 2f; public static double Patience = 45; public static float Harm = 1f;
        static double Now => Clock.Unscaled;
        static void Tell(string s) => Console.WriteLine($"{Now,7:0.0} {s}");
        static void Count(string what) { seen.TryGetValue(what, out int n); seen[what] = n + 1; }
        static void Steps(int n) { for (int i = 0; i < n; i++) { Loop.Interface = D.Phase is not (Phase.Crawling or Phase.Fighting) || ++frame % 4 == 0 || Loop.Inputs.Count > 0; Stage.Step(1, 1 / 20f); } Loop.Interface = true; } static int frame;
        public static void Go(int weeks, int seed)
        {
            dice = new System.Random(seed); Stage.Real = false; Ring.Begin = _ => Battle.Begin();
            for (int w = 0; w < weeks; w++)
            {
                if (w == 0 && D.Phase is Phase.Crawling or Phase.Fighting) quests++;   // already on the road (the Old Road)
                else if (!Town()) break; Dungeon(); if (!Back()) break;
            }
            Tell($"played {quests} quests, {fights} fights, {camps} camps, {curios} curios, {wiped} parties lost, {quits} times quit and resumed, stopped {stuck} times; week {E.Week}, {E.Roster.Count} heroes, {E.Graveyard.Count} graves, gold {E.Get(Currency.Gold)}");
            Tell("met: " + string.Join(", ", seen.OrderBy(k => k.Key).Select(k => k.Key + " " + k.Value)));
        }
        /// <summary>Heroes rest or recruit, a quest is chosen, four who may go are found, and the party leaves.</summary>
        static bool Town()
        {
            Steps(10); var h = S.Hamlet; if (D.Phase != Phase.Hamlet) { Tell("not in the Hamlet but " + D.Phase); return false; }
            if (E.TownEventId != null) Count("event " + E.TownEventId);
            foreach (var r in E.Recruits.ToArray()) if (E.Roster.Count(x => x.IsAvailable) < 10 && h.CanRecruit) h.Recruit(r.Id);
            foreach (var x in E.Roster.Where(x => x.IsAvailable && x.Stress >= 6).ToArray()) { var a = S.Hamlet.Buildings.Activities.Where(k => h.WhyCantDo(x, k) == null).OrderBy(_ => dice.Next()).FirstOrDefault(); if (a != null && E.Roster.Count(y => y.IsAvailable) > 5 && h.StartActivity(x.Id, a.Key)) Count("rest " + a.Key); }
            if (Thrift) Spend();
            var able = E.Roster.Where(x => x.IsAvailable).OrderBy(x => x.Stress).ToList(); var offers = E.Quests.OrderBy(q => Bosses && q.IsPlot && seen.All(k => k.Key != "plot " + q.PlotId) ? 0 : 1).ThenBy(q => seen.TryGetValue(q.Dungeon + " " + q.Type, out int n) ? n : 0).ThenBy(_ => dice.Next()).ToList(); string why = "no offers";
            if (Thrift) { int Able(QuestOffer q) => able.Count(x => x.Stress < 7 && Embark.WhyCantEmbark(E, q, new[] { x }) == null); offers = offers.OrderByDescending(q => Able(q) >= 4 ? 1 : 0).ThenByDescending(q => q.IsPlot ? 1 : 0).ThenByDescending(q => q.Difficulty).ThenByDescending(q => q.Length).ThenBy(_ => dice.Next()).ToList(); }
            foreach (var q in offers) for (int tries = 0; tries < 6; tries++)
            {
                var four = (Thrift ? able.Where(x => Embark.WhyCantEmbark(E, q, new[] { x }) == null).OrderBy(x => x.Stress >= 7 ? 1 : 0).ThenByDescending(x => x.ResolveLevel).ThenBy(x => x.Stress + dice.Next(3)) : able.OrderBy(_ => dice.Next())).Take(4).ToList(); if (Thrift) Wear(four); if (four.Count == 0) { why = "nobody can go"; break; } var bag = new Inventory(); bag.Add("food", 8 + 4 * q.Length); bag.Add("torch", Thrift ? 4 + 5 * q.Length : 4 + 3 * q.Length); bag.Add("shovel", 2); bag.Add("bandage", 1); bag.Add("skeleton_key", 1); bag.Add("holy_water", 1); bag.Add("medicinal_herbs", 1); if (q.Length > 1) bag.Add("firewood", q.Length - 1);
                why = D.Embark(q, four, bag); if (why != null) continue; quests++; Count(q.Dungeon + " " + q.Type); if (q.IsPlot) Count("plot " + q.PlotId); Tell($"== week {E.Week}: {q.Dungeon} {q.Type} length {q.Length} difficulty {q.Difficulty}{(q.IsPlot ? " plot " + q.PlotId + " boss " + q.BossId : "")} goal {q.GoalId}, " + string.Join(" ", four.Select(x => x.ClassId)));
                double end = Now + 60; while (D.Phase == Phase.Embarking || D.Phase == Phase.Crawling && D.Arriving) { Steps(1); if (D.Arriving) System.Threading.Thread.Sleep(12); if (Now > end) { Halt("the way out"); return false; } } return D.Phase == Phase.Crawling || D.Phase == Phase.Fighting;
            }
            Tell("cannot embark: " + why); return false;
        }
        /// <summary>Clicks, drags and keys anywhere on the page: no page may fail, whatever is pressed.</summary>
        /// <summary>SHOTS=n: a picture of the page after every n of them.</summary>
        static readonly int Every = int.TryParse(Environment.GetEnvironmentVariable("SHOTS"), out int every) ? every : 0;
        public static void Monkey(int n, int seed)
        {
            dice = new System.Random(seed); Stage.Real = false; Ring.Begin ??= _ => Battle.Begin(); int back = 0, known = World.Failures.Count; var pages = new Dictionary<string, int>();
            float X() => dice.Next(1920); float Y() => dice.Next(1080);
            for (int i = 0; i < n; i++)
            {
                for (int w = 0; w < 200 && D.Phase == Phase.Hamlet && HamletStage.Instance?.Ready != true; w++) { if (w % 10 == 9) Stage.Film(1); else Steps(1); }   // the town is ready once its camera has drawn it
                string page = D.Phase + (D.Phase == Phase.Hamlet ? " " + UiRoot.TownPage : ""); pages.TryGetValue(page, out int c); pages[page] = c + 1; int what = dice.Next(100); string did; float x = X(), y = Y();
                if (what < 72) { did = $"click {x},{y}"; Play.Click(x, y); } else if (what < 84) { float a = X(), b = Y(); did = $"drag {x},{y} to {a},{b}"; Play.Drag(x, y, a, b); } else if (what < 90) { did = "right click"; Play.Click(x, y, 1); } else if (what < 94) { did = "wheel"; Loop.Inputs.Enqueue(new Loop.Input { type = EventType.ScrollWheel, delta = new Vector2(0, dice.Next(2) == 0 ? 3 : -3) }); Steps(1); }
                else { var key = new[] { KeyCode.Escape, KeyCode.Return, KeyCode.Space, KeyCode.Tab, KeyCode.M }[dice.Next(5)]; did = "key " + key; Loop.Inputs.Enqueue(new Loop.Input { type = EventType.KeyDown, key = key }); Steps(1); }
                Steps(dice.Next(6) == 0 ? 25 : 2); if (Every > 0 && i % Every == 0) Stage.Shot($"monkey-{seed}-{i:000}"); if (World.Failures.Count > known) { known = World.Failures.Count; Tell($"FAILED after {did} on {page}: {World.Failures.Last()}"); }
                if (D.Phase == Phase.Off) { back++; Troupe.Hosting = Troupe.Driving = false; D.EnterHamlet(2); E.OpeningRaidPending = false; CinematicPlayer.Queue.Clear(); CinematicPlayer._playing = null; if (S.Save.Expedition != null && D.Phase == Phase.Recovery) D.ResumeExpedition(); Steps(30); }
                if (CinematicPlayer.Active) { CinematicPlayer.Queue.Clear(); CinematicPlayer._playing = null; }
            }
            Tell($"monkey: {n} actions, came back from the menu {back} times; pages " + string.Join(", ", pages.OrderByDescending(p => p.Value).Select(p => p.Key + " " + p.Value)) + $"; week {E.Week}, gold {E.Get(Currency.Gold)}, {E.Roster.Count} heroes");
        }
        static string State() { var x = D.Expedition; return x == null ? D.Phase.ToString() : $"{D.Phase} r{x.RoomId} c{x.CorridorId}#{x.TileIndex}>{x.HeadingRoomId} h{x.Hungry} cu{x.PendingCurio != null} sp{x.PendingSpoils != null} en{x.PendingEncounter?.Type} camp{x.Camp?.RespiteLeft} {D.Party?.Alive.Count}"; }
        static void Halt(string why) { stuck++; Tell($"STOPPED at {why}: {State()}; blocked {D.Crawl?.IsBlocked} may move {D.Crawl?.CanNavigate} fight waits {D.Crawl?.FightWaiting} coming {D.FightComing} crossing {ExpeditionViewStage.Instance?.IsCrossing(D.Expedition)} moving {D.IsMovingNow} window {UiRoot.ModalOpen} fight {Dd2Combat.InFight}; last: {string.Join(" | ", D.Log.TakeLast(4))}"); Stage.Film(1); Stage.Shot((Environment.GetEnvironmentVariable("NAME") ?? "bot") + "-stop-" + stuck); }
        // THRIFT=1: a player with sense. He builds and trains what he can pay, gives his heroes trinkets, sends whom the quest suits, and writes down what each week brought.
        static readonly bool Thrift = Environment.GetEnvironmentVariable("THRIFT") == "1"; static double lasted; static int before, spent, provisions, foughtBefore; static string bought = "";
        static readonly string[] First = { "blacksmith.weapon", "guild.skill_levels", "blacksmith.armour", "stage_coach.numrecruits", "stage_coach.rostersize", "stage_coach.upgraded_recruits", "sanitarium", "tavern", "abbey", "nomad_wagon", "camping_trainer", "" };
        static void Spend()
        {
            var h = S.Hamlet; int had = E.Get(Currency.Gold), reserve = 3000 + 250 * E.Week; reserve = Math.Min(reserve, 8000); var got = new List<string>(); before = had;
            foreach (var want in First) foreach (var tree in h.Buildings.Trees.Trees.Keys.Where(t => t.StartsWith(want)).ToList()) while (h.Buildings.Trees.Next(E, tree) is { } next && h.Buildings.Trees.CanBuy(E, next) && next.Cost.All(c => c.Type != Currency.Gold || E.Get(Currency.Gold) - c.Amount > reserve) && h.BuyUpgrade(tree, next.Code)) got.Add(tree + ":" + next.Code);
            foreach (var hero in E.Roster.Where(x => x.IsAvailable).OrderByDescending(x => x.ResolveLevel).Take(8).ToList())
            {
                foreach (var slot in new[] { "weapon", "armour" }) while (h.WhyCantUpgradeEquipment(hero, slot) == null && E.Get(Currency.Gold) - h.EquipmentCost(hero, h.NextEquipment(hero, slot)) > reserve) { h.UpgradeEquipment(hero.Id, slot); got.Add(hero.ClassId + " " + slot); }
                foreach (var skill in HeroSkills.Loadout(hero)) while (h.WhyCantTrainSkill(hero, skill, true) == null && E.Get(Currency.Gold) - h.SkillCost(hero, skill, true) > reserve) { h.TrainSkill(hero.Id, skill, true); got.Add("skill"); }
            }
            spent = had - E.Get(Currency.Gold); bought = string.Join(" ", got.GroupBy(g => g.Contains(':') ? "house" : g.Contains("skill") ? "skill" : g.Split(' ')[1]).Select(g => g.Count() + " " + g.Key));
        }
        static void Wear(List<HeroRecord> four)
        {
            foreach (var hero in four) for (int slot = 0; slot < 2; slot++) if (slot >= hero.Trinkets.Count || string.IsNullOrEmpty(hero.Trinkets[slot]))
                foreach (var id in E.Trinkets.ToList()) if (TrinketEquipment.Refusal(E, S.Catalog, id, null, -1, hero, slot) == null && TrinketEquipment.Transfer(E, S.Catalog, id, null, -1, hero, slot)) { Count("trinket worn"); break; }
        }
        static void Ledger(HomecomingReport r)
        {
            if (Environment.GetEnvironmentVariable("LEDGER") == null) return; var q = r.Quest; var x = lastMap; int Loot(string k) => r.Loot.TryGetValue(k, out int v) ? v : 0; int heirs = Currency.Heirlooms.Sum(Loot);
            Console.WriteLine("LEDGER\t" + string.Join("\t", E.Week, q.Dungeon, q.Type, q.Length, q.Difficulty, q.IsPlot ? q.PlotId : "-", r.Result, x?.Map.Rooms.Count, x?.Map.Corridors.Sum(c => c.Tiles.Count), (x?.Map.Rooms.Count(o => o.Content is RoomContent.Battle or RoomContent.GuardedCurio or RoomContent.GuardedTreasure or RoomContent.Boss) ?? 0) + (x?.Map.Corridors.Sum(c => c.Tiles.Count(t => t.Content == HallContent.Battle)) ?? 0),
                fights - foughtBefore, $"{lasted:0}", Loot(Currency.Gold), r.GemGold, r.Rewards.Where(w => w.Type == Currency.Gold).Sum(w => w.Amount), heirs, r.Rewards.Where(w => Currency.Heirlooms.Contains(w.Type)).Sum(w => w.Amount), r.Trinkets.Count, $"{(r.Heroes.Count(o => !o.Died) > 0 ? r.Heroes.Where(o => !o.Died).Average(o => o.Stress) * 10 : 0):0}", r.Heroes.Count(o => o.Died),
                before, spent, bought, E.Get(Currency.Gold), E.Trinkets.Count, E.Roster.Count, $"{(E.Roster.Count > 0 ? E.Roster.Average(o => o.ResolveLevel) : 0):0.0}", E.Roster.Count > 0 ? E.Roster.Max(o => o.ResolveLevel) : 0, string.Join("/", E.ZoneXp.Where(z => z.Value > 0).Select(z => z.Key + ":" + z.Value)),
                torches, x?.Pack.Count("torch"), $"{lights / Math.Max(1, lit):0}", $"{dimmest:0}", x?.StepsTaken));
            foughtBefore = fights;
        }
        static ExpeditionState lastMap;
        static int torches, lit, litAt; static double lights, dimmest;
        static Func<bool> enough;
        /// <summary>The robot leads the party on from where it stands until something happens: fight, curio, trap, spoils, hunger, camp, room, complete, or the way home ("end").</summary>
        public static void On(string until)
        {
            dice ??= new System.Random(1); Stage.Real = false; Ring.Begin ??= _ => Battle.Begin(); int room = D.Expedition?.RoomId ?? -9;
            enough = () => { var x = D.Expedition; var c = D.Crawl; if (x == null || c == null) return true; bool stands = !D.IsMovingNow && !D.Arriving && ExpeditionViewStage.Instance?.IsCrossing(x) != true; return until switch
            {
                "fight" => D.Phase == Phase.Fighting && Ring.Running, "spoils" => x.PendingSpoils != null, "hunger" => x.Hungry, "camp" => x.Camp != null, "complete" => x.QuestComplete && x.PendingSpoils == null,
                "curio" => D.Phase == Phase.Crawling && c.CurioHere != null && !c.FightWaiting && !D.FightComing && x.PendingSpoils == null, "trap" => stands && c.IsBlocked && !x.Hungry && x.PendingSpoils == null, "room" => x.InRoom && x.RoomId != room && stands, _ => false,
            }; };
            try { Dungeon(); } finally { enough = null; } Console.WriteLine($"stands {State()}; goal {D.Expedition?.GoalProgress}, light {D.Expedition?.Light:0}, pack {string.Join(" ", D.Expedition?.Pack.Items.Select(i => i.Key + ":" + i.Value) ?? new string[0])}");
        }
        static void Dungeon()
        {
            var start = Now; double fightEnds = -1; string going = null; last = ""; int visits = 0; bool drawn = false; var skipped = new HashSet<string>();
            while (D.Phase is Phase.Crawling or Phase.Fighting)
            {
                Steps(1); if (enough?.Invoke() == true) return; var s = State(); if (s != last) { if (Environment.GetEnvironmentVariable("TRACE") == "1" && (D.Phase == Phase.Fighting) != last.StartsWith("Fighting") | D.Expedition?.RoomId != at) { at = D.Expedition?.RoomId ?? -9; Tell($"   {s} {string.Join('+', D.Expedition?.FightMonsters ?? new List<string>())}"); } last = s; since = Now; } if (Now - since > Patience) { Halt("dungeon"); break; } if (Now - start > 2400) { Halt("a very long expedition"); break; }
                var x = D.Expedition; var c = D.Crawl; if (x == null) break; lastMap = x;
                if (D.Phase == Phase.Fighting)
                {
                    if (QuitOneIn > 0 && Ring.Running && dice.Next(QuitOneIn * 10) == 0) { if (!Quit("a fight")) break; fightEnds = -1; continue; }
                    if (!Ring.Running) { fightEnds = -1; continue; } if (fightEnds < 0) { fightEnds = Now + Fight; continue; } if (Now < fightEnds || Dd2Combat.Returning) continue; fightEnds = double.MaxValue; fights++; bool flee = dice.Next(12) == 0 && !x.QuestComplete;
                    foreach (var g in Troupe.Party.ToArray()) { var hero = Troupe.Get(g); if (hero.dead) continue; float hurt = (float)dice.NextDouble() * hero.hpMax * .3f * Harm * (Thrift ? x.Quest.Difficulty switch { 1 => 1f, 3 => 1.45f, _ => 1.9f } : 1f); if (hero.hp <= 0 && dice.Next(3) == 0) { hero.dead = true; Count("a hero died"); } else hero.hp = Math.Max(0, hero.hp - hurt); hero.stress = Math.Min(hero.stressMax, hero.stress + (Thrift ? (float)dice.NextDouble() * x.Quest.Difficulty switch { 1 => 1.4f, 3 => 1.8f, _ => 2.2f } : dice.Next(3))); }
                    if (Troupe.Party.All(g => Troupe.Get(g).dead)) { Count("party lost in a fight"); Battle.Lost(); continue; }
                    if (flee) { Dd2Combat.Retreated = true; Count("fled a fight"); } else if (x.FightMonsters?.Contains("cell_white_D") == true && dice.Next(3) > 0 && ++carried < 4) { Dd2Combat.CarriedOff = x.FightMonsters.Select(m => new LeftFoe { Monster = m, Life = .2f + .8f * (float)dice.NextDouble() }).ToList(); Dd2Combat.Retreated = true; Count("carried off"); } Battle.End(); continue;
                }
                if (D.Phase != Phase.Crawling || c == null) continue;
                if (QuitOneIn > 0 && dice.Next(QuitOneIn * (D.IsMovingNow ? 40 : 6)) == 0) { if (!Quit(x.Camp != null ? "a camp" : x.PendingSpoils != null ? "loot" : x.PendingCurio != null ? "a curio's result" : x.Hungry ? "hunger" : D.FightComing ? "a coming fight" : ExpeditionViewStage.Instance?.IsCrossing(x) == true ? "a gate" : x.InRoom ? "a room" : D.IsMovingNow ? "walking" : "a hall")) break; continue; }
                if (x.PendingSpoils != null) { var spoils = x.PendingSpoils; Steps(6); if (x.PendingSpoils == null) continue; Count("loot " + spoils.Kind); while (Crawl.CanLeave(spoils.LeftBehind) == false && x.Pack.Items.Count > 0) { var out1 = x.Pack.Items.Keys.First(k => !k.StartsWith("quest")); c.Discard(out1); for (int i = 0; i < spoils.LeftBehind.Count; i++) if (c.TakeLeftBehind(spoils.LeftBehind, i, spoils.Taken)) break; } D.DismissSpoils(spoils); continue; }
                if (x.PendingCurio != null) { Steps(6); if (x.PendingCurio != null) { while (!Crawl.CanLeave(x.PendingCurio.LeftBehind) && x.Pack.Items.Count > 0) { c.Discard(x.Pack.Items.Keys.First(k => !k.StartsWith("quest"))); for (int i = 0; i < x.PendingCurio.LeftBehind.Count; i++) if (c.TakeLeftBehind(x.PendingCurio.LeftBehind, i)) break; } D.DismissCurio(x.PendingCurio); } continue; }
                if (x.Hungry) { bool eat = c.CanEat && dice.Next(8) > 0; Count(eat ? "ate" : "starved"); D.AnswerHunger(eat); continue; }
                if (x.Camp != null) { if (!c.CanContinueCamp || ExpeditionViewStage.Instance?.CampChanging == true) continue; Night(x, c); continue; }
                if (D.FightComing) continue; if (c.FightWaiting) { Count("a waiting fight begun by hand"); D.Fight(); Steps(4); continue; }
                if (ExpeditionViewStage.Instance?.IsCrossing(x) == true || UiRoot.ModalOpen) continue;
                if (c.IsBlocked) { var t = c.CurrentTile; if (t?.Content == HallContent.Obstacle) { bool hand = x.Pack.Count("shovel") == 0; Count(hand ? "obstacle by hand" : "obstacle"); D.ClearObstacle(hand); } else if (t?.Content == HallContent.Trap) { Count("trap"); D.DisarmTrap(); } Steps(4); continue; }
                if (D.Tempted) { if (!drawn) Count("a hero could not resist"); drawn = true; continue; }   // nobody is asked: they say why and do it
                drawn = false;
                if (c.CurioHere is { } curio && curio != FadedMemory.CurioId) { if (D.IsWalking) D.StopWalking(); curios++; if (dice.Next(5) == 0 && !(c.CurrentRoom?.IsQuestGoal ?? c.CurrentTile?.IsQuestGoal ?? false)) { Count("curio passed by"); c.SkipCurio(); continue; } var by = D.Party.Alive[dice.Next(D.Party.Alive.Count)]; var item = c.QuestItemNeededHere ?? (dice.Next(2) == 0 ? null : x.Pack.Items.Keys.FirstOrDefault(k => k is "shovel" or "bandage" or "holy_water" or "medicinal_herbs" or "skeleton_key" or "torch")); Count("curio"); D.Investigate(by, item); if (item != null && x.PendingCurio == null && c.CurioHere != null) D.Investigate(by, item = null); if (x.PendingCurio == null && c.CurioHere != null) { Count("a curio that gave nothing: " + curio + " with " + item); c.SkipCurio(); if (c.CurioHere != null) { Halt("the curio " + curio); break; } } Steps(3); continue; }
                if (c.CanEnterSecretRoom && dice.Next(3) > 0 && skipped.Add("s" + x.CorridorId + "#" + x.TileIndex)) { Count("secret room"); D.EnterSecretRoom(); continue; } if (c.CurrentRoom?.IsSecret == true) { D.ExitSecretRoom(); continue; }
                if (x.StepsTaken < litAt || x.StepsTaken == 0) { torches = lit = 0; lights = 0; dimmest = 100; }
                if (x.StepsTaken != litAt) { lit++; lights += x.Light; dimmest = Math.Min(dimmest, x.Light); } litAt = x.StepsTaken;
                if (x.Light < (Thrift ? 51 : 40) && x.Pack.Count("torch") > 0) { D.UseTorch(); torches++; continue; }
                if (x.QuestComplete) { Count("complete"); Steps(10); D.Leave(); if (D.Phase == Phase.Crawling) { Halt("leaving a finished quest"); break; } continue; }
                if (x.InRoom && c.CanCamp && visits > 3 && dice.Next(3) == 0) { camps++; Count("camp"); D.MakeCamp(); continue; }
                if (D.IsWalking || D.IsMovingNow) continue; if (x.InRoom) { var to = Next(x); if (to < 0) { Count("nothing left to explore"); Tell($"nothing left to explore, quest complete {x.QuestComplete}, goal {x.Quest.GoalId} {x.GoalProgress}: rooms " + string.Join(", ", x.Map.Rooms.Select(r => $"{r.Id} {r.Content}{(r.Visited ? "" : " unseen")}{(r.Cleared ? "" : " open")}"))); D.Leave(); break; } if (going != x.RoomId + ">" + to) { going = x.RoomId + ">" + to; visits++; } D.SelectMapRoom(to); }
                else { var hall = c.CurrentCorridor; int ahead = x.HeadingRoomId >= 0 ? x.HeadingRoomId : hall.RoomB; if (c.CanEnterDoor(ahead) && D.WalkProgress > .45f) D.EnterDoor(ahead); else D.WalkToRoom(ahead); }
            }
            if (D.Phase is Phase.Crawling or Phase.Fighting) { typeof(Driver).GetMethod("FinishExpedition", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(D, null); }
            lasted = Now - start; Tell($"   done after {Now - start:0} s of play, {fights} fights so far");
        }
        /// <summary>What must be the same after quitting to the menu and coming back.</summary>
        static string Mark(ExpeditionState x) => $"room {x.RoomId} hall {x.CorridorId}#{x.TileIndex}>{x.HeadingRoomId} light {x.Light:0} hungry {x.Hungry} curio {x.PendingCurio != null} spoils {x.PendingSpoils != null} camp {x.Camp?.RespiteLeft} goal {x.GoalProgress} won {x.BattlesWon} steps {x.StepsTaken} pack {string.Join(" ", x.Pack.Items.OrderBy(i => i.Key).Select(i => i.Key + i.Value))} party " + string.Join(" ", x.Party.Select(id => { var h = Troupe.Get(D.Party?.Guid(id) ?? 0); return h == null || h.dead ? "dead" : $"{h.hp:0.0}/{h.stress:0.0}"; }));
        /// <summary>The player leaves for DD2's menu wherever the party is, opens the estate again and goes on.</summary>
        public static void QuitNow(string where) { dice ??= new System.Random(1); if (!Quit(where)) throw new Exception("could not come back from " + where); }
        static bool Quit(string where)
        {
            quits++; Count("quit " + where); var before = Mark(D.Expedition); if (Dd2Combat.InFight) Battle.Drop(); Troupe.Driving = false; Host.Fighting = false; Ring.Running = false; Steps(3); if (D.Phase != Phase.Off) { Halt("leaving for the menu while " + where); return false; }
            Troupe.Hosting = false; Steps(dice.Next(20)); D.EnterHamlet(2); double end = Now + 60; while (D.Phase == Phase.Embarking || D.Phase == Phase.Crawling && D.Arriving) { Steps(1); if (D.Arriving) System.Threading.Thread.Sleep(12); if (Now > end) { Halt("coming back from " + where); return false; } }
            if (D.Expedition == null || D.Phase is not (Phase.Crawling or Phase.Fighting)) { Halt("coming back from " + where + " to " + D.Phase + " " + D.RecoveryMessage); return false; } var after = Mark(D.Expedition); if (after != before && where != "a fight") Tell($"after {where} the party came back to something else:\n      was {before}\n      now {after}"); since = Now; return true;
        }
        static int quits, carried, at = -9; static readonly bool Straight = Environment.GetEnvironmentVariable("STRAIGHT") == "1"; public static int QuitOneIn = 0; public static bool Bosses;
        /// <summary>The nearest room that still has something to do.</summary>
        static int Next(ExpeditionState x)
        {
            var from = new Dictionary<int, int> { [x.RoomId] = -1 }; var q = new Queue<int>(); q.Enqueue(x.RoomId); while (q.Count > 0) { int r = q.Dequeue(); var room = x.Map.Room(r); if (r != x.RoomId && (!room.Visited && !Straight || room.HasBattle && !room.Cleared && !Straight || room.IsQuestGoal && (room.CurioId != null && !room.CurioTaken || room.HasBattle && !room.Cleared))) { while (from[r] != x.RoomId) r = from[r]; return r; } foreach (var n in x.Map.Neighbours(r)) if (!from.ContainsKey(n)) { from[n] = r; q.Enqueue(n); } }
            foreach (var h in x.Map.Corridors) if (h.Tiles.Any(t => t.IsQuestGoal && !t.Resolved)) { foreach (var n in x.Map.Neighbours(x.RoomId)) if (n == h.RoomA || n == h.RoomB) return n; } return -1;
        }
        static void Night(ExpeditionState x, Crawl c)
        {
            Steps(20); if (x.Camp == null || !c.CanContinueCamp) return; if (!x.Camp.Ate) { D.EatMeal((Meal)Math.Min(3, x.Pack.Count("food") / Math.Max(1, c.MealForAll))); if (!x.Camp.Ate) D.EatMeal(Meal.None); Steps(6); return; }
            foreach (var hero in D.Party.Alive.ToArray()) foreach (var skill in x.CampSkills.TryGetValue(hero, out var l) ? l.ToArray() : Array.Empty<string>()) { if (c.WhyCantUseCampSkill(hero, skill) != null) continue; if (D.UseCampSkill(hero, skill, D.Party.Alive[dice.Next(D.Party.Alive.Count)])) { Count("camp skill"); Steps(6); } if (x.PendingSpoils != null) return; }
            D.Rest(); Steps(10);
        }
        /// <summary>The results page is read to its end by its own buttons.</summary>
        static bool Back()
        {
            Troupe.Hosting = false; if (D.Phase != Phase.Homecoming) { Halt("coming home"); return false; } var r = D.LastReport; Ledger(r); Count("result " + r.Result); if (r.Result == "defeat") wiped++; double end = Now + 60; Steps(30);
            while (D.Phase == Phase.Homecoming) { Play.Click(1750, 1020); Steps(12); if (Now > end) { Halt("the results"); D.BackToHamlet(); return true; } } Steps(20); if (E.OpeningRaidPending) E.OpeningRaidPending = false; CinematicPlayer.Queue.Clear(); CinematicPlayer._playing = null; Steps(5); return true;
        }
    }
}

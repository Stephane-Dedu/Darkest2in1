using System; using System.Collections.Generic; using System.Globalization; using System.Linq; using Assets.Code.Combat; using DarkestDungeon3.Core.Presentation; using DarkestDungeon3.Dd2; using UnityEngine;
namespace Run
{
    /// <summary>Sir Vilhelm in one of his skills, posed by the mod's own code, without DD2's timeline.</summary>
    [DefaultExecutionOrder(32600)] public class Rehearsal : MonoBehaviour
    {
        static Rehearsal one; string skill; float at, total, before, from; bool runs, told; readonly List<CombatActorBhv> foes = new();
        public static void Take(string[] a)
        {
            float N(int i, float or) => a.Length > i ? float.Parse(a[i], CultureInfo.InvariantCulture) : or;
            if (one == null) one = new GameObject("rehearsal").AddComponent<Rehearsal>();
            one.skill = a[0]; one.at = N(1, 0); one.total = N(2, 3); one.from = Time.unscaledTime; one.before = 0; one.runs = a.Length > 1 && a[1].StartsWith("+");
            foreach (var f in one.foes) if (f != null) Destroy(f.gameObject); one.foes.Clear();
            foreach (var x in a.Length > 3 ? a.Skip(3).Select(v => float.Parse(v, CultureInfo.InvariantCulture)) : new[] { .635f, 1.65f }) { var g = new GameObject("foe"); g.transform.position = new Vector3(x, 0, 0); g.SetActive(false); one.foes.Add(g.AddComponent<CombatActorBhv>()); }
        }
        void LateUpdate()
        {
            foreach (var m in FindObjectsOfType<ExportedHeroModel>())
            {
                if (!m.Ready || HeroStage.Owns(m.Actor)) continue; var strike = VilhelmMoves.Of(skill); if (strike == null) continue;
                float since = runs ? at + Time.unscaledTime - from : Mathf.Abs(at); bool struck = runs || at >= 0; var (clip, t) = struck ? strike.Struck(since, total) : strike.Drawn(since);
                if (Environment.GetEnvironmentVariable("ROOT")!=null && !told) { told=true; Console.WriteLine($"ROOT rot {m._root.transform.rotation.eulerAngles} scale {m._root.transform.lossyScale} at {m._root.transform.position}"); } m._skill = skill; m.SetPose(m._clips[clip], t, 1); var hand = DarkHandPose.Of(skill, struck, since, total); m.LayDarkHand(hand, 1); if (Environment.GetEnvironmentVariable("ROOT")!=null && hand.Weight>0) Console.WriteLine($"HAND {skill} {(struck?since:-since):0.00} palm {m._arm.Ways.Palm} fingers {m._arm.Ways.Fingers} fire {hand.Fire:0.00} at {m._arm.Hand.position}");
                bool lit = struck && VilhelmMoves.Ignites(skill, t); float d = Time.unscaledDeltaTime; m._flame?.Update(lit ? 1 : 0, lit, d); m._handFlame?.Update(hand.Fire, struck && hand.Fire > .9f, d); m._looseFlame?.Update(0, false, d);
                if (struck) m.LetFlame(before, since, total, foes); before = since;
            }
        }
    }
}

using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Presentation;

namespace DarkestDungeon3.Core.Tests;

/// <summary>How a boss with a skeleton moves in a fight: its own clips, but the blow is there when DD2's camera cuts to it.</summary>
public class BossBonesTests
{
    private const float Frame = 1f / 120f;

    // A foot that stands still, and an arm of its own bone, 1 long and pointing at the viewer (+z). In "claw" it turns up to 90 degrees at
    // .6 s (the blow), stays until 1 s, and is home at 1.6 s. "ritual" lifts the whole arm, "hurt" lowers it, "death" lays it down.
    private static GltfModel Figure()
    {
        var model = new GltfModel { Joints = new[] { 0, 1 }, InverseBind = new[] { Moved(0f), Moved(-1f) } };
        model.Nodes.Add(new GltfModel.Node { Name = "root" });
        model.Nodes.Add(new GltfModel.Node { Name = "arm", Parent = 0, Translation = new[] { 0f, 1f, 0f } });
        model.Primitives.Add(new GltfModel.Primitive
        {
            Mesh = "figure", Positions = new[] { 0f, 0f, 0f, 0f, 1f, 1f, .1f, 1f, 1f }, Normals = new[] { 0f, 0f, 1f, 0f, 0f, 1f, 0f, 0f, 1f },
            Uv = new float[6], Joints = new[] { 0, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0 }, Weights = new[] { 1f, 0, 0, 0, 1f, 0, 0, 0, 1f, 0, 0, 0 }, Triangles = new[] { 0, 1, 2 },
        });
        model.Animations.Add(Clip("idle", (0f, 0f), (1f, 0f), (2f, 0f)));
        model.Animations.Add(Clip("claw", (0f, 0f), (.4f, 20f), (.6f, -90f), (1f, -90f), (1.6f, 0f)));
        model.Animations.Add(Clip("ritual", (0f, 0f), (.5f, -10f), (.9f, -45f), (1.2f, -45f), (2f, 0f)));
        model.Animations.Add(Clip("hurt", (0f, 0f), (.1f, 40f), (.6f, 40f), (1.2f, 0f)));
        model.Animations.Add(Clip("death", (0f, 0f), (1f, 80f), (2f, 80f)));
        return model;
    }

    private static float[] Moved(float y) => new[] { 1f, 0, 0, 0, 0, 1f, 0, 0, 0, 0, 1f, 0, 0, y, 0, 1f };

    private static GltfModel.Clip Clip(string name, params (float At, float Degrees)[] keys)
    {
        var clip = new GltfModel.Clip { Name = name, Duration = keys[^1].At };
        clip.Channels.Add(new GltfModel.Channel
        {
            Node = 1, Path = 'r', Times = keys.Select(k => k.At).ToArray(),
            Values = keys.SelectMany(k => new[] { MathF.Sin(k.Degrees * MathF.PI / 360f), 0f, 0f, MathF.Cos(k.Degrees * MathF.PI / 360f) }).ToArray(),
        });
        return clip;
    }

    private const string Moves = """
        { "model": "f.gltf", "tall": 1.3, "size": 1, "turn": 0, "idle": "idle", "death": "death", "falls": 2.2,
          "hurt": { "clip": "hurt", "wind": 0, "hit": 0.1, "hold": 0.6 },
          "deeds": { "attack_melee": { "clip": "claw", "wind": 0.4, "hit": 0.6, "hold": 1.0 }, "attack_ranged": { "clip": "ritual", "wind": 0.5, "hit": 0.9, "hold": 1.2 } } }
        """;

    private sealed class Film
    {
        public readonly BossBones Life;
        public Film(BossBones life = null) => Life = life ?? new(Figure(), BossScore.Parse(Moves));
        public readonly float[] At = new float[9];
        public float Now, Fastest;

        public Film Play(float seconds)
        {
            for (float end = Now + seconds; Now < end; Now += Frame)
            {
                float before = Arm;
                Life.Step(Now);
                Life.Shape(0, 3, At);
                if (Now > 0f) Fastest = Math.Max(Fastest, Math.Abs(Arm - before));
            }
            return this;
        }

        public Film Do(string action, string pose = null) { Life.Act(action, pose, Now); return this; }

        /// <summary>How many degrees the arm points up.</summary>
        public float Arm => MathF.Atan2(At[4] - 1f, -At[5]) * 180f / MathF.PI;
    }

    [Fact]
    public void It_faces_the_fights_camera_and_is_mirrored_as_dd1_shows_its_monsters()
    {
        var film = new Film().Play(.1f);
        Assert.InRange(film.At[5], -1.02f, -.98f);                // the arm points out of the picture: Unity's camera looks along +z
        Assert.InRange(film.At[6] - film.At[3], .099f, .101f);    // turned round without a mirror it would be -.1
        Assert.InRange(film.Life.All().Normals[5], -1.001f, -.99f);
        Assert.Equal(new[] { 0, 2, 1 }, film.Life.Triangles);
    }

    [Fact]
    public void Its_contour_is_as_wide_everywhere_and_does_not_come_apart_at_a_hard_edge()
    {
        // Two leaves that meet in one line, each with a normal of its own.
        var model = Figure();
        var skin = model.Primitives[0];
        skin.Positions = new[] { 0f, 0f, 0f, 0f, 1f, 0f, 1f, 0f, 0f, 0f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f };
        skin.Normals = new[] { 0f, 0f, 1f, 0f, 0f, 1f, 0f, 0f, 1f, 1f, 0f, 0f, 1f, 0f, 0f, 1f, 0f, 0f };
        (skin.Uv, skin.Joints, skin.Triangles) = (new float[12], new int[24], new[] { 0, 1, 2, 3, 4, 5 });
        skin.Weights = Enumerable.Range(0, 24).Select(i => i % 4 == 0 ? 1f : 0f).ToArray();
        var life = new BossBones(model, BossScore.Parse(Moves));
        life.Step(0f);
        var (at, normals, contour) = life.All();
        for (int v = 0; v < 6; v++)
            Assert.InRange(MathF.Sqrt(Enumerable.Range(v * 3, 3).Sum(i => (contour[i] - at[i]) * (contour[i] - at[i]))), BossBones.Line * .99f, BossBones.Line * 1.01f);
        for (int i = 0; i < 6; i++) Assert.Equal(contour[i], contour[i + 9], 5);
        Assert.NotEqual(normals[2], normals[11], 2);
    }

    [Fact]
    public void A_corner_that_several_joints_hold_lies_between_where_each_would_have_it()
    {
        static GltfModel Held(params float[] weights)
        {
            var model = Figure();
            var skin = model.Primitives[0];
            (skin.Joints, skin.Weights) = (new[] { 0, 0, 0, 0, 0, 1, 0, 0, 1, 0, 0, 0 }, new[] { 1f, 0, 0, 0 }.Concat(weights).Concat(new[] { 1f, 0, 0, 0 }).ToArray());
            return model;
        }
        float[] At(params float[] weights)
        {
            var life = new BossBones(Held(weights), BossScore.Parse(Moves));
            life.Act("melee", "attack_melee", 0f);
            for (float t = 0f; t < .3f; t += Frame) life.Step(t);
            return life.All().Places;
        }
        float[] foot = At(1f, 0f, 0f, 0f), arm = At(0f, 1f, 0f, 0f), both = At(.25f, .75f, 0f, 0f), parts = At(1f, 3f, 0f, 0f), split = At(.1f, .75f, .15f, 0f);
        for (int i = 3; i < 6; i++)
        {
            Assert.InRange(both[i] - (foot[i] * .25f + arm[i] * .75f), -5e-3f, 5e-3f);       // the back is nearly straight: what bends it is not a mix
            Assert.Equal(both[i], parts[i], 5);                                              // weights need not add up to 1
            Assert.Equal(both[i], split[i], 5);                                              // nor be told in one piece
        }
        Assert.True(Math.Abs(arm[4] - foot[4]) + Math.Abs(arm[5] - foot[5]) > .5f);          // and it was worth asking
    }

    [Fact]
    public void It_can_stand_anywhere_in_its_own_measure()
    {
        BossBones here = new(Figure(), BossScore.Parse(Moves)), there = new(Figure(), BossScore.Parse(Moves)) { Moved = (2f, -3f, 5f) };
        here.Step(.1f);
        there.Step(.1f);
        var (at, normals, contour) = here.All();
        var (moved, same, line) = there.All();
        for (int i = 0; i < 9; i++)
        {
            float by = i % 3 == 0 ? 2f : i % 3 == 1 ? -3f : 5f;
            Assert.Equal(at[i] + by, moved[i], 5);
            Assert.Equal(contour[i] + by, line[i], 5);
            Assert.Equal(normals[i], same[i], 6);
        }
    }

    [Fact]
    public void The_blow_is_there_with_the_camera_and_stays_until_it_leaves()
    {
        var film = new Film().Play(.5f).Do("ready_melee", "attack_melee").Play(1f);
        Assert.InRange(film.Arm, -21f, -10f);                     // wound up, and not quite still
        film.Do("melee", "attack_melee").Play(BossLife.Lands + .02f);
        Assert.InRange(film.Arm, 87f, 92f);
        film.Play(1.3f);
        Assert.InRange(film.Arm, 87f, 92f);
        film.Life.LetGo(film.Now);
        film.Play(BossLife.Returns);
        Assert.InRange(film.Arm, -3f, 3f);
    }

    [Fact]
    public void Each_of_dd1s_poses_has_a_clip_of_its_own()
    {
        Assert.InRange(new Film().Play(.3f).Do("special", "attack_ranged").Play(.2f).Arm, 42f, 48f);
        Assert.InRange(new Film().Play(.3f).Do("melee", "attack_melee").Play(.2f).Arm, 87f, 92f);
        Assert.InRange(new Film().Play(.3f).Do("special", "attack_unheard_of").Play(.2f).Arm, 87f, 92f);      // rather some blow than none
    }

    [Fact]
    public void Letting_go_too_early_does_not_cut_the_blow_short()
    {
        var film = new Film().Play(.3f).Do("melee", "attack_melee");
        film.Life.LetGo(film.Now);
        film.Play(.4f);
        Assert.InRange(film.Arm, 87f, 92f);
        film.Play(1f);
        Assert.InRange(film.Arm, -3f, 3f);
    }

    [Fact]
    public void Nothing_jumps_when_one_movement_breaks_off_another()
    {
        var film = new Film().Play(.7f);
        foreach (var (action, pose) in new[] { ("ready_melee", "attack_melee"), ("hurt", null), ("ready_special", "attack_ranged"), ("idle", null), ("dodge", null), ("hurt", null), ("idle", null), ("death", null) })
        {
            film.Do(action, pose);
            film.Fastest = 0f;
            film.Play(.07f);
            Assert.True(film.Fastest < 16f, $"{action}: {film.Fastest} degrees in one picture");       // at a jump it would be 40 to 130
        }
    }

    [Fact]
    public void A_dodge_goes_only_a_part_of_the_way_and_comes_back()
    {
        var film = new Film().Play(.5f).Do("dodge").Play(.2f);
        Assert.InRange(film.Arm, -28f, -18f);
        film.Play(.6f);
        Assert.InRange(film.Arm, -1f, 1f);
    }

    [Fact]
    public void The_fallen_stay_down_and_the_reset_ones_stand()
    {
        var film = new Film().Play(.2f).Do("death").Play(3f);
        Assert.InRange(film.Arm, -81f, -79f);
        film.Life.Reset();
        film.Play(.1f);
        Assert.InRange(film.Arm, -1f, 1f);
    }

    [Fact]
    public void A_blow_throws_it_away_from_the_heroes()
    {
        var (hit, calm) = (new Film().Play(.5f).Do("hurt"), new Film().Play(.5f).Do("hurt"));
        hit.Life.Struck(hit.Now, .1f, 10f, .07f);
        hit.Play(.14f); calm.Play(.14f);
        Assert.True(hit.At[3] - calm.At[3] > .08f);
        Assert.True(hit.At[0] - calm.At[0] < hit.At[3] - calm.At[3]);
    }

    [Theory]
    [InlineData("\"hold\": 1.0", "\"hold\": 9.0")]                // beyond the clip
    [InlineData("\"wind\": 0.4", "\"wind\": 0.8")]                // after the blow
    [InlineData("\"clip\": \"claw\"", "\"clip\": \"nothing\"")]
    [InlineData("\"tall\": 1.3", "\"tall\": \"high\"")]
    [InlineData("\"model\": \"f.gltf\"", "\"model\": \"../f.gltf\"")]
    [InlineData("\"death\": \"death\",", "")]
    public void Wrong_moves_are_refused(string right, string wrong)
    {
        Assert.Contains(right, Moves);
        Assert.ThrowsAny<FormatException>(() => new BossBones(Figure(), BossScore.Parse(Moves.Replace(right, wrong))));
    }

    [Fact]
    public void What_becomes_something_else_sinks_and_what_it_becomes_rises()
    {
        string both = Moves.Replace("\"falls\": 2.2,", "\"falls\": 2.2, \"comes\": \"ritual\", \"leaves\": \"claw\",");
        var life = new BossBones(Figure(), BossScore.Parse(both));
        Assert.Equal((2f, 1.6f), (life.ComesFor, life.LeavesFor));
        var film = new Film(life).Do("comes").Play(.9f);
        Assert.InRange(film.Arm, 44f, 46f);                              // the clip itself, from its first moment
        film.Do("idle").Play(1f);
        Assert.InRange(film.Arm, -1f, 1f);
        film.Do("leaves").Play(.4f);
        Assert.InRange(film.Arm, -21f, -19f);
        // Without such clips it stands there as ever.
        Assert.InRange(new Film().Do("comes").Play(.9f).Arm, -1f, 1f);
        Assert.InRange(new Film().Do("leaves").Play(.4f).Arm, -1f, 1f);
        Assert.ThrowsAny<FormatException>(() => new BossBones(Figure(), BossScore.Parse(both.Replace("\"comes\": \"ritual\"", "\"comes\": \"nowhere\""))));
    }

    [Theory]
    [InlineData('A')]
    [InlineData('B')]
    [InlineData('C')]
    public void Every_skill_of_a_boss_with_a_skeleton_has_its_clip(char tier)
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder != null && !Directory.Exists(Path.Combine(folder.FullName, "tools", "figure3d", "moves"))) folder = folder.Parent;
        var files = Directory.GetFiles(Path.Combine(folder!.FullName, "tools", "figure3d", "moves"), "*.json");
        Assert.NotEmpty(files);
        foreach (string file in files)
        {
            var score = BossScore.Parse(File.ReadAllText(file));
            // Brigand Vvulf comes once, with his keg: both have one strength only.
            var art = Dd1MonsterArt.Read(Dd1TestInstall.Find(), Path.GetFileNameWithoutExtension(file), file.Contains("brigand_") ? 'D' : tier);
            Assert.True(art != null, file);
            // The Hag's pot has a skill in DD1 that nobody has drawn. The Siren's song shows a mermaid there; her figure sings it as herself.
            bool Drawn(string pose) => Dd1MonsterArt.Pose(Dd1TestInstall.Find(), Path.GetFileNameWithoutExtension(file), pose) is var sheet && File.Exists(Path.Combine(sheet.Folder, sheet.Stem + ".skel"));
            // "defend" is being struck, and how he ducks from his own bombs: every figure has that.
            var poses = art.Skills.Select(skill => art.Of(skill).Pose).Where(pose => pose != null && pose != "defend" && Drawn(pose)).Distinct().ToList();
            Assert.Equal(file.Contains("cauldron") || file.Contains("barrel"), poses.Count == 0);     // DD1 names no pose for the keg's blast
            Assert.All(poses, pose => Assert.True(BossMotion.ActionFor(pose, false) is "melee" or "special", pose));
            Assert.All(poses, pose => Assert.True(score.Deeds.ContainsKey(pose), $"{file}: {pose}"));
        }
    }
}

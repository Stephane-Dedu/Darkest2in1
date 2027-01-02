using System;
using DarkestDungeon3.Core.Dd1;
using DarkestDungeon3.Core.Presentation;
using Xunit;

namespace DarkestDungeon3.Core.Tests;

public class BossClothTests
{
    private static float[] Turned(float degrees) => new[] { (float)Math.Sin(degrees * Math.PI / 360.0), 0f, 0f, (float)Math.Cos(degrees * Math.PI / 360.0) };
    private static float Degrees(float[] turn) => (float)(2.0 * Math.Atan2(turn[0], turn[3]) * 180.0 / Math.PI);

    private static GltfModel Model(string clip, float seconds, Func<float, float> degrees)
    {
        var model = new GltfModel();
        model.Nodes.Add(new GltfModel.Node { Name = "spine_01" });
        model.Nodes.Add(new GltfModel.Node { Name = "sleeve_l_0_1" });
        var it = new GltfModel.Clip { Name = clip, Duration = seconds };
        int many = (int)Math.Round(seconds * 30f) + 1;
        for (int node = 0; node < 2; node++)
        {
            var channel = new GltfModel.Channel { Node = node, Path = 'r', Times = new float[many], Values = new float[many * 4] };
            for (int i = 0; i < many; i++)
            {
                channel.Times[i] = i / 30f;
                Turned(degrees(i / 30f)).CopyTo(channel.Values, i * 4);
            }
            it.Channels.Add(channel);
        }
        model.Animations.Add(it);
        return model;
    }

    private static float At(GltfModel model, int node, float time)
    {
        var turn = new float[4];
        GltfModel.Sample(model.Animations[0].Channels[node], time, turn);
        return Degrees(turn);
    }

    [Fact]
    public void WhatHangsIsKnownByItsName()
    {
        foreach (string loose in new[] { "flap_l_0_1", "beard0_1", "sleeve_r_3_0", "scroll1_6", "hair2_1", "taila_2", "tatters_0" }) Assert.True(BossCloth.Hangs(loose), loose);
        foreach (string body in new[] { "spine_02", "upperarm_l", "hand_r", "tail_2", "arm0_1", "col_4", "cleaver", "fore_l", null }) Assert.False(BossCloth.Hangs(body), body);
    }

    [Fact]
    public void ABlowDoesNotTurnASleeveInsideOut()
    {
        // thrown up in one picture, and back again
        float Whips(float t) => t < .03f ? 0f : t < .14f ? 170f : 20f;
        var model = BossCloth.Calm(Model("boss_hurt", 1.4f, Whips));
        float most = 0f, last = 0f;
        for (float t = 0f; t <= 1.4f; t += 1f / 60f)
        {
            float now = At(model, 1, t);
            Assert.True(Math.Abs(now - last) * 60f <= BossCloth.Fastest * 1.02f, $"{Math.Abs(now - last) * 60f} degrees a second at {t}");
            (most, last) = (Math.Max(most, now), now);
        }
        Assert.InRange(most, 15f, 75f);                 // it is still seen to swing
        Assert.Equal(20f, At(model, 1, 1.4f), 0);       // and ends where the clip wants it
        Assert.Equal(170f, At(model, 0, .1f), 0);       // the body itself is thrown as before
    }

    [Fact]
    public void AClipThatGoesRoundHasNoJumpInIt()
    {
        float Breathes(float t) => 12f * (float)Math.Sin(t * 2.0 * Math.PI / 4.0 + .7);
        var model = BossCloth.Calm(Model("boss_idle", 4f, Breathes));
        Assert.Equal(At(model, 1, 4f), At(model, 1, 0f), 2);
        float most = 0f;
        for (float t = 0f; t < 4f; t += .05f) most = Math.Max(most, Math.Abs(At(model, 1, t) - Breathes(t)));
        Assert.InRange(most, 0f, 2.5f);
    }
}

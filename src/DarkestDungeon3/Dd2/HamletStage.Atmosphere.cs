using DarkestDungeon3.Core.Dd1; // woven
using DarkestDungeon3.Core.Dungeon; // woven
using DarkestDungeon3.Runtime; // woven
using DarkestDungeon3.Ui; // woven
using Newtonsoft.Json.Linq; // woven
using System.Collections.Generic; // woven
using System.Collections; // woven
using System.Diagnostics; // woven
using System.IO; // woven
using System.Linq; // woven
using System.Reflection; // woven
using System.Security.Cryptography; // woven
using System.Threading.Tasks; // woven
using System.Threading; // woven
using System; // woven
using UnityEngine.AddressableAssets; // woven
using UnityEngine.ResourceManagement.AsyncOperations; // woven
using DarkestDungeon3.Core.Presentation;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkestDungeon3.Dd2;

internal sealed partial class HamletStage
{
    private Material _smokeMaterial;

    private void AddDepthMist(int layer)
    {
        const int width=192,height=64;
        var texture=new Texture2D(width,height,TextureFormat.RGBA32,false,false)
        { name="Hamlet soft distant mist",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear };
        var pixels=new Color32[width*height];
        for (int y=0;y<height;y++) for (int x=0;x<width;x++)
        {
            float u=x/(float)(width-1),v=y/(float)(height-1);
            float ridge=.49f+.065f*Mathf.Sin(u*17)+.035f*Mathf.Cos(u*29);
            float alpha=Mathf.Exp(-Mathf.Pow((v-ridge)/.22f,2))*Mathf.Pow(Mathf.Sin(u*Mathf.PI),.7f);
            alpha*=Mathf.Clamp01(v*9)*Mathf.Clamp01((1-v)*9);
            pixels[y*width+x]=new Color32(47,59,77,(byte)(255*alpha));
        }
        texture.SetPixels32(pixels); texture.Apply(false,true); _details.Add(texture);
        foreach (var band in HamletSetDressing.Mists)
        {
            var material=new Material(Shader.Find("Sprites/Default"))
            { name="Hamlet distant mist band",mainTexture=texture,color=new Color(1,1,1,band.Opacity) };
            _details.Add(material);
            var mesh=new Mesh { name=material.name,
                vertices=new[] { new Vector3(band.X-band.Width/2,band.Y-band.Height/2,band.Z),
                    new Vector3(band.X-band.Width/2,band.Y+band.Height/2,band.Z),
                    new Vector3(band.X+band.Width/2,band.Y+band.Height/2,band.Z),
                    new Vector3(band.X+band.Width/2,band.Y-band.Height/2,band.Z) },
                uv=new[] { Vector2.zero,Vector2.up,Vector2.one,Vector2.right },triangles=new[] { 0,1,2,0,2,3 } };
            _details.Add(mesh); Surface(mesh,material,layer);
        }
    }

    private void AddChimneySmoke(Transform building, Vector3 localTop, int layer = 0, Color? tint = null)
    {
        if (_smokeMaterial == null)
        {
            var texture = new Texture2D(64, 64, TextureFormat.RGBA32, mipChain: false) { name = "Hamlet soft smoke",
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[4096];
            for (int y = 0; y < 64; y++)
            {
                for (int x = 0; x < 64; x++)
                {
                    float u = ((float)x + 0.5f) / 64f * 2f - 1f;
                    float v = ((float)y + 0.5f) / 64f * 2f - 1f;
                    float radius = Mathf.Sqrt(u * u + v * v);
                    float edge = Mathf.Clamp01((1f - radius) * 2.5f);
                    float grain = 0.78f + 0.12f * Mathf.Sin(u * 17f + v * 7f) + 0.1f * Mathf.Sin(u * 9f - v * 13f);
                    pixels[y * 64 + x] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue,
                        (byte)(190f * edge * edge * grain));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            _details.Add(texture);
            _smokeMaterial = new Material(Shader.Find("Sprites/Default")) { name = "Hamlet chimney smoke",
                mainTexture = texture };
            _details.Add(_smokeMaterial);
        }
        var obj = new GameObject("Hamlet chimney smoke");
        obj.layer = layer;
        obj.transform.SetParent(_root, worldPositionStays: false);
        obj.transform.position = building.TransformPoint(localTop) + Vector3.up * 0.12f;
        var particles = obj.AddComponent<ParticleSystem>();
        particles.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.loop = true;
        main.prewarm = true;
        main.duration = 6f;
        main.maxParticles = 20;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.useUnscaledTime = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, 0.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.4f, 0.75f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, (float)Math.PI * 2f);
        main.startColor = tint ?? new Color(0.46f, 0.48f, 0.52f, 0.2f);
        var emission = particles.emission;
        emission.rateOverTime = 2f;
        var shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 8f;
        shape.radius = 0.08f;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        var wind = particles.velocityOverLifetime;
        wind.enabled = true;
        wind.space = ParticleSystemSimulationSpace.World;
        wind.x = 0.16f;
        wind.y = 0f;
        wind.z = 0.025f;
        var growth = particles.sizeOverLifetime;
        growth.enabled = true;
        growth.size = new ParticleSystem.MinMaxCurve(1f,
            new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 2.8f)));
        var fade = particles.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.8f, 0.15f), new GradientAlphaKey(0.5f, 0.5f),
            new GradientAlphaKey(0f, 1f) });
        fade.color = new ParticleSystem.MinMaxGradient(gradient);
        var component = particles.GetComponent<ParticleSystemRenderer>();
        component.sharedMaterial = _smokeMaterial;
        component.renderMode = ParticleSystemRenderMode.Billboard;
        component.shadowCastingMode = ShadowCastingMode.Off;
        component.receiveShadows = false;
        if (MotionEnabled) particles.Play();
    }

    private void ApplyMotion()
    {
        if (_root==null) return;
        foreach (var particles in _root.GetComponentsInChildren<ParticleSystem>())
            if (MotionEnabled) particles.Play();
            else particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        MoveCamera(1);
    }
}

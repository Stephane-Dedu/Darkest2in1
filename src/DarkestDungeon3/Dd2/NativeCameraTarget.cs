using System;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace DarkestDungeon3.Dd2;

// Cameras sharing DD2's renderer avoid reallocating its attachments when their target descriptors match.
internal sealed class NativeCameraTarget
{
    private Camera _nativeView;
    private RenderPipelineAsset _nativePipeline;
    private GraphicsFormat _nativeFormat;
    private bool _nativeHdr;

    internal bool Match(Camera camera, RenderTexture target)
    {
        var native = View(camera);
        camera.allowHDR = native != null && native.allowHDR;
        var format = Format(native);
        int width = Mathf.Max(1, Screen.width), height = Mathf.Max(1, Screen.height);
        if (target.width == width && target.height == height && target.graphicsFormat == format && target.IsCreated())
            return false;
        camera.targetTexture = null;
        target.Release();
        target.width = width;
        target.height = height;
        target.graphicsFormat = format;
        if (!target.Create()) throw new InvalidOperationException("Could not allocate the native-size camera target");
        camera.targetTexture = target;
        return true;
    }

    internal Camera View(Camera owned)
    {
        if (_nativeView!=null && _nativeView.isActiveAndEnabled && _nativeView.targetTexture==null) return _nativeView;
        return _nativeView=Camera.main ?? Camera.allCameras.FirstOrDefault(c=>c!=owned && c.targetTexture==null);
    }

    internal GraphicsFormat Format(Camera native)
    {
        var pipeline=GraphicsSettings.currentRenderPipeline;
        bool cameraHdr=native!=null && native.allowHDR;
        if (_nativeFormat!=GraphicsFormat.None && pipeline==_nativePipeline && cameraHdr==_nativeHdr) return _nativeFormat;
        _nativePipeline=pipeline; _nativeHdr=cameraHdr;
        var type=pipeline?.GetType();
        bool hdr=cameraHdr && (bool?)(type?.GetProperty("supportsHDR")?.GetValue(pipeline))==true;
        var precision=type?.GetProperty("hdrColorBufferPrecision")?.GetValue(pipeline);
        var urp=Type.GetType("UnityEngine.Rendering.Universal.UniversalRenderPipeline, Unity.RenderPipelines.Universal.Runtime");
        var choose=urp?.GetMethod("MakeRenderTextureGraphicsFormat",BindingFlags.Static|BindingFlags.NonPublic);
        return _nativeFormat=choose!=null && precision!=null
            ? (GraphicsFormat)choose.Invoke(null,new[] { (object)hdr,precision,Graphics.preserveFramebufferAlpha })
            : SystemInfo.GetGraphicsFormat(hdr?DefaultFormat.HDR:DefaultFormat.LDR);
    }
}

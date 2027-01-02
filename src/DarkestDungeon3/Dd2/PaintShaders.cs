using System;
using DarkestDungeon3.Runtime;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace DarkestDungeon3.Dd2;

/// <summary>DD2's two shaders the places are painted with. What Unity does not find by name comes out of DD2's own files.</summary>
internal sealed class PaintShaders
{
    private AsyncOperationHandle<Shader> _plainRead, _colouredRead;

    /// <summary>A picture and one colour, without light.</summary>
    internal Shader Plain { get; private set; }

    /// <summary>The same with the mesh's own colours. Null: DD2 has none that runs here.</summary>
    internal Shader Coloured { get; private set; }

    /// <summary>They are there. Until then it is asked again in every frame.</summary>
    internal bool Ready()
    {
        if (!_colouredRead.IsValid() && Coloured == null)
        {
            Coloured = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (Coloured == null) _colouredRead = NativeAssets.Load<Shader>(
                "Packages/com.unity.render-pipelines.universal/Shaders/Particles/ParticlesUnlit.shader");
        }
        if (_colouredRead.IsValid() && !_colouredRead.IsDone) return false;
        if (_colouredRead.IsValid() && _colouredRead.Status == AsyncOperationStatus.Succeeded)
            Coloured = _colouredRead.Result;
        if (Coloured != null && !Coloured.isSupported) Coloured = null;
        if (Plain != null && Plain.isSupported) return true;
        if (!_plainRead.IsValid())
        {
            Plain = Shader.Find("Universal Render Pipeline/Unlit");
            if (Plain != null && Plain.isSupported) return true;
            _plainRead = NativeAssets.Load<Shader>("Packages/com.unity.render-pipelines.universal/Shaders/Unlit.shader");
        }
        if (!_plainRead.IsDone) return false;
        if (_plainRead.Status == AsyncOperationStatus.Succeeded) Plain = _plainRead.Result;
        if (Plain == null || !Plain.isSupported)
            throw new InvalidOperationException("DD2 unlit scenery shader is unavailable");
        return true;
    }

    internal void Release()
    {
        if (_colouredRead.IsValid()) Addressables.Release(_colouredRead);
        _colouredRead = default;
        Coloured = null;
        if (_plainRead.IsValid()) Addressables.Release(_plainRead);
        _plainRead = default;
        Plain = null;
    }
}

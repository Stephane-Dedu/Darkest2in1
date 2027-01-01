using DarkestDungeon3.Runtime;
using DarkestDungeon3.Ui;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkestDungeon3.Dd2;

/// <summary>The dark round the party in a fight: the same veil as on the road over the scene, and a thinner one over whoever stands
/// in it, as in DD1. DD2's flames, numbers and marks come after them and stay bright.</summary>
internal static class FightDark
{
    /// <summary>The order of the see-through things in a fight, all of them before DD2's own (3000).</summary>
    internal const int SceneQueue = 2501, MonstersQueue = 2503, Queue = 2504;
    private const int BehindQueue = 2502;
    private const int Columns = 30, Rows = 20;
    private const float Margin = 0.25f;   // past the page, for a window of another shape

    private const int Corners = (Columns + 1) * (Rows + 1);
    private static readonly Color[] Veil = new Color[Corners];      // black; only how much of it changes
    private static readonly float[] AtX = new float[Corners], AtY = new float[Corners], OnFigures = new float[Corners], OnScene = new float[Corners];
    private static Material _paint, _paintBehind;
    private static Mesh _sheet, _behind;
    private static int _frame = -1;

    static FightDark()
    {
        for (int i = 0; i < Corners; i++)
        {
            AtX[i] = Gui.W * (i % (Columns + 1) * (1f + 2f * Margin) / Columns - Margin);
            AtY[i] = Gui.H * (i / (Columns + 1) * (1f + 2f * Margin) / Rows - Margin);
        }
    }

    /// <param name="scene">The picture of the place behind the fighters, as this camera sees it.</param>
    internal static void Draw(Camera camera, int layer, Transform scene)
    {
        if (Driver.Instance?.Expedition is not { } exp) return;
        if (_paint == null)
        {
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return;
            _paint = new Material(shader) { name = "DD3 fight dark", mainTexture = Texture2D.whiteTexture, renderQueue = Queue,
                hideFlags = HideFlags.HideAndDontSave };
            _paintBehind = new Material(_paint) { name = "DD3 fight dark behind", renderQueue = BehindQueue, hideFlags = HideFlags.HideAndDontSave };
        }
        if (_sheet == null) _sheet = Sheet();
        if (_behind == null) _behind = Sheet();
        if (_frame != Time.frameCount)
        {
            _frame = Time.frameCount;
            Darkness.Now(ExpeditionViewStage.Instance?.TorchOver(exp.Light) ?? exp.Light).Veils(AtX, AtY, OnFigures, OnScene);
            Lay(OnFigures, _sheet);
            Lay(OnScene, _behind);
        }
        Hang(camera, layer, _sheet, _paint, camera.nearClipPlane * 1.5f + 0.01f);
        // Just before the scene, so that only what no fighter covers is darkened by it.
        if (scene != null) Hang(camera, layer, _behind, _paintBehind, Vector3.Dot(scene.position - camera.transform.position, camera.transform.forward) * .985f);
    }

    private static void Hang(Camera camera, int layer, Mesh sheet, Material paint, float away)
    {
        var view = camera.transform;
        float page = Mathf.Min(Screen.width / Gui.W, Screen.height / Gui.H);
        float unit = 2f * away * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * page / Screen.height;
        Graphics.DrawMesh(sheet, Matrix4x4.TRS(view.position + view.forward * away, view.rotation, new Vector3(unit, unit, 1f)),
            paint, layer, camera, 0, null, ShadowCastingMode.Off, receiveShadows: false);
    }

    private static void Lay(float[] dark, Mesh sheet)
    {
        for (int i = 0; i < dark.Length; i++) Veil[i].a = dark[i];
        sheet.colors = Veil;
    }

    private static Mesh Sheet()
    {
        var corners = new Vector3[Corners];
        for (int i = 0; i < corners.Length; i++) corners[i] = new Vector3(AtX[i] - Gui.W / 2f, Gui.H / 2f - AtY[i], 0f);
        var faces = new int[Columns * Rows * 6];
        for (int row = 0, n = 0; row < Rows; row++)
            for (int column = 0; column < Columns; column++)
            {
                int a = row * (Columns + 1) + column, b = a + 1, c = a + Columns + 1, d = c + 1;
                (faces[n++], faces[n++], faces[n++], faces[n++], faces[n++], faces[n++]) = (a, b, d, d, c, a);
            }
        var sheet = new Mesh { name = "DD3 fight dark", hideFlags = HideFlags.HideAndDontSave, vertices = corners, triangles = faces };
        sheet.MarkDynamic();
        return sheet;
    }
}

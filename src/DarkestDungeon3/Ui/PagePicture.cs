using System;
using DarkestDungeon3.Dd2;
using UnityEngine;

namespace DarkestDungeon3.Ui;

/// <summary>A part of a page drawn into a picture of its own.</summary>
internal static class PagePicture
{
    /// <summary>A whole page at this opacity. It is put together first: its parts one by one would show through each other.</summary>
    public static void Fade(float shown, Action draw)
    {
        var page = RenderTexture.GetTemporary(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
        try
        {
            Paint(page, draw);
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, shown);
            GUI.DrawTextureWithTexCoords(new Rect(0, 0, Gui.W, Gui.H), page, FightBackdropLayout.Canvas(page.width, page.height));
            GUI.color = old;
        }
        finally { RenderTexture.ReleaseTemporary(page); }
    }

    /// <summary>Draw a part of the page into a picture of the whole window, however fine that is. Unity lays the interface out
    /// in the pixels of the picture it draws into, and only the window's own size is known to come out whole: a finer
    /// picture is put together from pieces of that size.</summary>
    public static void Paint(RenderTexture picture, Action draw)
    {
        int wide = Screen.width, high = Screen.height;
        if (picture.width == wide && picture.height == high)
        {
            PaintPiece(picture, Matrix4x4.identity, draw);
            return;
        }
        var fine = new Vector3((float)picture.width / wide, (float)picture.height / high, 1f);
        var piece = RenderTexture.GetTemporary(wide, high, 0, picture.format);
        try
        {
            for (int top = 0; top < picture.height; top += high)
                for (int left = 0; left < picture.width; left += wide)
                {
                    PaintPiece(piece, Matrix4x4.TRS(new Vector3(-left, -top, 0f), Quaternion.identity, fine), draw);
                    int w = Mathf.Min(wide, picture.width - left), h = Mathf.Min(high, picture.height - top);
                    Graphics.CopyTexture(piece, 0, 0, 0, high - h, w, h, picture, 0, 0, left, picture.height - top - h);
                }
        }
        finally { RenderTexture.ReleaseTemporary(piece); }
    }

    /// <summary>One picture of the window's size: the page through <paramref name="part"/>, in the picture's pixels.</summary>
    private static void PaintPiece(RenderTexture picture, Matrix4x4 part, Action draw)
    {
        var previous = RenderTexture.active;
        var color = GUI.color;
        var canvas = GUI.matrix;
        bool pushed = false;
        try
        {
            RenderTexture.active = picture;
            GL.PushMatrix();
            pushed = true;
            GL.LoadPixelMatrix(0f, Screen.width, Screen.height, 0f);
            GUI.matrix = Matrix4x4.identity;
            GUI.matrix = part * canvas;
            GL.Clear(clearDepth: true, clearColor: true, Color.black);
            GUI.color = Color.white;
            draw();
        }
        finally
        {
            GUI.color = color;
            if (pushed) GL.PopMatrix();
            RenderTexture.active = previous;
            GUI.matrix = Matrix4x4.identity;
            GUI.matrix = canvas;
        }
    }
}

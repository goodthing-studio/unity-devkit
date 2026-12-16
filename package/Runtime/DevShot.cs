using System;
using System.IO;
using UnityEngine;

namespace Devkit
{
    /// <summary>Screenshots. The game sets Source to the texture it renders into (recommended: the whole frame incl. UI);
    /// otherwise Camera.main is rendered into a temporary texture.</summary>
    public static class DevShot
    {
        public static Func<Texture> Source;

        public static string Save(string path, int maxWidth)
        {
            var tex = Source?.Invoke();
            RenderTexture tmp = null;
            if (tex == null)
            {
                var cam = Camera.main ?? UnityEngine.Object.FindFirstObjectByType<Camera>();
                if (cam == null) throw new InvalidOperationException("no DevShot.Source and no camera");
                tmp = RenderTexture.GetTemporary(Screen.width > 0 ? Screen.width : 1920, Screen.height > 0 ? Screen.height : 1080, 24);
                var old = cam.targetTexture; cam.targetTexture = tmp; cam.Render(); cam.targetTexture = old;
                tex = tmp;
            }
            int w = tex.width, h = tex.height;
            if (maxWidth > 0 && w > maxWidth) { h = Mathf.RoundToInt(h * (float)maxWidth / w); w = maxWidth; }
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, QualitySettings.activeColorSpace == ColorSpace.Linear ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear);
            Graphics.Blit(tex, rt);
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var t2 = new Texture2D(w, h, TextureFormat.RGB24, false);
            t2.ReadPixels(new Rect(0, 0, w, h), 0, 0); t2.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt); if (tmp) RenderTexture.ReleaseTemporary(tmp);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            File.WriteAllBytes(path, t2.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t2);
            return path;
        }
    }
}

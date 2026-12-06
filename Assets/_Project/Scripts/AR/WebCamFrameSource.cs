using System;
using UnityEngine;

namespace FitBeasts.AR
{
    /// <summary>Front (selfie) camera frames for the exercise phase, after the AR session is paused.
    /// Downscales to ~320 px wide and converts to top-row-first RGBA32 for MediaPipe.</summary>
    public sealed class WebCamFrameSource : IFrameSource
    {
        public WebCamTexture Cam { get; }
        private Texture2D _tex; private Color32[] _buf; private readonly int _targetWidth;
        public Texture2D Texture => _tex; public int Width => _tex ? _tex.width : 0; public int Height => _tex ? _tex.height : 0;
        public bool Mirrored { get; }
        public int SuggestedRotationCcw => Cam != null ? (360 - Cam.videoRotationAngle) % 360 : 0;
        public bool Ready => Cam != null && Cam.isPlaying && Cam.width > 16;

        public static string FrontCameraName()
        {
            foreach (var d in WebCamTexture.devices) if (d.isFrontFacing) return d.name;
            return WebCamTexture.devices.Length > 0 ? WebCamTexture.devices[0].name : null;
        }

        public WebCamFrameSource(int targetWidth = 320)
        {
            _targetWidth = targetWidth; string name = FrontCameraName();
            if (name == null) throw new InvalidOperationException("No camera found on this device.");
            foreach (var d in WebCamTexture.devices) if (d.name == name) Mirrored = d.isFrontFacing;
            Cam = new WebCamTexture(name, 640, 480, 30); Cam.Play();
        }

        public bool TryUpdate()
        {
            if (!Ready || !Cam.didUpdateThisFrame) return false;
            int w = Cam.width, h = Cam.height, step = Mathf.Max(1, w / _targetWidth), ow = w / step, oh = h / step;
            if (_buf == null || _buf.Length != w * h) _buf = new Color32[w * h];
            Cam.GetPixels32(_buf);
            if (_tex == null || _tex.width != ow || _tex.height != oh) { if (_tex) UnityEngine.Object.Destroy(_tex); _tex = new Texture2D(ow, oh, TextureFormat.RGBA32, false); }
            var raw = _tex.GetRawTextureData<Color32>(); bool flip = !Cam.videoVerticallyMirrored;   // GetPixels32 is bottom-row-first
            for (int y = 0; y < oh; y++)
            {
                int sy = (flip ? (oh - 1 - y) : y) * step * w, dy = y * ow;
                for (int x = 0; x < ow; x++) raw[dy + x] = _buf[sy + x * step];
            }
            return true;
        }

        public void Dispose() { if (Cam != null && Cam.isPlaying) Cam.Stop(); if (_tex) UnityEngine.Object.Destroy(_tex); _tex = null; }
    }
}

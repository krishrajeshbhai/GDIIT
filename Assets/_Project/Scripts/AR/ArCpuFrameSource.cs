using System;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace FitBeasts.AR
{
    /// <summary>Pulls CPU frames from the SAME AR Foundation camera used for rendering (no second camera session).</summary>
    public sealed class ArCpuFrameSource : IFrameSource
    {
        private readonly ARCameraManager _cam;
        private readonly int _targetWidth;
        private Texture2D _tex;

        public int Width => _tex ? _tex.width : 0;
        public int Height => _tex ? _tex.height : 0;
        public Texture2D Texture => _tex;
        public int SuggestedRotationCcw => 270; public bool Mirrored => false;

        public ArCpuFrameSource(ARCameraManager cam, int targetWidth = 320) { _cam = cam; _targetWidth = targetWidth; }

        /// <summary>Acquires the latest frame, converts to downscaled RGBA32 (sensor orientation, top-row-first), disposes the native image.</summary>
        public bool TryUpdate()
        {
            if (!_cam.TryAcquireLatestCpuImage(out XRCpuImage image)) return false;
            try
            {
                float scale = (float)_targetWidth / image.width;
                var dims = new Vector2Int(_targetWidth, Mathf.Max(2, Mathf.RoundToInt(image.height * scale)));
                var p = new XRCpuImage.ConversionParams
                {
                    inputRect = new RectInt(0, 0, image.width, image.height),
                    outputDimensions = dims,
                    outputFormat = TextureFormat.RGBA32,
                    transformation = XRCpuImage.Transformation.None
                };
                if (_tex == null || _tex.width != dims.x || _tex.height != dims.y)
                {
                    if (_tex) UnityEngine.Object.Destroy(_tex);
                    _tex = new Texture2D(dims.x, dims.y, TextureFormat.RGBA32, false);
                }
                var raw = _tex.GetRawTextureData<byte>();
                if (raw.Length != image.GetConvertedDataSize(p)) return false;
                image.Convert(p, raw);
                return true;
            }
            catch (Exception e) { Debug.LogWarning("[FitBeasts] CPU image conversion failed: " + e.Message); return false; }
            finally { image.Dispose(); }
        }

        public void Dispose() { if (_tex) UnityEngine.Object.Destroy(_tex); _tex = null; }
    }
}

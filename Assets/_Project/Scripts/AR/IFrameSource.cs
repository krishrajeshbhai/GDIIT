using System;
using UnityEngine;

namespace FitBeasts.AR
{
    /// <summary>A camera frame provider for pose estimation. Texture is RGBA32, top-row-first, in sensor orientation.</summary>
    public interface IFrameSource : IDisposable
    {
        bool TryUpdate();
        Texture2D Texture { get; }
        int Width { get; }
        int Height { get; }
        /// <summary>Counter-clockwise rotation that makes the image upright for a portrait phone.</summary>
        int SuggestedRotationCcw { get; }
        /// <summary>True for the selfie camera: the on-screen preview is shown mirrored.</summary>
        bool Mirrored { get; }
    }
}

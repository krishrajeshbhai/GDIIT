using UnityEngine;

namespace FitBeasts.PoseTracking
{
    /// <summary>MediaPipe BlazePose landmark indices (subset used by exercises).</summary>
    public static class Lm
    {
        public const int Nose = 0, LShoulder = 11, RShoulder = 12, LElbow = 13, RElbow = 14,
            LWrist = 15, RWrist = 16, LHip = 23, RHip = 24, LKnee = 25, RKnee = 26,
            LAnkle = 27, RAnkle = 28;
        public const int Count = 33;
    }

    /// <summary>One inferred pose. Coordinates are normalized image space (x right, y DOWN, 0..1).</summary>
    public sealed class PoseFrame
    {
        public readonly Vector3[] Points = new Vector3[Lm.Count];
        public readonly float[] Visibility = new float[Lm.Count];
        public double Timestamp;      // seconds (Time.realtimeSinceStartupAsDouble)
        public bool HasPose;
        public float Aspect = 1f;     // width/height of the upright image, for undistorted angles

        public float Vis(int i) => Visibility[i];
        public Vector2 P2(int i) => new Vector2(Points[i].x, Points[i].y);
    }

    public static class PoseMath
    {
        /// <summary>MediaPipe returns landmarks in the ORIGINAL (sensor-oriented) image even when it is told to rotate the
        /// image for detection. This maps a normalized point into the upright frame produced by rotating the image
        /// <paramref name="rotationCcw"/> degrees counter-clockwise (y down).</summary>
        public static Vector2 ToUpright(float x, float y, int rotationCcw)
        {
            switch (((rotationCcw % 360) + 360) % 360)
            {
                case 90: return new Vector2(y, 1f - x);
                case 180: return new Vector2(1f - x, 1f - y);
                case 270: return new Vector2(1f - y, x);
                default: return new Vector2(x, y);
            }
        }
    }

    public interface IPoseEstimator : System.IDisposable
    {
        /// <summary>Run inference on an RGBA32 texture. Returns false if no pose / failure.</summary>
        bool Estimate(Texture2D rgba, int rotationDegreesCcw, double timestamp, PoseFrame outFrame);
    }
}

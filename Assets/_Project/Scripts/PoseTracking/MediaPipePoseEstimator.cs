using System;
using Mediapipe;
using Mediapipe.Tasks.Vision.Core;
using Mediapipe.Tasks.Vision.PoseLandmarker;
using UnityEngine;

namespace FitBeasts.PoseTracking
{
    /// <summary>On-device MediaPipe Pose Landmarker (VIDEO mode, synchronous). No frames are stored or uploaded.</summary>
    public sealed class MediaPipePoseEstimator : IPoseEstimator
    {
        private readonly PoseLandmarker _landmarker;
        private PoseLandmarkerResult _result = PoseLandmarkerResult.Alloc(1);
        private long _lastTsMs = -1;

        public MediaPipePoseEstimator(TextAsset modelBytes, bool gpu = false)
        {
            var baseOpts = new Mediapipe.Tasks.Core.BaseOptions(
                gpu ? Mediapipe.Tasks.Core.BaseOptions.Delegate.GPU : Mediapipe.Tasks.Core.BaseOptions.Delegate.CPU,
                modelAssetBuffer: modelBytes.bytes);
            var opts = new PoseLandmarkerOptions(baseOpts, RunningMode.VIDEO, numPoses: 1,
                minPoseDetectionConfidence: 0.5f, minPosePresenceConfidence: 0.5f, minTrackingConfidence: 0.5f);
            _landmarker = PoseLandmarker.CreateFromOptions(opts);
        }

        public bool Estimate(Texture2D rgba, int rotationDegreesCcw, double timestamp, PoseFrame f)
        {
            long ts = (long)(timestamp * 1000.0);
            if (ts <= _lastTsMs) ts = _lastTsMs + 1; // MediaPipe requires strictly increasing timestamps
            _lastTsMs = ts;

            using (var image = new Image(ImageFormat.Types.Format.Srgba, rgba))
            {
                var o = new ImageProcessingOptions(rotationDegrees: rotationDegreesCcw);
                f.HasPose = false;
                if (!_landmarker.TryDetectForVideo(image, ts, o, ref _result)) return false;
            }
            if (_result.poseLandmarks == null || _result.poseLandmarks.Count == 0) return false;
            var lms = _result.poseLandmarks[0].landmarks;
            int n = Mathf.Min(lms.Count, Lm.Count);
            for (int i = 0; i < n; i++)
            {
                var l = lms[i];
                var up = PoseMath.ToUpright(l.x, l.y, rotationDegreesCcw);
                f.Points[i] = new Vector3(up.x, up.y, l.z);
                f.Visibility[i] = l.visibility ?? 0f;
            }
            f.Timestamp = timestamp;
            f.HasPose = true;
            return true;
        }

        public void Dispose() => _landmarker?.Close();
    }
}

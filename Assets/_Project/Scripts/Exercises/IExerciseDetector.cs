using FitBeasts.PoseTracking;

namespace FitBeasts.Exercises
{
    public enum ExerciseState { WaitingForPlayer, Calibrating, Standing, Descending, Bottom, Ascending, TrackingLost }

    [System.Serializable]
    public class ExerciseConfig
    {
        public int TargetReps = 10;               // content-driven, never hardcoded in the detector
        public float MinVisibility = 0.5f;        // landmark confidence needed
        public float StandAngle = 160f;           // knee angle considered "standing"
        public float DepthAngle = 100f;           // knee angle needed for a valid squat
        public float StartDescentAngle = 150f;    // below this => descent started
        public float CalibrationSeconds = 1.0f;   // hold standing, full body visible
        public float RepCooldownSeconds = 0.4f;   // blocks duplicate counts
        public float LostTimeoutSeconds = 0.75f;  // pose missing this long => tracking lost, rep discarded
        public float Smoothing = 0.5f;            // EMA factor (1 = no smoothing)
    }

    public struct ExerciseResult
    {
        public int ValidReps, InvalidReps;
        public ExerciseState State;
        public float KneeAngle;
        public bool TargetReached;
    }

    public interface IExerciseDetector
    {
        void Initialize(ExerciseConfig config);
        void ProcessPose(PoseFrame frame);
        void Reset();
        ExerciseResult GetResult();
        event System.Action<bool> RepCompleted; // true = valid, false = invalid
    }
}

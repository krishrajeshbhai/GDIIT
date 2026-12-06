using System;
using FitBeasts.PoseTracking;
using UnityEngine;

namespace FitBeasts.Exercises
{
    /// <summary>Squat repetition state machine driven only by real pose landmarks (hip-knee-ankle angle).</summary>
    public sealed class SquatDetector : IExerciseDetector
    {
        private ExerciseConfig _c = new ExerciseConfig();
        private ExerciseState _state = ExerciseState.WaitingForPlayer;
        private int _valid, _invalid;
        private float _angle, _minAngleInRep;
        private bool _hasAngle; private float _thighRef;   // standing hip-to-knee height (image units), learned while standing
        private double _calibStart = -1, _lastGood = -1, _lastRep = -1e9;

        public event Action<bool> RepCompleted;

        public void Initialize(ExerciseConfig config) { _c = config ?? new ExerciseConfig(); Reset(); }

        public void Reset()
        {
            _state = ExerciseState.WaitingForPlayer; _valid = _invalid = 0; _hasAngle = false;
            _calibStart = -1; _lastGood = -1; _lastRep = -1e9; _minAngleInRep = 180f; _thighRef = 0;
        }

        public ExerciseResult GetResult() => new ExerciseResult
        {
            ValidReps = _valid, InvalidReps = _invalid, State = _state, KneeAngle = _angle,
            TargetReached = _valid >= _c.TargetReps
        };

        public void ProcessPose(PoseFrame f)
        {
            double t = f.Timestamp;
            if (!TryKneeAngle(f, out float raw))
            {
                if (_lastGood >= 0 && t - _lastGood > _c.LostTimeoutSeconds)
                {
                    // Mid-rep loss is discarded, never counted.
                    _state = _state == ExerciseState.WaitingForPlayer ? _state : ExerciseState.TrackingLost;
                    _calibStart = -1; _hasAngle = false;
                }
                else if (_lastGood < 0) _state = ExerciseState.WaitingForPlayer;
                return;
            }
            _lastGood = t;
            _angle = _hasAngle ? Mathf.Lerp(_angle, raw, _c.Smoothing) : raw;
            _hasAngle = true;

            switch (_state)
            {
                case ExerciseState.WaitingForPlayer:
                case ExerciseState.TrackingLost:
                    _state = ExerciseState.Calibrating; _calibStart = -1; goto case ExerciseState.Calibrating;
                case ExerciseState.Calibrating:
                    if (_angle >= _c.StandAngle)
                    {
                        if (_calibStart < 0) _calibStart = t;
                        if (t - _calibStart >= _c.CalibrationSeconds) _state = ExerciseState.Standing;
                    }
                    else _calibStart = -1;
                    break;
                case ExerciseState.Standing:
                    if (_angle < _c.StartDescentAngle) { _state = ExerciseState.Descending; _minAngleInRep = _angle; }
                    break;
                case ExerciseState.Descending:
                    _minAngleInRep = Mathf.Min(_minAngleInRep, _angle);
                    if (_angle <= _c.DepthAngle) _state = ExerciseState.Bottom;
                    else if (_angle >= _c.StandAngle) FinishRep(t); // came back up without depth
                    break;
                case ExerciseState.Bottom:
                    _minAngleInRep = Mathf.Min(_minAngleInRep, _angle);
                    if (_angle > _c.DepthAngle + 10f) _state = ExerciseState.Ascending;
                    break;
                case ExerciseState.Ascending:
                    if (_angle >= _c.StandAngle) FinishRep(t);
                    else if (_angle <= _c.DepthAngle) _state = ExerciseState.Bottom;
                    break;
            }
        }

        private void FinishRep(double t)
        {
            bool valid = _minAngleInRep <= _c.DepthAngle && t - _lastRep >= _c.RepCooldownSeconds;
            bool cooldownOnly = _minAngleInRep <= _c.DepthAngle && !valid; // duplicate within cooldown: ignore silently
            _state = ExerciseState.Standing; _minAngleInRep = 180f;
            if (cooldownOnly) return;
            if (valid) { _valid++; _lastRep = t; } else _invalid++;
            RepCompleted?.Invoke(valid);
        }

        private bool TryKneeAngle(PoseFrame f, out float angle)
        {
            angle = 0; if (f == null || !f.HasPose) return false;
            float sum = 0; int n = 0;
            if (SideAngle(f, Lm.LHip, Lm.LKnee, Lm.LAnkle, out float a)) { sum += a; n++; }
            if (SideAngle(f, Lm.RHip, Lm.RKnee, Lm.RAnkle, out float b)) { sum += b; n++; }
            if (n == 0) return false;
            angle = sum / n;
            // View-independent depth: how far the hips have dropped towards the knees, relative to the standing thigh height.
            // A phone propped up in FRONT of the player sees the thigh foreshortened, so the 2D knee angle barely changes;
            // the hip drop does. thigh pitch from vertical = acos(drop / standing), equivalent knee angle = 180 - pitch.
            float dy = 0; int m = 0;
            if (f.Vis(Lm.LHip) >= _c.MinVisibility && f.Vis(Lm.LKnee) >= _c.MinVisibility) { dy += f.P2(Lm.LKnee).y - f.P2(Lm.LHip).y; m++; }
            if (f.Vis(Lm.RHip) >= _c.MinVisibility && f.Vis(Lm.RKnee) >= _c.MinVisibility) { dy += f.P2(Lm.RKnee).y - f.P2(Lm.RHip).y; m++; }
            if (m > 0)
            {
                dy /= m; bool upright = _state == ExerciseState.WaitingForPlayer || _state == ExerciseState.Calibrating || _state == ExerciseState.Standing || _state == ExerciseState.TrackingLost;
                if (dy > _thighRef) _thighRef = _thighRef <= 0 ? dy : Mathf.Lerp(_thighRef, dy, 0.5f);
                else if (upright && dy > _thighRef * 0.8f) _thighRef = Mathf.Lerp(_thighRef, dy, 0.03f);   // follow the player stepping back/forward
                if (_thighRef > 1e-4f) { float drop = 180f - Mathf.Acos(Mathf.Clamp(dy / _thighRef, -1f, 1f)) * Mathf.Rad2Deg; angle = Mathf.Min(angle, Mathf.Max(drop, 60f)); }
            }
            return true;
        }

        /// <summary>Hip-knee-ankle angle. If the ankle is out of frame (phone close or low), the shin is assumed vertical,
        /// which holds well for squats: standing reads ~180, thighs-parallel reads ~90.</summary>
        private bool SideAngle(PoseFrame f, int hip, int knee, int ankle, out float angle)
        {
            angle = 0; if (f.Vis(hip) < _c.MinVisibility || f.Vis(knee) < _c.MinVisibility) return false;
            if (f.Vis(ankle) >= _c.MinVisibility) { angle = Angle(f, hip, knee, ankle); return true; }
            Vector2 h = f.P2(hip), k = f.P2(knee); h.x *= f.Aspect; k.x *= f.Aspect;
            angle = Vector2.Angle(h - k, Vector2.up); return true;   // image y points down, so "down the shin" is +y; angle(thigh, -shin)
        }

        private static float Angle(PoseFrame f, int a, int b, int c)
        {
            Vector2 pa = f.P2(a), pb = f.P2(b), pc = f.P2(c);
            pa.x *= f.Aspect; pb.x *= f.Aspect; pc.x *= f.Aspect;
            return Vector2.Angle(pa - pb, pc - pb);
        }
    }
}

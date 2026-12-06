using System;
using FitBeasts.PoseTracking;
using UnityEngine;

namespace FitBeasts.Exercises
{
    /// <summary>
    /// Shared rep state machine for exercises that cycle Rest -> Active -> Rest on one scalar metric.
    /// Rest when metric >= StandAngle, Active when metric <= DepthAngle (see ExerciseConfig).
    /// Subclasses supply the metric and a form check; nothing here is simulated.
    /// </summary>
    public abstract class CycleDetector : IExerciseDetector
    {
        protected ExerciseConfig C = new ExerciseConfig();
        private ExerciseState _state = ExerciseState.WaitingForPlayer;
        private int _valid, _invalid;
        private float _v, _minV = 1e9f; private bool _hasV, _formBad;
        private double _calibStart = -1, _lastGood = -1, _lastRep = -1e9;
        public event Action<bool> RepCompleted;

        protected ExerciseState State => _state;
        protected bool Upright => _state == ExerciseState.WaitingForPlayer || _state == ExerciseState.Calibrating || _state == ExerciseState.Standing || _state == ExerciseState.TrackingLost;
        protected static float Y(PoseFrame f, int i) => f.Points[i].y;
        protected abstract bool TryMetric(PoseFrame f, out float value, out bool formOk);

        public void Initialize(ExerciseConfig config) { C = config ?? new ExerciseConfig(); Reset(); }
        public void Reset() { _state = ExerciseState.WaitingForPlayer; _valid = _invalid = 0; _hasV = false; _calibStart = -1; _lastGood = -1; _lastRep = -1e9; _minV = 1e9f; _formBad = false; }
        public ExerciseResult GetResult() => new ExerciseResult { ValidReps = _valid, InvalidReps = _invalid, State = _state, KneeAngle = _v, TargetReached = _valid >= C.TargetReps };

        public void ProcessPose(PoseFrame f)
        {
            double t = f.Timestamp;
            if (!f.HasPose || !TryMetric(f, out float raw, out bool form))
            {
                if (_lastGood >= 0 && t - _lastGood > C.LostTimeoutSeconds)
                { if (_state != ExerciseState.WaitingForPlayer) _state = ExerciseState.TrackingLost; _calibStart = -1; _hasV = false; }
                else if (_lastGood < 0) _state = ExerciseState.WaitingForPlayer;
                return;
            }
            _lastGood = t;
            _v = _hasV ? Mathf.Lerp(_v, raw, C.Smoothing) : raw; _hasV = true;
            float margin = (C.StandAngle - C.DepthAngle) * 0.15f;

            switch (_state)
            {
                case ExerciseState.WaitingForPlayer:
                case ExerciseState.TrackingLost:
                    _state = ExerciseState.Calibrating; _calibStart = -1; goto case ExerciseState.Calibrating;
                case ExerciseState.Calibrating:
                    if (_v >= C.StandAngle) { if (_calibStart < 0) _calibStart = t; if (t - _calibStart >= C.CalibrationSeconds) _state = ExerciseState.Standing; }
                    else _calibStart = -1;
                    break;
                case ExerciseState.Standing:
                    if (_v < C.StartDescentAngle) { _state = ExerciseState.Descending; _minV = _v; _formBad = false; }
                    break;
                case ExerciseState.Descending:
                    _minV = Mathf.Min(_minV, _v);
                    if (_v <= C.DepthAngle) _state = ExerciseState.Bottom;
                    else if (_v >= C.StandAngle) Finish(t);
                    break;
                case ExerciseState.Bottom:
                    _minV = Mathf.Min(_minV, _v); if (!form) _formBad = true;
                    if (_v > C.DepthAngle + margin) _state = ExerciseState.Ascending;
                    break;
                case ExerciseState.Ascending:
                    if (_v >= C.StandAngle) Finish(t);
                    else if (_v <= C.DepthAngle) _state = ExerciseState.Bottom;
                    break;
            }
        }

        private void Finish(double t)
        {
            bool reached = _minV <= C.DepthAngle;
            bool dup = reached && t - _lastRep < C.RepCooldownSeconds;
            bool valid = reached && !_formBad && !dup;
            _state = ExerciseState.Standing; _minV = 1e9f;
            if (dup) return;
            if (valid) { _valid++; _lastRep = t; } else _invalid++;
            RepCompleted?.Invoke(valid);
        }

        protected bool Ok(PoseFrame f, params int[] ids) { foreach (var i in ids) if (f.Vis(i) < C.MinVisibility) return false; return true; }
        protected static Vector2 P(PoseFrame f, int i) { var p = f.P2(i); p.x *= f.Aspect; return p; }
        protected static float Ang(PoseFrame f, int a, int b, int c) => Vector2.Angle(P(f, a) - P(f, b), P(f, c) - P(f, b));
    }
}

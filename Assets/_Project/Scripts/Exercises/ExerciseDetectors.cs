using System;
using FitBeasts.PoseTracking;
using UnityEngine;

namespace FitBeasts.Exercises
{
    public enum ExerciseType { Squat, JumpingJack, Lunge, HighKnees, PushUp }

    public static class ExerciseFactory
    {
        public static IExerciseDetector Create(ExerciseType t, int target)
        {
            IExerciseDetector d; ExerciseConfig c;
            switch (t)
            {
                // all thresholds below are tuned for the phone propped up IN FRONT of the player (front camera)
                case ExerciseType.JumpingJack: d = new JumpingJackDetector(); c = new ExerciseConfig { StandAngle = 75, StartDescentAngle = 65, DepthAngle = 35, Smoothing = 0.7f, RepCooldownSeconds = 0.3f, MinVisibility = 0.4f }; break;
                case ExerciseType.Lunge: d = new LungeDetector(); c = new ExerciseConfig { RepCooldownSeconds = 0.6f, StandAngle = 155f, StartDescentAngle = 145f, DepthAngle = 120f, MinVisibility = 0.4f }; break;
                case ExerciseType.PushUp: d = new PushUpDetector(); c = new ExerciseConfig { StandAngle = 150, StartDescentAngle = 140, DepthAngle = 110, RepCooldownSeconds = 0.5f, MinVisibility = 0.4f }; break;
                case ExerciseType.HighKnees: d = new HighKneesDetector(); c = new ExerciseConfig { RepCooldownSeconds = 0.15f, Smoothing = 1f, MinVisibility = 0.4f }; break;
                // squats are judged from the front: a little more forgiving on depth and visibility (night, baggy clothes)
                default: d = new SquatDetector(); c = new ExerciseConfig { StandAngle = 155f, StartDescentAngle = 145f, DepthAngle = 110f, MinVisibility = 0.4f }; break;
            }
            c.TargetReps = target; d.Initialize(c); return d;
        }
    }

    /// <summary>Metric = 100*(1-openness); openness = min(arms raised, legs apart). Rest >= 75, open <= 35.
    /// Arms use wrists, or elbows when the hands leave the top of the frame; legs use ankles, or knees when the feet are cut off.</summary>
    public sealed class JumpingJackDetector : CycleDetector
    {
        protected override bool TryMetric(PoseFrame f, out float v, out bool form)
        {
            v = 0; form = true;
            if (!Ok(f, Lm.LShoulder, Lm.RShoulder, Lm.LHip, Lm.RHip)) return false;
            float sw = Mathf.Max(0.01f, Mathf.Abs(P(f, Lm.LShoulder).x - P(f, Lm.RShoulder).x));
            float shY = (Y(f, Lm.LShoulder) + Y(f, Lm.RShoulder)) / 2f, torso = Mathf.Max(0.05f, (Y(f, Lm.LHip) + Y(f, Lm.RHip)) / 2f - shY);
            float Arm(int sh, int el, int wr)
            {
                float a = -1;
                if (Ok(f, wr)) a = Mathf.Max(a, (Y(f, sh) - Y(f, wr)) / (0.35f * torso));
                if (Ok(f, el)) a = Mathf.Max(a, (Y(f, sh) - Y(f, el)) / (0.2f * torso));
                return a;
            }
            float al = Arm(Lm.LShoulder, Lm.LElbow, Lm.LWrist), ar = Arm(Lm.RShoulder, Lm.RElbow, Lm.RWrist);
            bool hasL = Ok(f, Lm.LWrist) || Ok(f, Lm.LElbow), hasR = Ok(f, Lm.RWrist) || Ok(f, Lm.RElbow);
            if (!hasL && !hasR) return false;
            float arms = Mathf.Clamp01(hasL && hasR ? Mathf.Min(al, ar) : hasL ? al : ar);
            float legs;
            if (Ok(f, Lm.LAnkle, Lm.RAnkle)) legs = Mathf.Clamp01((Mathf.Abs(P(f, Lm.LAnkle).x - P(f, Lm.RAnkle).x) / sw - 0.9f) / 0.6f);
            else if (Ok(f, Lm.LKnee, Lm.RKnee)) legs = Mathf.Clamp01((Mathf.Abs(P(f, Lm.LKnee).x - P(f, Lm.RKnee).x) / sw - 0.6f) / 0.45f);
            else return false;
            v = 100f * (1f - Mathf.Min(arms, legs));
            return true;
        }
    }

    /// <summary>Lunge judged from the front (also works side-on). Standing thigh height (hip-to-knee, image Y) is learned while
    /// upright. Depth = how far the FRONT thigh rises towards horizontal, or how far the knees split vertically (back knee to
    /// the floor). Metric = 180 - 90*depth. A rep is valid only if the hips really dropped AND the knees split (not a squat,
    /// not marching). Ankles are not needed: the back foot is usually hidden behind the player.</summary>
    public sealed class LungeDetector : CycleDetector
    {
        private float _thigh, _hipStand = -1;
        protected override bool TryMetric(PoseFrame f, out float v, out bool form)
        {
            v = 0; form = true;
            if (!Ok(f, Lm.LHip, Lm.LKnee, Lm.RHip, Lm.RKnee)) return false;
            float dl = Y(f, Lm.LKnee) - Y(f, Lm.LHip), dr = Y(f, Lm.RKnee) - Y(f, Lm.RHip);
            float dmax = Mathf.Max(dl, dr), dmin = Mathf.Min(dl, dr);
            if (dmax > _thigh) _thigh = _thigh <= 0 ? dmax : Mathf.Lerp(_thigh, dmax, 0.5f);
            else if (Upright && dmax > _thigh * 0.8f) _thigh = Mathf.Lerp(_thigh, dmax, 0.03f);   // player stepped back/forward
            if (_thigh < 1e-4f) return false;
            float front = Mathf.Clamp01(1f - dmin / _thigh), split = Mathf.Clamp01(Mathf.Abs(dl - dr) / _thigh);
            v = 180f - 90f * Mathf.Max(front, split);
            float hipY = (Y(f, Lm.LHip) + Y(f, Lm.RHip)) / 2f;
            if (Upright && front < 0.2f && split < 0.2f) _hipStand = _hipStand < 0 ? hipY : Mathf.Lerp(_hipStand, hipY, 0.15f);
            bool dropped = _hipStand < 0 || hipY - _hipStand >= 0.2f * _thigh;
            form = dropped && split >= 0.3f;
            return true;
        }
    }

    /// <summary>Push-up, phone on the floor in front of the head (also works side-on). Depth = how far the shoulders come down
    /// towards the hands (shoulder-to-wrist image height vs. the learned top-of-plank height), combined with the elbow angle.
    /// Metric = min(elbow angle, 60 + 120*ratio). Standing up is ignored so walking into position never counts.
    /// The straight-body check only applies when the camera actually sees the body side-on.</summary>
    public sealed class PushUpDetector : CycleDetector
    {
        private float _top;
        /// <summary>True when the pose is NOT a standing person (plank / kneeling, seen from the front or side) and arms are visible.</summary>
        public static bool InPlank(PoseFrame f, float minVis = 0.4f)
        {
            if (f == null || !f.HasPose) return false;
            bool l = f.Vis(Lm.LShoulder) >= minVis && f.Vis(Lm.LWrist) >= minVis, r = f.Vis(Lm.RShoulder) >= minVis && f.Vis(Lm.RWrist) >= minVis;
            if (!l && !r) return false;
            return !Standing(f, minVis);
        }
        static bool Standing(PoseFrame f, float minVis)
        {
            int sh = f.Vis(Lm.LShoulder) >= f.Vis(Lm.RShoulder) ? Lm.LShoulder : Lm.RShoulder, hp = sh == Lm.LShoulder ? Lm.LHip : Lm.RHip;
            if (f.Vis(hp) < minVis) return false;
            float dy = f.Points[hp].y - f.Points[sh].y, dx = Mathf.Abs(f.Points[hp].x - f.Points[sh].x) * f.Aspect;
            float sw = (f.Vis(Lm.LShoulder) >= minVis && f.Vis(Lm.RShoulder) >= minVis) ? Mathf.Abs(f.Points[Lm.LShoulder].x - f.Points[Lm.RShoulder].x) * f.Aspect : 0f;
            return dy > 0.9f * dx && dy > 0.8f * sw && dy > 0.05f;
        }
        protected override bool TryMetric(PoseFrame f, out float v, out bool form)
        {
            v = 0; form = true;
            bool l = Ok(f, Lm.LShoulder, Lm.LWrist), r = Ok(f, Lm.RShoulder, Lm.RWrist);
            if (!l && !r) return false;
            if (Standing(f, C.MinVisibility)) return false;   // getting into position: not tracked yet
            float dy = 0; int n = 0;
            if (l) { dy += Y(f, Lm.LWrist) - Y(f, Lm.LShoulder); n++; }
            if (r) { dy += Y(f, Lm.RWrist) - Y(f, Lm.RShoulder); n++; }
            dy /= n;
            if (dy > _top) _top = _top <= 0 ? dy : Mathf.Lerp(_top, dy, 0.5f);
            else if (State != ExerciseState.Standing && Upright) _top = Mathf.Lerp(_top, dy, 0.05f);           // settle on the real plank height
            else if (State == ExerciseState.Standing && dy > 0.8f * _top) _top = Mathf.Lerp(_top, dy, 0.01f);
            if (_top < 1e-3f) return false;
            v = 60f + 120f * Mathf.Clamp01(dy / _top);
            float s = 0; int m = 0;
            if (Ok(f, Lm.LShoulder, Lm.LElbow, Lm.LWrist)) { s += Ang(f, Lm.LShoulder, Lm.LElbow, Lm.LWrist); m++; }
            if (Ok(f, Lm.RShoulder, Lm.RElbow, Lm.RWrist)) { s += Ang(f, Lm.RShoulder, Lm.RElbow, Lm.RWrist); m++; }
            if (m > 0) v = Mathf.Min(v, s / m);
            foreach (var (sh, hp, an) in new[] { (Lm.LShoulder, Lm.LHip, Lm.LAnkle), (Lm.RShoulder, Lm.RHip, Lm.RAnkle) })
            {
                if (!Ok(f, sh, hp, an)) continue;
                var d = P(f, an) - P(f, sh); if (Mathf.Abs(d.x) < 2f * Mathf.Abs(d.y)) continue;   // not side-on: can't judge the body line
                form = Ang(f, sh, hp, an) >= 150f; break;
            }
            return true;
        }
    }

    /// <summary>Counts a rep each time a knee rises (thigh lifted >= ~60 degrees, judged against the standing thigh height so it
    /// works facing the phone) on the opposite side of the last rep. Repeating the same side is ignored, not penalised.</summary>
    public sealed class HighKneesDetector : IExerciseDetector
    {
        private ExerciseConfig _c = new ExerciseConfig();
        private int _valid, _invalid, _last; // _last: 0 none, 1 left, 2 right
        private bool _lUp, _rUp; private float _thigh; private double _lastGood = -1, _lastRep = -1e9, _calibStart = -1;
        private ExerciseState _state = ExerciseState.WaitingForPlayer;
        public event Action<bool> RepCompleted;

        public void Initialize(ExerciseConfig c) { _c = c ?? new ExerciseConfig(); Reset(); }
        public void Reset() { _valid = _invalid = _last = 0; _lUp = _rUp = false; _thigh = 0; _lastGood = -1; _lastRep = -1e9; _calibStart = -1; _state = ExerciseState.WaitingForPlayer; }
        public ExerciseResult GetResult() => new ExerciseResult { ValidReps = _valid, InvalidReps = _invalid, State = _state, TargetReached = _valid >= _c.TargetReps };

        public void ProcessPose(PoseFrame f)
        {
            double t = f.Timestamp;
            bool ok = f.HasPose && f.Vis(Lm.LHip) >= _c.MinVisibility && f.Vis(Lm.RHip) >= _c.MinVisibility && f.Vis(Lm.LKnee) >= _c.MinVisibility
                      && f.Vis(Lm.RKnee) >= _c.MinVisibility && f.Vis(Lm.LShoulder) >= _c.MinVisibility && f.Vis(Lm.RShoulder) >= _c.MinVisibility;
            if (!ok)
            {
                if (_lastGood >= 0 && t - _lastGood > _c.LostTimeoutSeconds) { _state = ExerciseState.TrackingLost; _lUp = _rUp = false; _calibStart = -1; }
                else if (_lastGood < 0) _state = ExerciseState.WaitingForPlayer;
                return;
            }
            _lastGood = t;
            float dl = f.Points[Lm.LKnee].y - f.Points[Lm.LHip].y, dr = f.Points[Lm.RKnee].y - f.Points[Lm.RHip].y, dmax = Mathf.Max(dl, dr);
            bool upright = _state != ExerciseState.Standing && _state != ExerciseState.Ascending;
            if (dmax > _thigh) _thigh = _thigh <= 0 ? dmax : Mathf.Lerp(_thigh, dmax, 0.5f);
            else if (dmax > 0.8f * _thigh) _thigh = Mathf.Lerp(_thigh, dmax, upright ? 0.05f : 0.01f);
            if (_thigh < 1e-4f) return;
            float lLift = dl / _thigh, rLift = dr / _thigh;   // 1 = standing, 0 = thigh horizontal
            const float up = 0.5f, down = 0.75f;
            if (_state == ExerciseState.WaitingForPlayer || _state == ExerciseState.TrackingLost) { _state = ExerciseState.Calibrating; _calibStart = -1; }
            if (_state == ExerciseState.Calibrating)
            {
                if (lLift >= down && rLift >= down) { if (_calibStart < 0) _calibStart = t; if (t - _calibStart >= _c.CalibrationSeconds) _state = ExerciseState.Standing; }
                else _calibStart = -1;
                return;
            }
            Step(ref _lUp, lLift, 1, up, down, t); Step(ref _rUp, rLift, 2, up, down, t);
            _state = (_lUp || _rUp) ? ExerciseState.Ascending : ExerciseState.Standing;
        }

        private void Step(ref bool isUp, float lift, int side, float up, float down, double t)
        {
            if (!isUp && lift <= up)
            {
                isUp = true;
                if (t - _lastRep < _c.RepCooldownSeconds || _last == side) return;   // same leg twice: ignore, wait for the other knee
                _valid++; _last = side; _lastRep = t; RepCompleted?.Invoke(true);
            }
            else if (isUp && lift >= down) isUp = false;
        }
    }
}

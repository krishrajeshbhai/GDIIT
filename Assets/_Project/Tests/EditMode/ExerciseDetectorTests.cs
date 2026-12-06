using System;
using FitBeasts.Exercises;
using FitBeasts.PoseTracking;
using NUnit.Framework;
using UnityEngine;

/// <summary>Every exercise, simulated as the FRONT camera sees it (phone propped up facing the player), plus the
/// cases that must NOT count. Coordinates are normalized image space, y down.</summary>
public class ExerciseDetectorTests
{
    static void S(PoseFrame f, int i, float x, float y, float vis = 0.95f) { f.Points[i] = new Vector3(x, y, 0); f.Visibility[i] = vis; }

    // Standing, facing the phone: shoulders .30, hips .55, knees .75, ankles .95 (thigh = 0.2), arms down.
    static PoseFrame Stand(double t, float drop = 0f)
    {
        var f = new PoseFrame { HasPose = true, Timestamp = t, Aspect = 1f };
        S(f, Lm.Nose, 0.5f, 0.2f + drop);
        S(f, Lm.LShoulder, 0.43f, 0.30f + drop); S(f, Lm.RShoulder, 0.57f, 0.30f + drop);
        S(f, Lm.LElbow, 0.42f, 0.44f + drop); S(f, Lm.RElbow, 0.58f, 0.44f + drop);
        S(f, Lm.LWrist, 0.42f, 0.57f + drop); S(f, Lm.RWrist, 0.58f, 0.57f + drop);
        S(f, Lm.LHip, 0.46f, 0.55f + drop); S(f, Lm.RHip, 0.54f, 0.55f + drop);
        S(f, Lm.LKnee, 0.46f, 0.75f); S(f, Lm.RKnee, 0.54f, 0.75f);
        S(f, Lm.LAnkle, 0.46f, 0.95f); S(f, Lm.RAnkle, 0.54f, 0.95f);
        return f;
    }

    static double Run(IExerciseDetector d, double t, Func<double, PoseFrame> pose, int frames, double dt = 0.1)
    { for (int i = 0; i < frames; i++) { d.ProcessPose(pose(t)); t += dt; } return t; }

    /// <summary>Smooth rep: 0 -> 1 -> 0 over `secs`, sampled at 10 Hz (the phone's pose rate), then a short rest.</summary>
    static double Rep(IExerciseDetector d, double t, Func<double, float, PoseFrame> pose, float secs = 1.6f)
    {
        int n = Mathf.RoundToInt(secs / 0.1f);
        for (int i = 0; i <= n; i++) { float k = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * i / n); d.ProcessPose(pose(t, k)); t += 0.1; }
        return Run(d, t, x => pose(x, 0), 5);
    }

    // ---------------- Lunges ----------------
    /// <summary>Front-view lunge at depth k (1 = both knees ~90). Hips drop, the front thigh rises to horizontal (its knee
    /// comes up to hip height in the image), the back knee goes towards the floor and the back ankle hides behind the body.</summary>
    static PoseFrame Lunge(double t, float k, bool leftFront)
    {
        var f = Stand(t, 0.18f * k);
        float hipY = 0.55f + 0.18f * k;
        int fk = leftFront ? Lm.LKnee : Lm.RKnee, bk = leftFront ? Lm.RKnee : Lm.LKnee, ba = leftFront ? Lm.RAnkle : Lm.LAnkle, fa = leftFront ? Lm.LAnkle : Lm.RAnkle;
        S(f, fk, f.Points[fk].x, hipY + 0.2f * (1f - k)); S(f, fa, f.Points[fa].x, 0.95f + 0.02f * k);
        S(f, bk, f.Points[bk].x, hipY + 0.2f * (1f - 0.1f * k)); S(f, ba, f.Points[ba].x, 0.95f, k > 0.3f ? 0.1f : 0.95f);
        return f;
    }
    [Test] public void Lunge_FrontView_AlternatingLegsCount()
    {
        var d = ExerciseFactory.Create(ExerciseType.Lunge, 10); double t = Run(d, 0, x => Stand(x), 14);
        for (int i = 0; i < 4; i++) { bool left = i % 2 == 0; t = Rep(d, t, (x, k) => Lunge(x, 0.85f * k, left), 2.2f); }
        var r = d.GetResult(); Assert.AreEqual(4, r.ValidReps, $"state {r.State} v {r.KneeAngle} invalid {r.InvalidReps}"); Assert.AreEqual(0, r.InvalidReps);
    }
    [Test] public void Lunge_ShallowDipIsNotCounted()
    {
        var d = ExerciseFactory.Create(ExerciseType.Lunge, 10); double t = Run(d, 0, x => Stand(x), 14);
        t = Rep(d, t, (x, k) => Lunge(x, 0.3f * k, true), 2f);
        Assert.AreEqual(0, d.GetResult().ValidReps);
    }
    [Test] public void Lunge_SquatOrMarchingIsNotALunge()
    {
        var d = ExerciseFactory.Create(ExerciseType.Lunge, 10); double t = Run(d, 0, x => Stand(x), 14);
        // squat: both thighs rise together, no split
        t = Rep(d, t, (x, k) => { var f = Stand(x, 0.18f * k); float hy = 0.55f + 0.18f * k * 0.85f; S(f, Lm.LKnee, 0.44f, hy + 0.2f * (1 - 0.85f * k) ); S(f, Lm.RKnee, 0.56f, hy + 0.2f * (1 - 0.85f * k)); return f; }, 2f);
        // marching: one knee up, hips stay up
        t = Rep(d, t, (x, k) => { var f = Stand(x); S(f, Lm.LKnee, 0.46f, 0.75f - 0.18f * k); return f; }, 1.2f);
        Assert.AreEqual(0, d.GetResult().ValidReps);
    }
    [Test] public void Lunge_StandingStillCountsNothing()
    {
        var d = ExerciseFactory.Create(ExerciseType.Lunge, 10); var rnd = new System.Random(5);
        Run(d, 0, x => { var f = Stand(x); S(f, Lm.LKnee, 0.46f, 0.75f + (float)(rnd.NextDouble() - 0.5) * 0.02f); return f; }, 200);
        Assert.AreEqual(0, d.GetResult().ValidReps + d.GetResult().InvalidReps);
    }

    // ---------------- Jumping jacks ----------------
    static PoseFrame Jack(double t, float k, bool armsOn = true, bool legsOn = true, bool handsOutOfFrame = false)
    {
        var f = Stand(t);
        if (armsOn)
        {   // arms sweep from the sides to overhead
            float wy = Mathf.Lerp(0.57f, 0.12f, k), wx = 0.42f - 0.12f * Mathf.Sin(k * Mathf.PI) - 0.02f * k;
            S(f, Lm.LWrist, wx, wy, handsOutOfFrame && k > 0.6f ? 0.05f : 0.95f); S(f, Lm.RWrist, 1f - wx, wy, handsOutOfFrame && k > 0.6f ? 0.05f : 0.95f);
            float ey = Mathf.Lerp(0.44f, 0.21f, k); S(f, Lm.LElbow, 0.42f - 0.08f * k, ey); S(f, Lm.RElbow, 0.58f + 0.08f * k, ey);
        }
        if (legsOn)
        {   // feet jump out to ~1.6x shoulder width
            float ax = Mathf.Lerp(0.46f, 0.39f, k), kx = Mathf.Lerp(0.46f, 0.42f, k);
            S(f, Lm.LAnkle, ax, 0.95f); S(f, Lm.RAnkle, 1f - ax, 0.95f); S(f, Lm.LKnee, kx, 0.75f); S(f, Lm.RKnee, 1f - kx, 0.75f);
        }
        return f;
    }
    [Test] public void JumpingJack_NormalWidthCounts()
    {
        var d = ExerciseFactory.Create(ExerciseType.JumpingJack, 10); double t = Run(d, 0, x => Jack(x, 0), 14);
        for (int i = 0; i < 5; i++) t = Rep(d, t, (x, k) => Jack(x, k), 1.0f);
        var r = d.GetResult(); Assert.AreEqual(5, r.ValidReps, $"state {r.State} v {r.KneeAngle}");
    }
    [Test] public void JumpingJack_HandsLeavingTopOfFrameStillCount()
    {
        var d = ExerciseFactory.Create(ExerciseType.JumpingJack, 10); double t = Run(d, 0, x => Jack(x, 0), 14);
        for (int i = 0; i < 3; i++) t = Rep(d, t, (x, k) => Jack(x, k, handsOutOfFrame: true), 1.0f);
        Assert.AreEqual(3, d.GetResult().ValidReps);
    }
    [Test] public void JumpingJack_ArmsOnlyOrLegsOnlyDoNotCount()
    {
        var d = ExerciseFactory.Create(ExerciseType.JumpingJack, 10); double t = Run(d, 0, x => Jack(x, 0), 14);
        for (int i = 0; i < 3; i++) t = Rep(d, t, (x, k) => Jack(x, k, legsOn: false), 1.0f);
        for (int i = 0; i < 3; i++) t = Rep(d, t, (x, k) => Jack(x, k, armsOn: false), 1.0f);
        Assert.AreEqual(0, d.GetResult().ValidReps);
    }

    // ---------------- High knees ----------------
    /// <summary>Front view: the lifted thigh comes towards the camera, so its knee rises to ~35% of the standing thigh height below the hip.</summary>
    static PoseFrame Knee(double t, float l, float r)
    {
        var f = Stand(t);
        S(f, Lm.LKnee, 0.46f, 0.75f - 0.2f * 0.65f * l); S(f, Lm.RKnee, 0.54f, 0.75f - 0.2f * 0.65f * r);
        return f;
    }
    [Test] public void HighKnees_FrontViewAlternatingCount()
    {
        var d = ExerciseFactory.Create(ExerciseType.HighKnees, 20); double t = Run(d, 0, x => Knee(x, 0, 0), 14);
        for (int i = 0; i < 8; i++)
        {
            bool left = i % 2 == 0;
            foreach (var k in new[] { 0.5f, 1f, 0.5f, 0f }) { d.ProcessPose(left ? Knee(t, k, 0) : Knee(t, 0, k)); t += 0.1; }
        }
        var r = d.GetResult(); Assert.AreEqual(8, r.ValidReps, $"state {r.State}"); Assert.AreEqual(0, r.InvalidReps);
    }
    [Test] public void HighKnees_SameLegTwiceIsIgnored_JoggingDoesNotCount()
    {
        var d = ExerciseFactory.Create(ExerciseType.HighKnees, 20); double t = Run(d, 0, x => Knee(x, 0, 0), 14);
        for (int i = 0; i < 3; i++) foreach (var k in new[] { 1f, 0f }) { d.ProcessPose(Knee(t, k, 0)); t += 0.15; }
        Assert.AreEqual(1, d.GetResult().ValidReps); Assert.AreEqual(0, d.GetResult().InvalidReps);
        for (int i = 0; i < 6; i++) foreach (var k in new[] { 0.4f, 0f }) { d.ProcessPose(i % 2 == 0 ? Knee(t, 0, k) : Knee(t, k, 0)); t += 0.15; }   // low jog
        Assert.AreEqual(1, d.GetResult().ValidReps);
    }

    // ---------------- Push-ups ----------------
    /// <summary>Phone on the floor in front of the head, facing the player. Hands stay on the floor; the shoulders come down
    /// towards them and the elbows flare out. Hips sit just behind/below the shoulders in the image.</summary>
    static PoseFrame PushFront(double t, float k)
    {
        var f = new PoseFrame { HasPose = true, Timestamp = t, Aspect = 1f };
        float sy = Mathf.Lerp(0.52f, 0.72f, k);
        S(f, Lm.Nose, 0.5f, sy - 0.1f);
        S(f, Lm.LShoulder, 0.40f, sy); S(f, Lm.RShoulder, 0.60f, sy);
        S(f, Lm.LWrist, 0.37f, 0.80f); S(f, Lm.RWrist, 0.63f, 0.80f);
        float ex = Mathf.Lerp(0.385f, 0.28f, k), ey = (sy + 0.80f) / 2f; S(f, Lm.LElbow, ex, ey); S(f, Lm.RElbow, 1f - ex, ey);
        S(f, Lm.LHip, 0.45f, sy + 0.07f, 0.6f); S(f, Lm.RHip, 0.55f, sy + 0.07f, 0.6f);
        return f;
    }
    [Test] public void PushUp_FrontView_Counts_AndWalkingIntoPositionDoesNot()
    {
        var d = ExerciseFactory.Create(ExerciseType.PushUp, 10);
        double t = Run(d, 0, x => Stand(x), 20);                       // standing in front of the phone
        t = Run(d, t, x => Stand(x, 0.1f), 10);                         // bending down
        Assert.AreEqual(0, d.GetResult().ValidReps + d.GetResult().InvalidReps);
        Assert.IsFalse(PushUpDetector.InPlank(Stand(0)));
        Assert.IsTrue(PushUpDetector.InPlank(PushFront(0, 0)));
        t = Run(d, t, x => PushFront(x, 0), 15);                        // hold the plank
        for (int i = 0; i < 4; i++) t = Rep(d, t, (x, k) => PushFront(x, k), 1.6f);
        var r = d.GetResult(); Assert.AreEqual(4, r.ValidReps, $"state {r.State} v {r.KneeAngle} inv {r.InvalidReps}");
    }
    [Test] public void PushUp_FrontView_HalfRepsDoNotCount()
    {
        var d = ExerciseFactory.Create(ExerciseType.PushUp, 10); double t = Run(d, 0, x => PushFront(x, 0), 15);
        for (int i = 0; i < 3; i++) t = Rep(d, t, (x, k) => PushFront(x, 0.35f * k), 1.4f);
        Assert.AreEqual(0, d.GetResult().ValidReps);
    }
    /// <summary>Side-on camera (still supported): straight body counts, sagging hips are rejected.</summary>
    static PoseFrame PushSide(double t, float k, bool sag)
    {
        var f = new PoseFrame { HasPose = true, Timestamp = t, Aspect = 1f };
        float sy = Mathf.Lerp(0.50f, 0.70f, k);
        S(f, Lm.LShoulder, 0.30f, sy); S(f, Lm.LWrist, 0.30f, 0.76f); S(f, Lm.LElbow, 0.30f + 0.08f * k, (sy + 0.76f) / 2f);
        S(f, Lm.LHip, 0.52f, sag ? sy + 0.02f + 0.1f * k : (sy + 0.52f) / 2f + 0.0f); S(f, Lm.LAnkle, 0.76f, 0.52f);
        return f;
    }
    [Test] public void PushUp_SideView_CountsGoodForm_RejectsSag()
    {
        var d = ExerciseFactory.Create(ExerciseType.PushUp, 10); double t = Run(d, 0, x => PushSide(x, 0, false), 15);
        t = Rep(d, t, (x, k) => PushSide(x, k, false), 1.6f);
        Assert.AreEqual(1, d.GetResult().ValidReps);
        t = Rep(d, t, (x, k) => PushSide(x, k, true), 1.6f);
        Assert.AreEqual(1, d.GetResult().ValidReps); Assert.AreEqual(1, d.GetResult().InvalidReps);
    }

    // ---------------- Squats (factory config, front view) ----------------
    [Test] public void Squat_FrontView_FactoryConfigCounts()
    {
        var d = ExerciseFactory.Create(ExerciseType.Squat, 10); double t = Run(d, 0, x => Stand(x), 14);
        for (int i = 0; i < 3; i++) t = Rep(d, t, (x, k) => { var f = Stand(x, 0.17f * k); S(f, Lm.LKnee, 0.45f - 0.02f * k, 0.75f); S(f, Lm.RKnee, 0.55f + 0.02f * k, 0.75f); return f; }, 2f);
        Assert.AreEqual(3, d.GetResult().ValidReps);
    }
}

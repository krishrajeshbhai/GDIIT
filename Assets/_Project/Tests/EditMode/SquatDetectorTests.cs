using FitBeasts.Exercises;
using FitBeasts.PoseTracking;
using NUnit.Framework;
using UnityEngine;

public class SquatDetectorTests
{
    // Builds a side-view leg: hip above knee above ankle, knee angle = deg (straight leg = 180).
    static PoseFrame Pose(float kneeDeg, double t, float vis = 0.9f)
    {
        var f = new PoseFrame { HasPose = true, Timestamp = t, Aspect = 1f };
        float thigh = 0.25f, shin = 0.25f;
        var knee = new Vector2(0.5f, 0.6f);
        var ankle = knee + new Vector2(0, shin);                  // straight down
        float rad = (180f - kneeDeg) * Mathf.Deg2Rad;             // deviation from straight
        var hip = knee + new Vector2(Mathf.Sin(rad), -Mathf.Cos(rad)) * thigh;
        foreach (int i in new[] { Lm.LHip, Lm.RHip }) { f.Points[i] = hip; f.Visibility[i] = vis; }
        foreach (int i in new[] { Lm.LKnee, Lm.RKnee }) { f.Points[i] = knee; f.Visibility[i] = vis; }
        foreach (int i in new[] { Lm.LAnkle, Lm.RAnkle }) { f.Points[i] = ankle; f.Visibility[i] = vis; }
        return f;
    }

    static SquatDetector Make(int target = 3)
    {
        var d = new SquatDetector();
        d.Initialize(new ExerciseConfig { TargetReps = target, Smoothing = 1f });
        return d;
    }

    static double Feed(SquatDetector d, double t, params float[] angles)
    { foreach (var a in angles) { d.ProcessPose(Pose(a, t)); t += 0.1; } return t; }

    static double Calibrate(SquatDetector d) => Feed(d, 0, 175, 175, 175, 175, 175, 175, 175, 175, 175, 175, 175, 175);

    [Test] public void Calibrates_ThenStands()
    { var d = Make(); Calibrate(d); Assert.AreEqual(ExerciseState.Standing, d.GetResult().State); }

    [Test] public void FullSquat_CountsOneValidRep()
    {
        var d = Make(); double t = Calibrate(d);
        Feed(d, t, 145, 120, 95, 85, 100, 125, 150, 170, 175);
        Assert.AreEqual(1, d.GetResult().ValidReps); Assert.AreEqual(0, d.GetResult().InvalidReps);
    }

    [Test] public void ShallowSquat_IsInvalid_NotCounted()
    {
        var d = Make(); double t = Calibrate(d);
        Feed(d, t, 145, 130, 125, 130, 150, 170, 175);
        Assert.AreEqual(0, d.GetResult().ValidReps); Assert.AreEqual(1, d.GetResult().InvalidReps);
    }

    [Test] public void Wobble_DoesNotCountReps()
    {
        var d = Make(); double t = Calibrate(d);
        Feed(d, t, 172, 168, 174, 170, 175, 169);
        Assert.AreEqual(0, d.GetResult().ValidReps);
    }

    [Test] public void LowConfidence_IsNotCounted()
    {
        var d = Make(); double t = Calibrate(d);
        foreach (var a in new float[] { 120, 90, 120, 175 }) { d.ProcessPose(Pose(a, t, 0.1f)); t += 0.1; }
        Assert.AreEqual(0, d.GetResult().ValidReps);
    }

    [Test] public void TrackingLostMidRep_DiscardsRep()
    {
        var d = Make(); double t = Calibrate(d);
        t = Feed(d, t, 140, 100, 85);
        d.ProcessPose(new PoseFrame { HasPose = false, Timestamp = t + 2 });
        Assert.AreEqual(ExerciseState.TrackingLost, d.GetResult().State);
        Feed(d, t + 2.1, 175, 175);
        Assert.AreEqual(0, d.GetResult().ValidReps);
    }

    [Test] public void TargetReached_AfterConfiguredReps()
    {
        var d = Make(2); double t = Calibrate(d);
        for (int i = 0; i < 2; i++) t = Feed(d, t, 145, 120, 95, 85, 100, 125, 150, 170, 175, 175, 175, 175);
        Assert.IsTrue(d.GetResult().TargetReached); Assert.AreEqual(2, d.GetResult().ValidReps);
    }
}

public class SquatFrontViewTests
{
    // Player facing the phone: only the vertical hip-knee distance changes as they squat (thigh foreshortened), the
    // hip-knee-ankle angle in the image stays nearly straight.
    static PoseFrame Front(float drop01, double t)
    {
        var f = new PoseFrame { HasPose = true, Timestamp = t, Aspect = 1f }; float thigh = 0.22f;
        void Set(int i, Vector2 p) { f.Points[i] = p; f.Visibility[i] = 0.9f; }
        float kneeY = 0.65f, hipY = kneeY - thigh * (1f - drop01);
        Set(Lm.LHip, new Vector2(0.45f, hipY)); Set(Lm.RHip, new Vector2(0.55f, hipY));
        Set(Lm.LKnee, new Vector2(0.43f, kneeY)); Set(Lm.RKnee, new Vector2(0.57f, kneeY));
        Set(Lm.LAnkle, new Vector2(0.43f, kneeY + 0.22f)); Set(Lm.RAnkle, new Vector2(0.57f, kneeY + 0.22f));
        return f;
    }

    [Test] public void FrontView_SquatsAreCounted()
    {
        var d = ExerciseFactory.Create(ExerciseType.Squat, 3); double t = 0;
        for (int i = 0; i < 20; i++) d.ProcessPose(Front(0, t += 0.1));            // stand + calibrate
        for (int rep = 0; rep < 3; rep++)
        {
            foreach (var x in new[] { 0.2f, 0.45f, 0.7f, 0.85f, 0.85f, 0.7f, 0.4f, 0.1f, 0f, 0f, 0f }) d.ProcessPose(Front(x, t += 0.1));
        }
        var r = d.GetResult(); Assert.AreEqual(3, r.ValidReps, $"state {r.State} angle {r.KneeAngle}"); Assert.AreEqual(0, r.InvalidReps);
    }

    [Test] public void FrontView_StandingStillCountsNothing()
    {
        var d = ExerciseFactory.Create(ExerciseType.Squat, 3); double t = 0;
        var rnd = new System.Random(3);
        for (int i = 0; i < 200; i++) d.ProcessPose(Front((float)rnd.NextDouble() * 0.06f, t += 0.1));   // jitter only
        Assert.AreEqual(0, d.GetResult().ValidReps + d.GetResult().InvalidReps);
    }
}

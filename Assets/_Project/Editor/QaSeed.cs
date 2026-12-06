#if UNITY_EDITOR
using FitBeasts.Core;
using FitBeasts.Encounters;
using FitBeasts.Exercises;
using UnityEditor;
using UnityEngine;

/// <summary>Editor-only QA helper (not compiled into builds): fills the editor's own save so UI states can be inspected.</summary>
public static class QaSeed
{
    [MenuItem("FitBeasts/QA (Editor only)/Seed sample progress (Play mode)")]
    static void Seed()
    {
        if (!Application.isPlaying || GameServices.Instance == null) { Debug.LogWarning("Enter Play mode first."); return; }
        var p = GameServices.Instance.Prog;
        foreach (var d in new[] { ContentDb.Pyro, ContentDb.Pyro, ContentDb.Aquor, ContentDb.Voltix })
        { var s = new EncounterSession(d, 0); s.StartAttempt(0); s.Tick(10, new ExerciseResult { ValidReps = d.TargetReps }); p.CompleteEncounter(s.BuildRecord(), d); }
        var f = new EncounterSession(ContentDb.Terron, 0); f.StartAttempt(0); f.Tick(200, new ExerciseResult { ValidReps = 3 }); p.RecordFailed(f.BuildRecord());
        Debug.Log($"[FitBeasts][QA] seeded: Lv {p.Level}, Vitalis {p.Vitalis}, beasts {p.CreatureCount}");
        GameServices.Instance.Go(SceneIds.Collection);
    }
}
#endif

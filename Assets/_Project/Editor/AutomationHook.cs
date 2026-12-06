#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

/// <summary>Dev automation: drop "test" or "build" into Automation/cmd.txt (project root) and results land in Automation/*.txt.</summary>
[InitializeOnLoad]
public static class AutomationHook
{
    const string Dir = "Automation", Cmd = "Automation/cmd.txt", Log = "Automation/log.txt";
    static double _next;
    static AutomationHook()
    {
        EditorApplication.update += Poll;
        Application.logMessageReceived += (msg, st, type) =>
        {
            if (type == LogType.Error || type == LogType.Exception || msg.StartsWith("[FitBeasts]"))
                try { File.AppendAllText(Log, $"{DateTime.Now:HH:mm:ss} {type}: {msg}\n{(type == LogType.Exception ? st : "")}"); } catch { }
        };
        try { Directory.CreateDirectory(Dir); File.WriteAllText("Automation/ready.txt", DateTime.Now.ToString("HH:mm:ss")); } catch { }
    }

    static void Poll()
    {
        if (EditorApplication.isPlaying && SessionState.GetString("fb_rec", "").Length > 0 && !Recorder.Active && SessionState.GetString("fb_seq", "").Length > 0) Recorder.Begin(SessionState.GetString("fb_rec", ""));
        if (EditorApplication.isPlaying && Recorder.Active) { Drivers(); RunSeq(); return; }
        if (EditorApplication.timeSinceStartup < _next) return; _next = EditorApplication.timeSinceStartup + 0.25;
        if (EditorApplication.isPlaying) RunSeq();
        if (!File.Exists(Cmd) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        string cmd = File.ReadAllText(Cmd).Trim().ToLowerInvariant(); File.Delete(Cmd);
        File.AppendAllText(Log, $"{DateTime.Now:HH:mm:ss} CMD {cmd}\n");
        if (cmd == "test") RunTests();
        else if (cmd == "build")
        {   // run right here: delayCall can stall while the PC is locked
            try { ReleaseTools.BuildApk(); File.AppendAllText(Log, $"{DateTime.Now:HH:mm:ss} BUILD DONE\n"); }
            catch (Exception e) { File.AppendAllText(Log, $"{DateTime.Now:HH:mm:ss} BUILD FAILED {e}\n"); }
        }
        else if (cmd == "refresh") AssetDatabase.Refresh();
        else if (cmd == "clean") { try { if (Directory.Exists("Automation/frames")) Directory.Delete("Automation/frames", true); } catch (Exception e) { File.AppendAllText(Log, "clean failed " + e.Message + "\n"); } }
        else if (cmd == "reset") { string dir = Application.persistentDataPath; foreach (var f in new[] { "save.json", "save.json.bak", "save.json.tmp" }) try { File.Delete(Path.Combine(dir, f)); } catch { } File.AppendAllText(Log, "save reset\n"); }
        else if (cmd.StartsWith("rec "))
        {   // rec <clip> <scene> <steps with @video-seconds>
            var parts = cmd.Split(new[] { ' ' }, 4);
            if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; SessionState.SetString("fb_rec", ""); File.WriteAllText(Cmd, cmd); return; }
            string scene = Array.Find(Array.ConvertAll(EditorBuildSettings.scenes, x => x.path), x => Path.GetFileNameWithoutExtension(x).ToLowerInvariant() == parts[2]);
            if (scene == null) { File.AppendAllText(Log, "no scene " + parts[2] + "\n"); return; }
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(scene);
            SessionState.SetString("fb_rec", parts[1]); SessionState.SetString("fb_seq", parts[3]); SessionState.SetFloat("fb_t0", -1);
            File.AppendAllText(Log, $"REC {parts[1]} start\n"); EditorApplication.isPlaying = true;
        }
        else if (cmd.StartsWith("play "))
        {   // play <scene> <step@sec;step@sec...>  steps: shot:name, tp, click:label, stop
            var parts = cmd.Split(new[] { ' ' }, 3);
            string scene = Array.Find(Array.ConvertAll(EditorBuildSettings.scenes, x => x.path), x => Path.GetFileNameWithoutExtension(x).ToLowerInvariant() == parts[1]);
            if (scene == null) { File.AppendAllText(Log, "no scene " + parts[1] + "\n"); return; }
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(scene);
            SessionState.SetString("fb_seq", parts.Length > 2 ? parts[2] : "stop@10"); SessionState.SetFloat("fb_t0", -1);
            EditorApplication.isPlaying = true;
        }
    }

    // ---- per-frame drivers while recording ----
    static bool _walkOn, _sq, _sqStand; static float _walk, _sqT0 = -1; static FitBeasts.Prototype.ARFitnessPrototype _proto;
    static void Drivers()
    {
        float dt = 1f / 30f;
        if (_walkOn)
        {
            var geo = FitBeasts.World.GeoTracker.Instance; var map = UnityEngine.Object.FindObjectOfType<FitBeasts.World.MapWorld>();
            if (geo != null && map != null && map.SelectedPoint != null)
            {
                var p = map.SelectedPoint; double dN = (p.Lat - geo.Lat) * 110540.0, dE = (p.Lon - geo.Lon) * 111320.0 * Math.Cos(geo.Lat * Math.PI / 180); double dist = Math.Sqrt(dN * dN + dE * dE);
                if (dist > 22) { double step = Math.Min(dist - 22, 7.0 * dt); geo.SimMoveTo(geo.Lat + dN / dist * step / 110540.0, geo.Lon + dE / dist * step / (111320.0 * Math.Cos(geo.Lat * Math.PI / 180))); }
            }
        }
        if (_sq)
        {
            if (!_proto) _proto = UnityEngine.Object.FindObjectOfType<FitBeasts.Prototype.ARFitnessPrototype>(); if (!_proto || !_proto.InFront) return;
            float d = 0;
            if (!_sqStand && _proto.Running && !_proto.Finished)
            {
                if (_sqT0 < 0) _sqT0 = Recorder.Seconds; float t = Recorder.Seconds - _sqT0 - 3.0f;
                if (t > 0) d = 0.9f * (0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * t / 2.6f));
            }
            _proto.DemoPose(d, true);
        }
    }

    static void RunSeq()
    {
        string seq = SessionState.GetString("fb_seq", ""); if (seq.Length == 0) return;
        float t0 = SessionState.GetFloat("fb_t0", -1); double now = EditorApplication.timeSinceStartup;
        if (Recorder.Active) { now = Recorder.Seconds; t0 = 0; }
        else if (t0 < 0) { SessionState.SetFloat("fb_t0", (float)now); return; }
        var steps = seq.Split(';'); var rest = new StringBuilder();
        foreach (var st in steps)
        {
            int at = st.LastIndexOf('@'); if (at < 0) continue;
            if (now - t0 < float.Parse(st.Substring(at + 1), System.Globalization.CultureInfo.InvariantCulture)) { rest.Append(st).Append(';'); continue; }
            string a = st.Substring(0, at);
            try { Do(a); File.AppendAllText(Log, $"{DateTime.Now:HH:mm:ss} STEP {a}\n"); }
            catch (Exception e) { File.AppendAllText(Log, $"{DateTime.Now:HH:mm:ss} STEP {a} FAILED {e.Message}\n"); }
            if (a == "stop") { SessionState.SetString("fb_seq", ""); if (Recorder.Active) { Recorder.End(); File.AppendAllText(Log, $"{DateTime.Now:HH:mm:ss} REC DONE\n"); SessionState.SetString("fb_rec", ""); } return; }
        }
        SessionState.SetString("fb_seq", rest.ToString().TrimEnd(';'));
    }

    static void Do(string a)
    {
        if (a.StartsWith("shot:")) ScreenCapture.CaptureScreenshot($"Automation/shot_{a.Substring(5)}.png");
        else if (a == "stop") EditorApplication.isPlaying = false;
        else if (a == "tap") { var sp = UnityEngine.Object.FindObjectOfType<FitBeasts.UI.StoryPlayer>(); var d = sp ? sp.transform.Find("Dim") : null; if (d) d.GetComponent<UnityEngine.UI.Button>().onClick.Invoke(); else throw new Exception("no story"); }
        else if (a.StartsWith("walk")) { _walk = a == "walk" ? 6f : 0f; _walkOn = a == "walk"; }
        else if (a == "walkstop") _walkOn = false;
        else if (a == "selnear") { var geo = FitBeasts.World.GeoTracker.Instance; var map = UnityEngine.Object.FindObjectOfType<FitBeasts.World.MapWorld>(); FitBeasts.World.DiscoveryPoint best = null; float bd = float.MaxValue; foreach (var p in map.Points) { float d = geo.DistanceTo(p); if (p.Creature.Id == "pyro" && d < bd) { bd = d; best = p; } } map.Select(best); }
        else if (a == "squats") { _sq = true; _sqStand = false; _sqT0 = -1; }
        else if (a == "stand") { _sq = true; _sqStand = true; }
        else if (a == "nobody") { _sq = false; var pr = UnityEngine.Object.FindObjectOfType<FitBeasts.Prototype.ARFitnessPrototype>(); pr?.DemoPose(0, false); }
        else if (a == "demoreveal") { var pr = UnityEngine.Object.FindObjectOfType<FitBeasts.Prototype.ARFitnessPrototype>(); pr?.DemoReveal(); }
        else if (a.StartsWith("scroll:")) { float v = float.Parse(a.Substring(7), System.Globalization.CultureInfo.InvariantCulture); foreach (var sr in UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.ScrollRect>()) sr.verticalNormalizedPosition = v; }
        else if (a.StartsWith("bond:")) { var P = FitBeasts.Core.GameServices.Instance.Prog; foreach (var cc in P.Data.creatures) cc.bondReps = int.Parse(a.Substring(5)); P.SaveSettings(); }
        else if (a == "seedmore") typeof(QaSeed).GetMethod("Seed", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Invoke(null, null);
        else if (a == "devolve") { var P = FitBeasts.Core.GameServices.Instance.Prog; foreach (var c in P.Data.creatures) { c.stage = 1; c.bondReps = 0; } P.SaveSettings(); }
        else if (a == "egg") { var P = FitBeasts.Core.GameServices.Instance.Prog; if (P.Data.eggs.Count > 0) { P.Data.eggs[0].needM = 0; P.SaveSettings(); } }
        else if (a.StartsWith("goto:")) FitBeasts.Core.GameServices.Instance.Go(a.Substring(5));
        else if (a.StartsWith("tp"))
        {   // teleport the simulated GPS next to the closest creature (tpfar: 120 m away)
            var geo = FitBeasts.World.GeoTracker.Instance; var map = UnityEngine.Object.FindObjectOfType<FitBeasts.World.MapWorld>();
            FitBeasts.World.DiscoveryPoint best = null; float bd = float.MaxValue;
            foreach (var p in map.Points) { float d = geo.DistanceTo(p); if (d < bd) { bd = d; best = p; } }
            double off = a == "tpfar" ? 120 : 8;
            geo.SimMoveTo(best.Lat + off / 110540.0, best.Lon);
            File.AppendAllText(Log, $"tp to {best.Id} was {bd:F0} m\n");
        }
        else if (a == "celebrate")
            FitBeasts.UI.Celebrate.Show("GRADE S  -  100% FORM", "SHINY Pyro captured!", FitBeasts.UI.UiKit.ShinyCol, FitBeasts.Core.ContentDb.Pyro, 1, 3, true,
                "PERFECT! Flawless form and an unbroken combo.\n+50 XP   +18 Vitalis (grade bonus +8)\nBest combo x10", "BACK TO THE MAP", null, "See my FitBeasts", null);
        else if (a == "closecelebrate") UnityEngine.Object.FindObjectOfType<FitBeasts.UI.Celebrate>()?.Close();
        else if (a.StartsWith("click:"))
        {
            string label = a.Substring(6);
            foreach (var b in UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.Button>())
                foreach (var t in b.GetComponentsInChildren<UnityEngine.UI.Text>())
                    if (t.text.ToLowerInvariant().Contains(label)) { b.onClick.Invoke(); return; }
            throw new Exception("no button " + label);
        }
    }

    static void RunTests()
    {
        var api = ScriptableObject.CreateInstance<TestRunnerApi>();
        api.RegisterCallbacks(new Results());
        api.Execute(new ExecutionSettings(new Filter { testMode = TestMode.EditMode }));
    }

    class Results : ICallbacks
    {
        public void RunStarted(ITestAdaptor t) { }
        public void TestStarted(ITestAdaptor t) { }
        public void TestFinished(ITestResultAdaptor r) { }
        public void RunFinished(ITestResultAdaptor r)
        {
            var sb = new StringBuilder($"{DateTime.Now:HH:mm:ss} pass={r.PassCount} fail={r.FailCount} skip={r.SkipCount}\n");
            Walk(r, sb); File.WriteAllText("Automation/tests.txt", sb.ToString());
        }
        static void Walk(ITestResultAdaptor r, StringBuilder sb)
        {
            if (!r.HasChildren) { if (r.TestStatus == TestStatus.Failed) sb.Append($"FAIL {r.FullName}: {r.Message}\n"); return; }
            foreach (var c in r.Children) Walk(c, sb);
        }
    }
}
#endif

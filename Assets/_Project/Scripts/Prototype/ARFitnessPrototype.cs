using System.Collections.Generic;
using System.Diagnostics;
using FitBeasts.AR;
using FitBeasts.Core;
using FitBeasts.Encounters;
using FitBeasts.Exercises;
using FitBeasts.PoseTracking;
using FitBeasts.UI;
using FitBeasts.World;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using Debug = UnityEngine.Debug;

namespace FitBeasts.Prototype
{
    /// <summary>AR encounter: shared-camera pose tracking, real rep counting, auto-placed 3D FitBeast, game HUD.</summary>
    public sealed class ARFitnessPrototype : MonoBehaviour
    {
        [Header("AR")]
        public ARCameraManager cameraManager;
        public ARRaycastManager raycastManager;
        public ARAnchorManager anchorManager;
        public ARPlaneManager planeManager;
        public GameObject creaturePrefab;              // fallback when no model is assigned
        [Tooltip("One model per ContentDb.All entry: Pyro, Aquor, Leafling, Voltix, Terron.")]
        public GameObject[] creatureModels;
        [Tooltip("Euler correction per model so it stands upright facing the player.")]
        public Vector3[] creatureRotations;

        [Header("Pose")]
        public TextAsset poseModel;                    // pose_landmarker_lite.bytes
        [Range(4, 30)] public float inferenceHz = 12f;
        public int frameWidth = 320;
        [Tooltip("CCW rotation that makes the sensor image upright. Portrait back camera is normally 270.")]
        public int rotationCcw = 270;

        [Header("Challenge")]
        public ExerciseConfig squat = new ExerciseConfig { TargetReps = 10 };   // kept for scene serialization
        public ExerciseType exercise = ExerciseType.Squat;

        private IFrameSource _frames; private WebCamFrameSource _front; private UnityEngine.UI.RawImage _video; private int _rotOffset;
        private enum Phase { Reveal, Front } private Phase _phase = Phase.Reveal; private float _bodyOkT, _countdown = -1f, _awayT;
        private DiscoveryPoint _point; private MapWorld _mini; private RenderTexture _miniRt; private IPoseEstimator _estimator; private readonly PoseFrame _pose = new PoseFrame();
        private IExerciseDetector _detector; private ProgressionService _prog; private EncounterSession _session; private CreatureDef _def; private int _target = 10;
        private readonly List<ARRaycastHit> _hits = new List<ARRaycastHit>();
        private CreatureView _creature; private Transform _spot; private float _nextAutoPlace, _trackingSince = -1f;
        private EncounterHud _hud; private bool _running, _showDebug, _finished; private string _error = "", _idle = "", _pointId, _trainId; private int _combo, _maxCombo; private CreatureDef _sessionDef; private float _slowT, _fastT;
        private OwnedCreature Trainee => _trainId == null ? null : _prog.Data.creatures.Find(c => c.instanceId == _trainId);
        private float _nextInfer, _fpsAcc, _fps, _infMsAcc, _infMs, _infHz, _infHzStart, _logAt; private int _fpsN, _infN, _infCount;
        private GUIStyle _s;

        private void Start()
        {
            Screen.orientation = ScreenOrientation.Portrait; Application.targetFrameRate = 60; Screen.sleepTimeout = SleepTimeout.NeverSleep;
            _prog = GameServices.Instance != null ? GameServices.Instance.Prog : new ProgressionService(new SaveStore(System.IO.Path.Combine(Application.persistentDataPath, "save.json")));
            var labels = new string[ContentDb.All.Length]; for (int i = 0; i < labels.Length; i++) labels[i] = ContentDb.ShortName(ContentDb.All[i].Exercise);
            _hud = new EncounterHud(labels)
            {
                OnStartStop = () => { if (_phase == Phase.Reveal) EnterFront(); else if (_running) StopEncounter(); else { _countdown = -1f; StartEncounter(); } },
                OnMenu = GoMenu, OnDebug = () => _showDebug = !_showDebug,
                OnPickExercise = i => SetExercise(ContentDb.All[i].Exercise)
            };
            var gs = GameServices.Instance;
            if (gs != null && gs.PendingCreature != null) { exercise = gs.PendingCreature.Exercise; _pointId = gs.PendingPointId; _point = gs.PendingPoint; gs.PendingCreature = null; gs.PendingPointId = null; gs.PendingPoint = null; }
            if (gs != null && gs.PendingTrainInstance != null) { _trainId = gs.PendingTrainInstance; gs.PendingTrainInstance = null; var o = Trainee; if (o != null) exercise = ContentDb.Get(o.creatureId).Exercise; else _trainId = null; }
            UiKit.ReducedMotion = _prog.Data.settings.reducedMotion; _hud.SetChipsVisible(false);
            SetExercise(exercise);
            if (cameraManager) { var c = cameraManager.GetComponent<Camera>(); if (c) c.cullingMask &= ~((1 << MapWorld.MapLayer) | (1 << ModelPreview.Layer) | (1 << StoryStage.Layer)); }
            if (_point != null && GeoTracker.Instance != null && GeoTracker.Instance.HasFix)
            {
                _miniRt = new RenderTexture(384, 384, 16, RenderTextureFormat.ARGB32) { antiAliasing = 2 };
                _mini = new GameObject("Minimap").AddComponent<MapWorld>(); _mini.Init(null, true, _miniRt); _hud.ShowMinimap(_miniRt);
            }
            if (poseModel == null) { _error = "Pose model missing from this build."; return; }
            try { _estimator = new MediaPipePoseEstimator(poseModel); }
            catch (System.Exception e) { var ie = e; while (ie.InnerException != null) ie = ie.InnerException; _error = "Pose init failed: " + ie.GetType().Name + ": " + ie.Message; Debug.LogError(e); }
            if (_trainId != null) EnterFront();   // training skips the reveal: straight to the selfie camera
        }

        /// <summary>CAPTURE: pause AR (back camera) and switch to the front camera so the player can prop the phone up and exercise.</summary>
        private void EnterFront()
        {
            if (_phase == Phase.Front) return;
            _phase = Phase.Front; Feedback.Evolve(); _hud.HideMinimap(); _hud.SetPointer(null); _hud.SetStartVisible(true); _hud.CompactStart(); if (_mini) _mini.Cam.enabled = false;
            var session = FindObjectOfType<ARSession>(); if (session) session.enabled = false;
            if (cameraManager) { var bg = cameraManager.GetComponent<ARCameraBackground>(); if (bg) bg.enabled = false; cameraManager.enabled = false; var cam = cameraManager.GetComponent<Camera>(); if (cam) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; } }
            if (planeManager) { foreach (var pl in planeManager.trackables) pl.gameObject.SetActive(false); planeManager.enabled = false; }
            if (_spot) _spot.gameObject.SetActive(false);
            _hud.ShowCreature(_def, Trainee != null ? Trainee.stage : 1);
            _idle = Trainee != null ? $"Train with {_def.NameAt(Trainee.stage)}! Every clean rep builds your Bond." : $"{_def.DisplayName} accepts your challenge!";
            StartCoroutine(OpenFrontCamera());
        }

        private System.Collections.IEnumerator OpenFrontCamera()
        {
            yield return new WaitForSecondsRealtime(0.6f);   // let ARCore release the back camera first
            try { _front = new WebCamFrameSource(frameWidth); _frames = _front; } catch (System.Exception e) { _error = "Front camera unavailable: " + e.Message; yield break; }
            var canvas = new GameObject("VideoCanvas", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler)).GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 0;
            var holder = new GameObject("Mirror", typeof(RectTransform)).GetComponent<RectTransform>(); holder.SetParent(canvas.transform, false); UiKit.Stretch(holder);
            holder.localScale = new Vector3(_front.Mirrored ? -1f : 1f, 1f, 1f);
            _video = new GameObject("Video", typeof(RectTransform), typeof(UnityEngine.UI.RawImage)).GetComponent<UnityEngine.UI.RawImage>(); _video.transform.SetParent(holder, false);
            _video.rectTransform.anchorMin = _video.rectTransform.anchorMax = new Vector2(.5f, .5f); _video.texture = _front.Cam; _video.raycastTarget = false;
        }

        private void LayoutVideo()
        {
            if (_video == null || _front == null || !_front.Ready) return;
            int a = _front.Cam.videoRotationAngle; bool rot = a % 180 != 0; float tw = _front.Cam.width, th = _front.Cam.height, A = rot ? th / tw : tw / th;
            var pr = ((RectTransform)_video.transform.parent).rect; float w, h;
            if (A > pr.width / pr.height) { h = pr.height; w = h * A; } else { w = pr.width; h = w / A; }
            _video.rectTransform.sizeDelta = rot ? new Vector2(h, w) : new Vector2(w, h); _video.rectTransform.localEulerAngles = new Vector3(0, 0, -a);
            _video.uvRect = _front.Cam.videoVerticallyMirrored ? new Rect(0, 1, 1, -1) : new Rect(0, 0, 1, 1);
        }

        private void OnDestroy() { _estimator?.Dispose(); _frames?.Dispose(); if (_miniRt) { _miniRt.Release(); Destroy(_miniRt); } }

        // ---------- encounter flow ----------
        private void SetExercise(ExerciseType t)
        {
            if (_running) StopEncounter();
            var tr = Trainee;
            exercise = t; _def = tr != null ? ContentDb.Get(tr.creatureId) : ContentDb.ForExercise(t); _finished = false; _combo = _maxCombo = 0;
            _sessionDef = tr == null ? _def : new CreatureDef { Id = _def.Id, DisplayName = _def.DisplayName, Element = _def.Element, Rarity = _def.Rarity, Exercise = _def.Exercise, TargetReps = 10, TimeLimitSeconds = 120f, StageNames = _def.StageNames };
            _target = _sessionDef.TargetReps;
            _detector = ExerciseFactory.Create(t, _target);
            _detector.RepCompleted += ok =>
            {
                if (ok)
                {
                    _combo++; _maxCombo = Mathf.Max(_maxCombo, _combo); if (_creature) _creature.Hit(); _hud.Pulse(); _hud.Combo(_combo); Feedback.Rep(_combo);
                    int done = _detector.GetResult().ValidReps, left = _target - done;
                    if (Trainee != null) { _hud.BumpCreature(); _hud.FloatAtCreature("+1 Bond", UiKit.Gold, 64); }
                    else
                    {
                        bool crit = _combo >= 3 && _combo % 3 == 0; int dmg = Mathf.RoundToInt(100f / Mathf.Max(1, _target) * (crit ? 1.5f : 1f) * Random.Range(0.9f, 1.1f));
                        _hud.HitCreature(crit); Feedback.Hit(); _hud.FloatAtCreature(crit ? $"CRIT -{dmg}!" : $"-{dmg}", crit ? UiKit.Gold : UiKit.Danger, crit ? 92 : 76);
                        if (left == 1) _hud.Announce("FINISH IT!", UiKit.Gold);
                        else if (done == Mathf.CeilToInt(_target / 2f)) _hud.Announce($"{_def.DisplayName} is weakening!", UiKit.Vitalis);
                        else if (crit) _hud.Announce($"COMBO x{_combo}!", UiKit.Gold);
                    }
                }
                else { _combo = 0; _hud.Combo(0); _hud.Float(exercise == ExerciseType.Squat || exercise == ExerciseType.Lunge || exercise == ExerciseType.PushUp ? "Deeper!" : "Bigger!", UiKit.Danger); Feedback.BadRep(); }
            };
            _hud.HideResult(); _hud.SetCreature(_def, ContentDb.IndexOf(_def)); _idle = _def.Intro;
            if (tr != null) { _hud.SetTitle($"{_def.NameAt(tr.stage)}  (training)", $"Stage {tr.stage}"); _idle = $"Train with {_def.NameAt(tr.stage)}! Every clean rep builds your Bond."; }
            SpawnCreature();
        }

        private void StartEncounter()
        {
            if (_estimator == null) { _idle = _error.Length > 0 ? _error : "Pose tracking is not available."; return; }
            SetExercise(exercise);
            var now = Now;
            _session = new EncounterSession(_sessionDef, now); _session.StartAttempt(now); _running = true;
        }

        private void StopEncounter()
        {
            if (!_running || _session == null) { _running = false; return; }
            TickEncounter(); if (!_running) return;      // it finished on this very frame
            _running = false; _session.Abandon(Now);
            var rec = _session.BuildRecord(); rec.maxCombo = _maxCombo;
            if (_trainId != null && rec.validReps > 0) { rec.mode = "train"; rec.trainedInstanceId = _trainId; int before = Trainee.stage; int st = _prog.CompleteTraining(rec); _idle = $"Stopped. {rec.validReps} reps added to your Bond."; if (st > before) StartCoroutine(EvolveSequence(before, st)); }
            else if (rec.validReps + rec.invalidReps > 0) { _prog.RecordFailed(rec); _idle = $"Stopped. {rec.validReps} reps saved as practice."; }
            else _idle = "Stopped.";
            _detector.Reset();
        }

        private void TickEncounter()
        {
            if (!_running || _session == null) return;
            var phase = _session.Tick(Now, _detector.GetResult());
            if (phase == EncounterPhase.Success)
            {
                _running = false; _finished = true;
                var rec = _session.BuildRecord(); rec.maxCombo = _maxCombo; rec.pointId = _pointId;
                if (_trainId != null) { FinishTraining(rec); return; }
                int eggsBefore = _prog.Data.eggs.Count; bool paid = _prog.CompleteEncounter(rec, _session.Def);
                if (paid && _pointId != null) { _prog.SetCooldown(_pointId, System.DateTimeOffset.UtcNow.ToUnixTimeSeconds() + Overworld.CooldownSeconds); _pointId = null; }
                StartCoroutine(CaptureFinale(rec, paid, _prog.Data.eggs.Count > eggsBefore));
            }
            else if (phase == EncounterPhase.TimedOut)
            {
                _running = false; _finished = true;
                var rec = _session.BuildRecord(); rec.maxCombo = _maxCombo; rec.pointId = _pointId;
                if (_trainId != null) { FinishTraining(rec); return; }
                if (rec.validReps + rec.invalidReps > 0) _prog.RecordFailed(rec);
                if (_creature) _creature.Flee(); Feedback.Fail();
                _hud.ShowResult($"{_def.DisplayName} slipped away", $"You did {rec.validReps} of {_target}.\nNo penalty. Try again!", UiKit.Ember, "Try again", () => { SetExercise(exercise); _hud.ShowCreature(_def, 1); }, "Back to the map", () => Go(SceneIds.WorldMap));
            }
        }

        /// <summary>Knock-out moment, then the reward reveal: grade, star power, maybe a shiny.</summary>
        private System.Collections.IEnumerator CaptureFinale(EncounterRecord rec, bool paid, bool gotEgg)
        {
            _hud.FlashScreen(Color.white); Feedback.Hit(); _hud.HitCreature(true); _hud.Announce("CAPTURED!", UiKit.Gold);
            if (_creature) _creature.Capture();
            yield return new WaitForSecondsRealtime(1.3f);
            if (!paid) { _hud.ShowResult("Already captured", "This encounter's reward was already claimed.", UiKit.Gold, "Back to the map", () => Go(SceneIds.WorldMap), "See my FitBeasts", () => Go(SceneIds.Collection)); yield break; }
            var o = _prog.LastCaught; string g = _prog.LastGrade; int total = rec.validReps + rec.invalidReps;
            int form = total == 0 ? 0 : Mathf.RoundToInt(100f * rec.validReps / total); int bonus = CatchQuality.BonusVitalis(g);
            string gradeLine = g == "S" ? "PERFECT! Flawless form and an unbroken combo." : g == "A" ? "Great form!" : g == "B" ? "Good job! Cleaner reps earn a better grade." : "Captured! Go deeper on each rep for a better grade.";
            string body = $"{gradeLine}\n+{rec.xpAwarded} XP   +{rec.vitalisAwarded} Vitalis" + (bonus > 0 ? $" (grade bonus +{bonus})" : "") + (_maxCombo >= 3 ? $"\nBest combo x{_maxCombo}" : "")
                + (gotEgg ? "\nYou also found an EGG! Walk 1 km to hatch it." : "") + $"\n\nNova: \"{StoryScript.CaptureCheers[_prog.Data.encounters.Count % StoryScript.CaptureCheers.Length]}\"";
            _hud.SetVisible(false);
            Celebrate.Show($"GRADE {g}  -  {form}% FORM", (o != null && o.shiny ? "SHINY " : "") + $"{_def.DisplayName} captured!", o != null && o.shiny ? UiKit.ShinyCol : UiKit.Vitalis,
                _def, 1, o != null ? o.stars : 1, o != null && o.shiny, body, "BACK TO THE MAP", () => Go(SceneIds.WorldMap), "See my FitBeasts", () => Go(SceneIds.Collection));
        }

        private void FinishTraining(EncounterRecord rec)
        {
            var o = Trainee; int before = o != null ? o.stage : 1; rec.mode = "train"; rec.trainedInstanceId = _trainId;
            int st = rec.validReps > 0 ? _prog.CompleteTraining(rec) : 0;
            if (st > before) { StartCoroutine(EvolveSequence(before, st)); return; }
            Feedback.Success(); o = Trainee;
            string bond = o == null ? "" : o.stage >= ProgressionService.MaxStage ? "Fully evolved. Training still earns XP." : $"Bond {o.bondReps}/{ProgressionService.BondNeeded(o.stage)}: {ProgressionService.BondNeeded(o.stage) - o.bondReps} more reps to evolve.";
            _hud.ShowResult(rec.status == EncounterStatus.Success ? "Set complete!" : "Good effort!", $"+{rec.validReps} Bond   +{rec.xpAwarded} XP   +{rec.vitalisAwarded} Vitalis\n{bond}\nRest about a minute, then go again.",
                UiKit.Vitalis, "Train again", () => SetExercise(exercise), "My FitBeasts", () => Go(SceneIds.Collection));
        }

        /// <summary>Evolution earned by exercise, shown right in AR: the beast spins into light and returns bigger.</summary>
        private System.Collections.IEnumerator EvolveSequence(int from, int to)
        {
            Feedback.Evolve(); if (_creature) _creature.Capture(); _hud.BumpCreature();
            _hud.SetCoach($"What? {_def.NameAt(from)} is evolving!");
            yield return new WaitForSecondsRealtime(1.5f);
            SpawnCreature(); _hud.FlashScreen(Color.white); if (_phase == Phase.Front) _hud.ShowCreature(_def, to);
            var o = Trainee;
            Celebrate.Show("EVOLUTION!", $"{_def.NameAt(from)} became {_def.NameAt(to)}!", UiKit.Gold, _def, to, o != null ? o.stars : 0, o != null && o.shiny,
                $"Stage {to} of {ProgressionService.MaxStage}. Your training made it stronger in battle too.\n\nNova: \"Evolution only happens when trainer and beast truly move together.\"",
                "KEEP TRAINING", () => SetExercise(exercise), "My FitBeasts", () => Go(SceneIds.Collection));
        }

        private void OnApplicationPause(bool paused) { if (paused && _running) { StopEncounter(); _idle = "Paused. Your reps so far were saved."; } }

        private void GoMenu()
        {
            if (_running) StopEncounter();
            if (_pointId != null && GameServices.Instance != null) { GameServices.Instance.SnoozedPoints[_pointId] = Time.realtimeSinceStartup + 120f; Go(SceneIds.WorldMap); return; }
            Go(SceneIds.MainMenu);
        }
        private static void Go(string id) { if (GameServices.Instance != null) GameServices.Instance.Go(id); }

        // ---------- per frame ----------
        public bool Running => _running; public bool Finished => _finished; public bool InFront => _phase == Phase.Front;
        /// <summary>Game clock for encounter timing (follows Time.captureFramerate when recording; equals real time on a phone).</summary>
        private static double Now => Time.unscaledTimeAsDouble;

        private void Update()
        {
            _fpsAcc += Time.unscaledDeltaTime; _fpsN++;
            if (_fpsAcc >= 1f) { _fps = _fpsN / _fpsAcc; _fpsAcc = 0; _fpsN = 0; }
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) GoMenu();

            bool tracking = ARSession.state == ARSessionState.SessionTracking;
            if (_phase == Phase.Reveal)
            {
                if (tracking && _trackingSince < 0) _trackingSince = Time.unscaledTime;
                HandleTapPlace(); AutoPlace(tracking); UpdateSighting();
                var geo = GeoTracker.Instance;
                if (_mini && geo != null && geo.HasFix) { _mini.SetPlayer(geo.Lat, geo.Lon, geo.Accuracy); if (_mini.SelectedPoint == null) _mini.SelectById(_pointId); }
                if (_point != null && geo != null && geo.HasFix && geo.DistanceTo(_point) > Overworld.EligibleRadius * 2f)
                { _awayT += Time.unscaledDeltaTime; if (_awayT > 4f) { _point = null; Go(SceneIds.WorldMap); } }
                else _awayT = 0;
            }
            else LayoutVideo();

            if (_estimator != null && !Demo && _phase == Phase.Front && _front != null && _front.Ready && Time.unscaledTime >= _nextInfer)
            {
                _nextInfer = Time.unscaledTime + 1f / inferenceHz;
                if (_frames.TryUpdate()) RunPose();
            }
            TickEncounter();
            UpdateHud();

            if (Time.unscaledTime > _logAt)
            {
                _logAt = Time.unscaledTime + 5f;
                Debug.Log($"[FitBeasts][perf] fps={_fps:F1} inferHz={_infHz:F1} inferMs={_infMs:F1} mem={UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576f:F0}MB tracking={ARSession.state}");
            }
        }

        private void RunPose()
        {
            var sw = Stopwatch.StartNew();
            int rot = (((_frames.SuggestedRotationCcw + _rotOffset) % 360) + 360) % 360; bool swap = rot == 90 || rot == 270; rotationCcw = rot;
            _pose.Aspect = swap ? (float)_frames.Height / _frames.Width : (float)_frames.Width / _frames.Height;
            bool ok = false;
            try { ok = _estimator.Estimate(_frames.Texture, rot, Time.realtimeSinceStartupAsDouble, _pose); }
            catch (System.Exception e) { _error = "Inference error: " + e.Message; }
            sw.Stop();
            _infMsAcc += (float)sw.Elapsed.TotalMilliseconds; _infN++; _infCount++;
            if (_infN >= 10) { _infMs = _infMsAcc / _infN; _infMsAcc = 0; _infN = 0; }
            if (Time.unscaledTime - _infHzStart >= 2f) { _infHz = _infCount / (Time.unscaledTime - _infHzStart); _infCount = 0; _infHzStart = Time.unscaledTime; }
            if (!ok) _pose.HasPose = false;
            if (_running) { _pose.Timestamp = Now; _detector.ProcessPose(_pose); TickEncounter(); }
        }

        private bool LegsVisible()
        {
            // Hips and knees are enough: the squat counter estimates the shin when the feet are out of frame.
            bool Side(int h, int k) => _pose.Vis(h) >= 0.4f && _pose.Vis(k) >= 0.4f;
            return _pose.HasPose && (Side(Lm.LHip, Lm.LKnee) || Side(Lm.RHip, Lm.RKnee));
        }

        /// <summary>Exercise-specific "ready to start" pose: what the detector needs to see before the countdown begins.</summary>
        private bool ReadyPose()
        {
            if (!_pose.HasPose) return false;
            bool V(params int[] ids) { foreach (var i in ids) if (_pose.Vis(i) < 0.4f) return false; return true; }
            switch (exercise)
            {
                case ExerciseType.PushUp: return PushUpDetector.InPlank(_pose);
                case ExerciseType.Lunge: return V(Lm.LHip, Lm.LKnee, Lm.RHip, Lm.RKnee);
                case ExerciseType.HighKnees: return V(Lm.LHip, Lm.LKnee, Lm.RHip, Lm.RKnee, Lm.LShoulder, Lm.RShoulder);
                case ExerciseType.JumpingJack: return V(Lm.LShoulder, Lm.RShoulder, Lm.LHip, Lm.RHip) && (V(Lm.LKnee, Lm.RKnee) || V(Lm.LAnkle, Lm.RAnkle)) && (V(Lm.LWrist) || V(Lm.LElbow)) && (V(Lm.RWrist) || V(Lm.RElbow));
                default: return LegsVisible();
            }
        }

        private void UpdateHud()
        {
            var r = _detector.GetResult(); bool legs = ReadyPose();
            _hud.SetBody(!_pose.HasPose ? 0 : legs ? 2 : 1);
            _hud.SetReps(r.ValidReps, _target, ContentDb.Pretty(exercise));
            _hud.SetTimer(_running && _session != null ? _session.TimeLeft(Now) : -1f);
            _hud.SetRunning(_running);
            if (_phase == Phase.Front && !_running && !_finished && _error.Length == 0)
            {
                if (_countdown >= 0f) { _countdown -= Time.unscaledDeltaTime; if (_countdown <= 0f) { _countdown = -1f; _bodyOkT = 0; StartEncounter(); Feedback.Reward(); _hud.Announce(Trainee != null ? "TRAIN!" : "FIGHT!", UiKit.Ember); } }
                else if (legs) { _bodyOkT += Time.unscaledDeltaTime; if (_bodyOkT > 1.2f) { _countdown = 3.2f; Feedback.Tap(); } }
                else _bodyOkT = 0;
            }
            _hud.SetCoach(_countdown >= 0f ? $"Get ready... {Mathf.CeilToInt(_countdown)}" : Coach(r, legs));
            _hud.SetStartLabel(_phase == Phase.Reveal ? "CAPTURE!" : null);
            var tr = Trainee;
            if (tr != null)
            {
                int need = ProgressionService.BondNeeded(tr.stage), have = tr.bondReps + r.ValidReps;
                if (tr.stage >= ProgressionService.MaxStage) _hud.SetMeter(1f, "Fully evolved", UiKit.Gold); else _hud.SetMeter(have / (float)need, $"Bond {Mathf.Min(have, need)}/{need}", UiKit.Gold);
            }
            else { float hp = 1f - r.ValidReps / (float)Mathf.Max(1, _target); _hud.SetMeter(hp, $"HP {Mathf.RoundToInt(hp * 100)}%", Color.Lerp(UiKit.Danger, UiKit.Vitalis, hp)); }
            // Thermal / performance guard: lower pose rate when rendering struggles, restore when it recovers.
            if (_fps > 0 && _fps < 22f) { _slowT += Time.unscaledDeltaTime; _fastT = 0; if (_slowT > 3f && inferenceHz > 6f) { inferenceHz -= 2f; _slowT = 0; } }
            else if (_fps > 40f) { _fastT += Time.unscaledDeltaTime; _slowT = 0; if (_fastT > 5f && inferenceHz < 12f) { inferenceHz += 1f; _fastT = 0; } }
            _hud.Tick(Time.unscaledDeltaTime);
        }

        private string Coach(ExerciseResult r, bool legs)
        {
            if (_error.Length > 0) return _error;
            if (_phase == Phase.Reveal)
            {
                if (_awayT > 0) return $"{_def.DisplayName} is getting away! Walk back towards it.";
                if (_spot == null) return $"Look around slowly... {_def.DisplayName} is close!";
                if (_seenT <= 0.25f) return FindHint() ?? $"Look around for {_def.DisplayName}!";
                return $"There it is! Tap CAPTURE to take {_def.DisplayName}'s challenge.";
            }
            if (_finished) return _idle;
            if (!_running)
            {
                if (_front == null || !_front.Ready) return "Switching to the front camera...";
                if (exercise == ExerciseType.PushUp)
                {
                    if (!_pose.HasPose) return "Put the phone on the floor facing you, about an arm's length in front of your head.";
                    if (!legs) return "Get into a plank facing the phone: shoulders and hands in view.";
                }
                else
                {
                    if (!_pose.HasPose) return "Prop the phone up facing you, then step back until your whole body is in view.";
                    if (!legs) return exercise == ExerciseType.JumpingJack ? "Step back so your arms AND knees are in the frame." : "Step back about a metre so your knees are in the frame.";
                }
                return ((int)(Time.unscaledTime / 6f) % 2 == 0 ? _idle : ContentDb.HowTo(exercise)) + "  Hold still to begin.";
            }
            return StateCoach(r);
        }

        private string StateCoach(ExerciseResult r)
        {
            var x = exercise;
            switch (r.State)
            {
                case ExerciseState.WaitingForPlayer: case ExerciseState.TrackingLost:
                    return x == ExerciseType.PushUp ? "Plank facing the phone: shoulders and hands in view." : "Step into view: head to knees at least.";
                case ExerciseState.Calibrating:
                    return x == ExerciseType.PushUp ? "Hold the top of your plank..." : x == ExerciseType.JumpingJack ? "Stand tall, arms down, feet together..." : "Stand tall and hold still...";
                case ExerciseState.Descending:
                    return x == ExerciseType.Lunge ? "Step and lower..." : x == ExerciseType.PushUp ? "Lower your chest..." : x == ExerciseType.JumpingJack ? "Open wide!" : "Lower...";
                case ExerciseState.Bottom:
                    return x == ExerciseType.Lunge ? "Back knee down. Now push up!" : x == ExerciseType.PushUp ? "Good! Push up!" : x == ExerciseType.JumpingJack ? "Now jump back in!" : "Good! Now up!";
                case ExerciseState.Ascending:
                    return x == ExerciseType.HighKnees ? "Other knee!" : x == ExerciseType.JumpingJack ? "Feet together!" : "Drive up!";
            }
            if (r.InvalidReps > r.ValidReps)
                return x switch
                {
                    ExerciseType.Lunge => "Step further and drop your back knee towards the floor.",
                    ExerciseType.PushUp => "Lower your chest further, keep your body straight.",
                    ExerciseType.JumpingJack => "Arms higher and feet wider!",
                    _ => "Go deeper so the rep counts!",
                };
            return x == ExerciseType.HighKnees ? $"Run on the spot, knees up! {Mathf.Max(0, _target - r.ValidReps)} to go" : $"Go! {ContentDb.Pretty(x)}: {Mathf.Max(0, _target - r.ValidReps)} to go";
        }

        // ---------- creature placement ----------
        private void HandleTapPlace()
        {
            var ts = UnityEngine.InputSystem.Touchscreen.current;
            if (ts == null || !ts.primaryTouch.press.wasPressedThisFrame || _running) return;
            Vector2 pos = ts.primaryTouch.position.ReadValue();
            if (pos.y < Screen.height * 0.17f || pos.y > Screen.height * 0.72f) return;   // HUD areas
            var es = UnityEngine.EventSystems.EventSystem.current;
            if (es != null && es.IsPointerOverGameObject(ts.primaryTouch.touchId.ReadValue())) return;
            if (_creature && cameraManager) { var sp = cameraManager.GetComponent<Camera>().WorldToScreenPoint(_creature.transform.position + Vector3.up * 0.2f); if (sp.z > 0 && Vector2.Distance(sp, pos) < Screen.width * 0.18f) { _creature.Hit(); Feedback.Hit(); return; } }
            if (!raycastManager.Raycast(pos, _hits, TrackableType.PlaneWithinPolygon)) return;
            var hit = _hits[0]; PlaceAt(hit.pose, planeManager.GetPlane(hit.trackableId));
        }

        /// <summary>The wild beast always appears within ~2 s, right in front of the player, even when ARCore finds no floor
        /// (night, dark asphalt, grass). If a floor plane shows up later it settles onto it.</summary>
        private void AutoPlace(bool tracking)
        {
            if (Time.unscaledTime < _nextAutoPlace || !cameraManager) return;
            _nextAutoPlace = Time.unscaledTime + 0.5f;
            var cam = cameraManager.transform;
            if (_spot == null)
            {
                if (!tracking && Time.timeSinceLevelLoad < 2.5f) return;          // give AR a moment to start
                if (tracking && Time.unscaledTime - Mathf.Max(0, _trackingSince) < 1.0f && Time.timeSinceLevelLoad < 4f) return;
                var fwd = Vector3.ProjectOnPlane(cam.forward, Vector3.up); fwd = fwd.sqrMagnitude < 1e-3f ? Vector3.forward : fwd.normalized;
                var pos = cam.position + fwd * 2.4f; pos.y = FloorY(pos, cam.position.y);
                try { PlaceAt(new Pose(pos, Quaternion.LookRotation(-fwd)), null); }
                catch (System.Exception e) { Debug.LogError("[FitBeasts] place failed: " + e); }
                _hud.Announce($"A wild {_def.DisplayName}!", UiKit.ElementColor(_def.Element)); Feedback.Reward();
                return;
            }
            // settle onto a real floor if ARCore finds one under the creature
            if (tracking && _creature) { var p = _spot.position; float y = FloorY(p, cam.position.y); if (Mathf.Abs(y - p.y) > 0.05f) _spot.position = new Vector3(p.x, Mathf.Lerp(p.y, y, 0.5f), p.z); }
        }

        /// <summary>Floor height under a point: a detected horizontal plane if there is one, else ~1.3 m below the phone.</summary>
        private float FloorY(Vector3 at, float camY)
        {
            float guess = camY - 1.3f;
            if (planeManager == null) return guess;
            float best = guess, bestD = float.MaxValue;
            foreach (var pl in planeManager.trackables)
            {
                if (pl.alignment != PlaneAlignment.HorizontalUp) continue; float py = pl.transform.position.y;
                if (py > camY - 0.4f || py < camY - 2.2f) continue;                // tables, or far below
                float d = Vector2.Distance(new Vector2(pl.transform.position.x, pl.transform.position.z), new Vector2(at.x, at.z));
                if (d < bestD) { bestD = d; best = py; }
            }
            return best;
        }

        // ---------- "find it" guidance: CAPTURE appears once the beast is in view ----------
        private float _seenT, _lostT; private bool _spotted;
        private void UpdateSighting()
        {
            if (_phase != Phase.Reveal) { _hud.SetPointer(null); _hud.SetStartVisible(true); return; }
            bool inView = false; Vector2 dir = Vector2.zero;
            if (_creature && cameraManager)
            {
                var cam = cameraManager.GetComponent<Camera>(); var c = _creature.transform.position + Vector3.up * 0.4f;
                var vp = cam.WorldToViewportPoint(c); inView = vp.z > 0 && vp.x > 0.08f && vp.x < 0.92f && vp.y > 0.12f && vp.y < 0.88f;
                var local = cam.transform.InverseTransformPoint(c); dir = new Vector2(local.x, local.z < 0 ? 0 : local.y);
                if (local.z < 0 && Mathf.Abs(local.x) < 0.3f) dir = new Vector2(1f, 0);    // straight behind: turn either way
                dir = dir.sqrMagnitude < 1e-4f ? Vector2.right : dir.normalized;
            }
            if (inView) { _seenT += Time.unscaledDeltaTime; _lostT = 0; } else { _lostT += Time.unscaledDeltaTime; if (_lostT > 0.6f) _seenT = 0; }
            bool show = _creature && (_seenT > 0.25f || (inView && _spotted));
            if (show && !_spotted) { _spotted = true; Feedback.Success(); _hud.Announce($"{_def.DisplayName} spotted!", UiKit.Gold); }
            _hud.SetStartVisible(show);
            _hud.SetPointer(_creature && !inView ? dir : (Vector2?)null);
        }
        private string FindHint()
        {
            if (!_creature || !cameraManager) return null;
            var local = cameraManager.transform.InverseTransformPoint(_creature.transform.position);
            if (local.z < 0 && Mathf.Abs(local.x) < Mathf.Abs(local.z)) return $"{_def.DisplayName} is behind you! Turn around.";
            if (Mathf.Abs(local.x) > Mathf.Abs(local.z) * 0.4f) return $"{_def.DisplayName} is to your {(local.x < 0 ? "left" : "right")}. Follow the arrow!";
            return local.y < 0 ? $"Look down a little, {_def.DisplayName} is on the ground." : $"Look up a little to find {_def.DisplayName}.";
        }

        private void PlaceAt(Pose pose, ARPlane plane)
        {
            ARAnchor a = plane != null ? anchorManager.AttachAnchor(plane, pose) : null;
            Transform t = a != null ? a.transform : new GameObject("CreatureSpot").transform;
            if (a == null) t.SetPositionAndRotation(pose.position, pose.rotation);
            if (_spot) Destroy(_spot.gameObject);
            _spot = t; SpawnCreature();
        }

        private void SpawnCreature()
        {
            if (_creature) Destroy(_creature.gameObject); _creature = null;
            if (_spot == null || _def == null) return;
            int i = ContentDb.IndexOf(_def);
            var set = CreatureModelSet.Instance;
            var model = creatureModels != null && i >= 0 && i < creatureModels.Length && creatureModels[i] ? creatureModels[i] : set != null && set.Model(i) ? set.Model(i) : creaturePrefab;
            var rot = creatureRotations != null && i >= 0 && i < creatureRotations.Length ? Quaternion.Euler(creatureRotations[i]) : set != null ? set.Rotation(i) : Quaternion.identity;
            _creature = CreatureView.Create(_spot, model, UiKit.ElementColor(_def.Element), cameraManager ? cameraManager.transform : null, rot);
            var tr = Trainee; if (tr != null) _creature.transform.localScale = Vector3.one * (1f + (tr.stage - 1) * 0.18f);
            else { _creature.transform.localScale = Vector3.one * 1.9f; _creature.AddBeacon(UiKit.ElementColor(_def.Element)); }
        }

        // ---------- overlay: skeleton + optional debug ----------
        private void OnGUI()
        {
            if (_prog != null && _prog.Data.settings.showSkeleton && !_finished) DrawSkeleton();
            if (_phase == Phase.Front && !_running && !_finished && !ReadyPose() && exercise != ExerciseType.PushUp) DrawBodyGuide();
            if (!_showDebug) return;
            if (_s == null) _s = new GUIStyle(GUI.skin.label) { richText = true };
            int fs = Mathf.RoundToInt(Screen.height * 0.016f); _s.fontSize = fs; GUI.skin.button.fontSize = fs;
            var r = _detector.GetResult(); float y = Screen.height * 0.47f;
            GUI.Box(new Rect(10, y, Screen.width * 0.62f, fs * 8f), GUIContent.none);
            GUI.Label(new Rect(20, y + 6, Screen.width * 0.6f, fs * 8f),
                $"FPS {_fps:F0}  pose {_infHz:F1} Hz  {_infMs:F0} ms\nAR {ARSession.state}  planes {planeManager.trackables.count}\nrot {rotationCcw}  aspect {_pose.Aspect:F2}\nangle {r.KneeAngle:F0}  {r.State}\nvalid {r.ValidReps}  invalid {r.InvalidReps}" + (_error.Length > 0 ? "\n<color=red>" + _error + "</color>" : ""), _s);
            if (GUI.Button(new Rect(Screen.width * 0.64f, y, Screen.width * 0.34f, fs * 3.5f), "Rot +90")) _rotOffset = (_rotOffset + 90) % 360;
        }

        /// <summary>Corner brackets showing where the player's whole body should fit before the challenge starts.</summary>
        private void DrawBodyGuide()
        {
            float x0 = Screen.width * 0.18f, x1 = Screen.width * 0.82f, y0 = Screen.height * 0.3f, y1 = Screen.height * 0.9f, L = Screen.width * 0.12f, w = Mathf.Max(6f, Screen.width * 0.008f);
            GUI.color = new Color(1f, 0.78f, 0.34f, 0.5f + 0.4f * Mathf.Sin(Time.time * 4f));
            void H(float x, float y, float len) => GUI.DrawTexture(new Rect(x, y, len, w), Texture2D.whiteTexture);
            void V(float x, float y, float len) => GUI.DrawTexture(new Rect(x, y, w, len), Texture2D.whiteTexture);
            H(x0, y0, L); V(x0, y0, L); H(x1 - L, y0, L); V(x1 - w, y0, L); H(x0, y1 - w, L); V(x0, y1 - L, L); H(x1 - L, y1 - w, L); V(x1 - w, y1 - L, L);
            GUI.color = Color.white;
        }

#if UNITY_EDITOR
        // ---- Editor-only demo mode (used to film sample videos without a person in front of a camera) ----
        public bool Demo { get; private set; } private GameObject _demoBack;
        /// <summary>Feeds a synthetic front-view person (drop01: 0 standing, ~0.85 deep squat) through the same detector, HUD and
        /// encounter logic as a real camera pose. Editor only.</summary>
        public void DemoPose(float drop01, bool body)
        {
            if (_phase != Phase.Front) return; Demo = true; if (_video) _video.enabled = false;
            if (!_demoBack) BuildDemoBackdrop();
            var f = _pose; f.HasPose = body; f.Aspect = 0.75f; f.Timestamp = Now; if (!body) return;
            float thigh = 0.2f, kneeY = 0.68f, hipY = kneeY - thigh * (1f - drop01), shY = hipY - 0.2f, noseY = shY - 0.1f; float lean = drop01 * 0.03f;
            void Set(int i, float x, float y) { f.Points[i] = new Vector3(x, y, 0); f.Visibility[i] = 0.95f; }
            Set(Lm.Nose, 0.5f, noseY + lean); Set(Lm.LShoulder, 0.4f, shY + lean); Set(Lm.RShoulder, 0.6f, shY + lean);
            Set(Lm.LElbow, 0.42f, shY + 0.13f + lean); Set(Lm.RElbow, 0.58f, shY + 0.13f + lean); Set(Lm.LWrist, 0.46f, shY + 0.13f + lean - drop01 * 0.03f); Set(Lm.RWrist, 0.54f, shY + 0.13f + lean - drop01 * 0.03f);
            Set(Lm.LHip, 0.44f, hipY); Set(Lm.RHip, 0.56f, hipY);
            float spread = drop01 * 0.05f; Set(Lm.LKnee, 0.43f - spread, kneeY); Set(Lm.RKnee, 0.57f + spread, kneeY);
            Set(Lm.LAnkle, 0.43f - spread * 0.4f, 0.93f); Set(Lm.RAnkle, 0.57f + spread * 0.4f, 0.93f);
            if (_running) { _detector.ProcessPose(f); TickEncounter(); }
        }
        private void BuildDemoBackdrop()
        {
            var c = new GameObject("DemoRoom", typeof(Canvas)).GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 0; _demoBack = c.gameObject;
            var tex = new Texture2D(2, 128, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 128; y++) { float v = y / 127f; Color col = v < 0.24f ? Color.Lerp(new Color(0.22f, 0.2f, 0.26f), new Color(0.3f, 0.27f, 0.33f), v / 0.24f) : Color.Lerp(new Color(0.16f, 0.2f, 0.32f), new Color(0.1f, 0.12f, 0.24f), (v - 0.24f) / 0.76f); tex.SetPixel(0, y, col); tex.SetPixel(1, y, col); }
            tex.Apply(); var img = new GameObject("Room", typeof(RectTransform), typeof(UnityEngine.UI.RawImage)).GetComponent<UnityEngine.UI.RawImage>(); img.transform.SetParent(c.transform, false); img.texture = tex; img.raycastTarget = false; UiKit.Stretch(img.rectTransform);
        }
        /// <summary>Studio-style AR background for filming: no simulated room, just a soft arena floor under the creature.</summary>
        public void DemoReveal()
        {
            Demo = true; if (!FindObjectOfType<AudioListener>() && Camera.main) Camera.main.gameObject.AddComponent<AudioListener>();
            if (!cameraManager) return; var bg = cameraManager.GetComponent<ARCameraBackground>(); if (bg) bg.enabled = false;
            var cam = cameraManager.GetComponent<Camera>(); if (cam) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.07f, 0.12f, 0.2f); }
            var active = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
            {
                var sc = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i); if (sc == active) continue;
                foreach (var root in sc.GetRootGameObjects()) { Debug.Log($"[Demo] hide {sc.name}/{root.name}"); foreach (var r in root.GetComponentsInChildren<Renderer>(true)) r.enabled = false; }
            }
            foreach (var r in FindObjectsOfType<MeshRenderer>()) { var n = r.transform.root.name; if (n.Contains("Sim") || n.Contains("Environment")) r.enabled = false; }
        }
#else
        public bool Demo => false;
#endif

        private static readonly int[,] Bones = { { 11, 12 }, { 11, 13 }, { 13, 15 }, { 12, 14 }, { 14, 16 }, { 11, 23 }, { 12, 24 }, { 23, 24 }, { 23, 25 }, { 25, 27 }, { 24, 26 }, { 26, 28 } };
        private void DrawSkeleton()
        {
            if (!_pose.HasPose || (_frames == null && !Demo)) return;
            float imgA = _pose.Aspect, scrA = (float)Screen.width / Screen.height, sx, sy, ox, oy;
            if (imgA > scrA) { sy = Screen.height; sx = sy * imgA; ox = (Screen.width - sx) / 2f; oy = 0; }   // aspect-fill, like the camera background
            else { sx = Screen.width; sy = sx / imgA; ox = 0; oy = (Screen.height - sy) / 2f; }
            bool mir = _frames != null && !Demo && _frames.Mirrored; Vector2 Map(int i) => new Vector2(ox + (mir ? 1f - _pose.Points[i].x : _pose.Points[i].x) * sx, oy + _pose.Points[i].y * sy);
            float w = Mathf.Max(4f, Screen.width * 0.006f);
            GUI.color = new Color(0.18f, 0.9f, 0.77f, 0.9f);
            for (int b = 0; b < Bones.GetLength(0); b++)
            {
                int a = Bones[b, 0], c = Bones[b, 1];
                if (_pose.Vis(a) < 0.5f || _pose.Vis(c) < 0.5f) continue;
                Vector2 pa = Map(a), pc = Map(c); var d = pc - pa; float len = d.magnitude; if (len < 1) continue;
                var m = GUI.matrix; GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, pa);
                GUI.DrawTexture(new Rect(pa.x, pa.y - w / 2f, len, w), Texture2D.whiteTexture); GUI.matrix = m;
            }
            GUI.color = Color.white;
            for (int i = 11; i <= 28; i++)
            {
                if (i > 16 && i < 23 || _pose.Vis(i) < 0.5f) continue;
                var p = Map(i); GUI.DrawTexture(new Rect(p.x - w * 1.4f, p.y - w * 1.4f, w * 2.8f, w * 2.8f), Texture2D.whiteTexture);
            }
        }
    }
}

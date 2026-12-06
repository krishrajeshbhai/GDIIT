using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FitBeasts.Core
{
    public static class SceneIds
    {
        public const string Bootstrap = "00_Bootstrap", MainMenu = "01_MainMenu", Profile = "02_PlayerProfile", WorldMap = "03_WorldMap", AREncounter = "04_AREncounter", Battle = "08_Battle", Missions = "09_Missions", Analytics = "10_Analytics",
            Collection = "06_CreatureCollection", Achievements = "11_Achievements", Settings = "14_Settings";
        public static readonly string[] All = { Bootstrap, MainMenu, Profile, WorldMap, AREncounter, Collection, Battle, Missions, Analytics, Achievements, Settings };
    }

    /// <summary>Single persistent service root (created before the first scene, so any scene can be played directly). Owns save/progression and scene routing.</summary>
    public sealed class GameServices : MonoBehaviour
    {
        public static GameServices Instance { get; private set; }
        public ProgressionService Prog { get; private set; }
        public string CurrentScene { get; private set; }
        /// <summary>Set by the map before loading the AR scene: which FitBeast lives at the chosen discovery point.</summary>
        public CreatureDef PendingCreature; public string PendingPointId; public FitBeasts.World.DiscoveryPoint PendingPoint;
        /// <summary>Set by Collection/Home "Train": which owned FitBeast the AR scene trains with.</summary>
        public string PendingTrainInstance;
        /// <summary>Points the player chose "not now" for: no automatic AR prompt for a couple of minutes.</summary>
        public readonly System.Collections.Generic.Dictionary<string, float> SnoozedPoints = new System.Collections.Generic.Dictionary<string, float>();
        public static string DiagnosticsPath => System.IO.Path.Combine(Application.persistentDataPath, "diagnostics.log");
        private CanvasGroup _fade; private bool _busy;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            if (Instance != null) return;
            var go = new GameObject("GameServices"); DontDestroyOnLoad(go); go.AddComponent<GameServices>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            Prog = new ProgressionService(new SaveStore(System.IO.Path.Combine(Application.persistentDataPath, "save.json")));
            BuildFade();
            gameObject.AddComponent<FitBeasts.World.GeoTracker>();
            Application.logMessageReceived += OnLog;
            FitBeasts.UI.UiKit.ReducedMotion = Prog.Data.settings.reducedMotion;
            Prog.LeveledUp += lv => _pendingLevel = Mathf.Max(_pendingLevel, lv);
        }
        private int _pendingLevel;
        /// <summary>Level-ups are celebrated as soon as no other reward screen or scene change is in the way.</summary>
        private void Update()
        {
            if (_pendingLevel <= 0 || _busy || FitBeasts.UI.Celebrate.Open) return;
            int lv = _pendingLevel; _pendingLevel = 0;
            FitBeasts.UI.Celebrate.Show("LEVEL UP!", $"Trainer level {lv}", FitBeasts.UI.UiKit.Gold, null, 1, 0, false,
                $"+{ProgressionService.LevelUpVitalis} Vitalis\nYour partners hit harder in battle, and tougher wild FitBeasts are out there now.", "LET'S GO!");
        }

        private void Start() => FitBeasts.UI.Feedback.RefreshMusic();
        private void OnApplicationPause(bool paused) { if (paused) Prog.FlushDistance(); }
        private void OnApplicationQuit() => Prog.FlushDistance();

        /// <summary>Local crash/error log (no network). Users can export it from Settings to report a problem.</summary>
        private static void OnLog(string msg, string stack, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
            try
            {
                var p = DiagnosticsPath; var fi = new System.IO.FileInfo(p);
                if (fi.Exists && fi.Length > 256 * 1024) { System.IO.File.Delete(p + ".old"); System.IO.File.Move(p, p + ".old"); }
                System.IO.File.AppendAllText(p, $"[{System.DateTime.UtcNow:O}] {type} v{Application.version} {SystemInfo.deviceModel} Android:{SystemInfo.operatingSystem}\n{msg}\n{stack}\n");
            }
            catch { }
        }

        private void BuildFade()
        {
            var c = new GameObject("FadeCanvas").AddComponent<Canvas>(); c.transform.SetParent(transform);
            c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 999;
            _fade = c.gameObject.AddComponent<CanvasGroup>(); _fade.alpha = 0; _fade.blocksRaycasts = false;
            var img = new GameObject("Black").AddComponent<Image>(); img.transform.SetParent(c.transform, false); img.color = new Color(0.04f, 0.06f, 0.15f, 1);
            var rt = img.rectTransform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        /// <summary>Async scene change with fade. Ignores duplicate/conflicting requests and unknown scenes.</summary>
        public bool Go(string sceneId)
        {
            if (_busy) return false;
            if (SceneUtility.GetBuildIndexByScenePath("Assets/_Project/Scenes/" + sceneId + ".unity") < 0) { Debug.LogError("[FitBeasts] Scene not in build: " + sceneId); return false; }
            StartCoroutine(Load(sceneId)); return true;
        }

        private IEnumerator Load(string id)
        {
            _busy = true; _fade.blocksRaycasts = true;
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / 0.2f) { _fade.alpha = t; yield return null; }
            _fade.alpha = 1;
            var op = SceneManager.LoadSceneAsync(id);
            while (op != null && !op.isDone) yield return null;
            CurrentScene = id;
            for (float t = 1; t > 0; t -= Time.unscaledDeltaTime / 0.25f) { _fade.alpha = t; yield return null; }
            _fade.alpha = 0; _fade.blocksRaycasts = false; _busy = false;
        }
    }
}

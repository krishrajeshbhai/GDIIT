using FitBeasts.Exercises;

namespace FitBeasts.Core
{
    public enum Element { Fire, Water, Nature, Electric, Earth }
    public enum Rarity { Common, Uncommon, Rare, Epic, Legendary }

    /// <summary>Data-driven creature + signature challenge. Moves to ScriptableObjects in Milestone 5.</summary>
    [System.Serializable]
    public class CreatureDef
    {
        public string Id, DisplayName, Intro; public Element Element; public Rarity Rarity;
        public ExerciseType Exercise; public int TargetReps; public float TimeLimitSeconds;
        public int RewardXp, RewardVitalis; public string[] StageNames;
        public string NameAt(int stage) => StageNames != null && stage >= 1 && stage <= StageNames.Length ? StageNames[stage - 1] : DisplayName;
    }

    public static class ContentDb
    {
        static CreatureDef C(string id, string name, Element e, Rarity r, ExerciseType x, int reps, float t, int xp, int vit, string intro, params string[] stages) =>
            new CreatureDef { Id = id, DisplayName = name, Element = e, Rarity = r, Exercise = x, TargetReps = reps, TimeLimitSeconds = t, RewardXp = xp, RewardVitalis = vit, Intro = intro, StageNames = stages };

        public static readonly CreatureDef Pyro = C("pyro", "Pyro", Element.Fire, Rarity.Common, ExerciseType.Squat, 10, 90f, 50, 10, "A spark of Vitalis wanders here. Prove your strength to bond with Pyro!", "Pyro", "Pyrix", "Pyrodrake");
        public static readonly CreatureDef Aquor = C("aquor", "Aquor", Element.Water, Rarity.Common, ExerciseType.JumpingJack, 20, 60f, 50, 10, "Aquor ripples with energy. Jump to match its tide!", "Aquor", "Aquorin", "Aquorath");
        public static readonly CreatureDef Leafling = C("leafling", "Leafling", Element.Nature, Rarity.Uncommon, ExerciseType.Lunge, 10, 90f, 70, 15, "Leafling is shy. Steady lunges will earn its trust.", "Leafling", "Leafwyn", "Leafaroth");
        public static readonly CreatureDef Voltix = C("voltix", "Voltix", Element.Electric, Rarity.Uncommon, ExerciseType.HighKnees, 24, 45f, 70, 15, "Voltix crackles with speed. Keep your knees high!", "Voltix", "Voltrix", "Voltarion");
        public static readonly CreatureDef Terron = C("terron", "Terron", Element.Earth, Rarity.Rare, ExerciseType.PushUp, 8, 90f, 100, 25, "Terron respects raw strength. Show it with push-ups.", "Terron", "Terrox", "Terraknight");

        public static readonly CreatureDef[] All = { Pyro, Aquor, Leafling, Voltix, Terron };
        public static CreatureDef Get(string id) { foreach (var d in All) if (d.Id == id) return d; return Pyro; }
        public static string Pretty(ExerciseType t) => t == ExerciseType.JumpingJack ? "Jumping Jacks" : t == ExerciseType.HighKnees ? "High Knees" : t == ExerciseType.PushUp ? "Push-ups" : t == ExerciseType.Lunge ? "Lunges" : "Squats";
        public static string HowTo(ExerciseType t) => t switch
        {
            ExerciseType.JumpingJack => "How: jump feet apart while raising your arms overhead, then back together.",
            ExerciseType.Lunge => "How: facing the phone, step forward and drop your back knee towards the floor, push back up, alternate legs.",
            ExerciseType.HighKnees => "How: run on the spot facing the phone, driving each knee up towards hip height.",
            ExerciseType.PushUp => "How: phone on the floor in front of your head, facing you. Lower your chest towards the floor, then push up.",
            _ => "How: feet shoulder-width apart, sit back until thighs are level, then stand tall.",
        };
        public static string ShortName(ExerciseType t) => t == ExerciseType.JumpingJack ? "Jacks" : t == ExerciseType.HighKnees ? "Knees" : t == ExerciseType.PushUp ? "Push-ups" : t == ExerciseType.Lunge ? "Lunges" : "Squats";
        public static int IndexOf(CreatureDef d) => System.Array.IndexOf(All, d);
        public static CreatureDef ForExercise(ExerciseType t) { foreach (var d in All) if (d.Exercise == t) return d; return Pyro; }
    }
}

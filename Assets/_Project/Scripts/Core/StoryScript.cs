using System.Collections.Generic;

namespace FitBeasts.Core
{
    public struct StoryLine { public string Speaker, Text, Shot; public StoryLine(string s, string t, string shot = null) { Speaker = s; Text = t; Shot = shot; } }

    /// <summary>All narrative text. Narrator lines play full-screen; Nova lines play in the dialogue box with her portrait.</summary>
    public static class StoryScript
    {
        public const string Narrator = "", Nova = "Professor Nova";
        static StoryLine N(string t, string shot = "world") => new StoryLine(Narrator, t, shot);
        static StoryLine P(string t, string shot = "nova") => new StoryLine(Nova, t, shot);

        public static readonly List<StoryLine> Prologue = new List<StoryLine>
        {
            N("Long ago, the world of Aetheria thrived on Vitalis: the energy every living thing creates when it moves."),
            N("Wild FitBeasts drank in that energy, and grew strong beside the people who trained with them."),
            N("But people stopped moving. Vitalis faded. And out of that silence, the Corruption began to spread...", "corruption"),
            P("Oh! You can see them too? Wonderful. I'm Professor Nova. I study FitBeasts and the Vitalis that binds them to us."),
            P("Your phone's camera can read your movement, right here on the device. Nothing is recorded. Every real rep sends Vitalis to the FitBeast in front of you."),
            P("Ready to bring Aetheria back to life? Let's find your first partner."),
        };

        public static readonly List<StoryLine>[] Intro =
        {
            new List<StoryLine> { P("My sensors picked up a wild Pyro nearby. It's skittish, but it loves energy.", "creature:pyro"), P("Clear a safe space, prop your phone up about two metres away, and complete its squat challenge. Ten clean reps!") },
            new List<StoryLine> { P("That grey signal I mentioned... it's the Corruption. It drains Vitalis and turns FitBeasts aggressive.", "corruption"), P("We can't bond with a corrupted beast, but your partner can purify it in battle. Choose wisely: elements matter!") },
            new List<StoryLine> { P("The Solar Desert's guardian, Terron, is as solid as the rock it sleeps under.", "creature:terron"), P("It only respects real upper-body strength. Push-ups, trainer! Bond with Terron and the desert may share its secret.") },
            new List<StoryLine> { P("A signal from the Frozen Peaks! It's an ancient evolution beacon.", "world"), P("FitBeasts evolve when trainer and beast grow together. Earn Vitalis, level up, and help one of your partners evolve.") },
            new List<StoryLine> { P("The Burning Core under the Volcanic Zone is overheating with corrupted energy.", "corruption"), P("Only a flood of pure Vitalis can cool it: two hundred validated reps. Rest between sets and keep your form clean!") },
            new List<StoryLine> { P("This is it. The Void swallows all Vitalis, and corrupted beasts guard its heart.", "corruption"), P("Purify five of them in battle. Every bond you've made will light the way. I believe in you, trainer.") },
        };

        public static readonly List<StoryLine>[] Outro =
        {
            new List<StoryLine> { P("Incredible! It bonded with you. Feel that warmth? That's Vitalis flowing between you.", "creature:pyro"), P("But something else is out there... my sensors are picking up a strange grey signal.", "corruption") },
            new List<StoryLine> { P("It's purified! Did you see the grey mist lift?", "world"), P("The Corruption has a source, and its trail leads toward the Solar Desert.") },
            new List<StoryLine> { P("Terron showed me ancient markings in the sand...", "creature:terron"), P("The Corruption began when a great Vitalis spring froze over, far to the north. The Frozen Peaks!") },
            new List<StoryLine> { P("The beacon is awake! Look at that light.", "world"), P("It's pointing to the Burning Core beneath the Volcanic Zone. The Corruption is feeding there.") },
            new List<StoryLine> { P("The Core is stable! Your energy did that.", "world"), P("The Corruption is retreating into The Void, where it was born. One last journey, trainer.", "corruption") },
            new List<StoryLine> { N("Light pours into The Void. One by one, the corrupted beasts open their eyes, clear and bright."), P("You did it. Aetheria is breathing again."), P("Keep moving, keep bonding. Wherever people move, FitBeasts will be there.", "world") },
        };

        public static readonly string[] CaptureCheers =
        {
            "Beautiful form! That bond is real.", "Did you feel that surge of Vitalis? Amazing!", "Your FitBeast is glowing. Keep training together!",
            "Great work. Remember to rest a minute before the next set.", "That's how Aetheria heals, one real rep at a time.",
        };
    }
}

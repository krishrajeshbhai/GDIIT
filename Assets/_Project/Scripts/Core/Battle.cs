using System;
using System.Collections.Generic;

namespace FitBeasts.Core
{
    /// <summary>Configurable elemental matchups. Attacker with advantage deals x1.5; into a resisting defender x0.67.</summary>
    public static class ElementChart
    {
        public const float Strong = 1.5f, Weak = 0.67f;
        public static readonly List<(Element attacker, Element defender)> Advantages = new List<(Element, Element)>
        {
            (Element.Fire, Element.Nature), (Element.Water, Element.Fire), (Element.Nature, Element.Water),
            (Element.Electric, Element.Water), (Element.Earth, Element.Electric),
        };
        public static bool Beats(Element a, Element d) => Advantages.Contains((a, d));
        public static float Multiplier(Element attacker, Element defender) => Beats(attacker, defender) ? Strong : Beats(defender, attacker) ? Weak : 1f;
    }

    public enum BattleAction { Attack, Special, Guard }
    public enum BattleOutcome { Ongoing, Victory, Defeat }

    [Serializable]
    public sealed class Fighter
    {
        public string Name, CreatureId; public Element Element; public int MaxHp, Hp, Atk, Def, Spd, Level;
        public int SpecialCooldown; public bool Guarding;
        public bool Alive => Hp > 0;

        /// <summary>Stats derive from species rarity, evolution stage and trainer level. No randomness.</summary>
        public static Fighter From(CreatureDef d, int stage, int level, string prefix = "", int bondReps = 0, int stars = 1, bool shiny = false)
        {
            int r = (int)d.Rarity, st = Math.Max(1, stage), lv = Math.Max(1, level);
            int baseHp = 60 + r * 8, baseAtk = 14 + r * 2, baseDef = 10 + r * 2, baseSpd = 10 + ((int)d.Element * 3 % 7);
            float m = 1f + (st - 1) * 0.25f + (lv - 1) * 0.05f + Math.Min(0.3f, bondReps * 0.003f) + (Math.Max(1, stars) - 1) * 0.06f + (shiny ? 0.05f : 0f);   // training, star power and shininess make partners stronger
            var f = new Fighter { Name = prefix + (shiny ? "Shiny " : "") + d.NameAt(st), CreatureId = d.Id, Element = d.Element, Level = lv,
                MaxHp = (int)(baseHp * m), Atk = (int)(baseAtk * m), Def = (int)(baseDef * m), Spd = (int)(baseSpd * m) };
            f.Hp = f.MaxHp; return f;
        }
    }

    /// <summary>Turn-based battle. Fully deterministic for a given state and choices (the AI uses a seeded generator).</summary>
    public sealed class BattleEngine
    {
        public const int SpecialCooldownTurns = 2, AttackPower = 40, SpecialPower = 70;
        public readonly string Id; public readonly Fighter Player, Enemy; public int Turn { get; private set; }
        public BattleOutcome Outcome { get; private set; } = BattleOutcome.Ongoing;
        public readonly List<string> Log = new List<string>();
        private uint _rng;

        public BattleEngine(string id, Fighter player, Fighter enemy)
        {
            Id = id; Player = player; Enemy = enemy;
            _rng = 2166136261u; foreach (char c in id) _rng = (_rng ^ c) * 16777619u; if (_rng == 0) _rng = 1;
        }

        private uint Next() { _rng ^= _rng << 13; _rng ^= _rng >> 17; _rng ^= _rng << 5; return _rng; }

        public static int Damage(Fighter a, Fighter d, BattleAction act)
        {
            if (act == BattleAction.Guard) return 0;
            float power = act == BattleAction.Special ? SpecialPower : AttackPower;
            float mult = act == BattleAction.Special ? ElementChart.Multiplier(a.Element, d.Element) : 1f;
            float dmg = power * a.Atk / Math.Max(1f, d.Def) * 0.22f * mult;
            if (d.Guarding) dmg *= 0.5f;
            return Math.Max(1, (int)Math.Round(dmg));
        }

        public bool CanUse(Fighter f, BattleAction a) => a != BattleAction.Special || f.SpecialCooldown == 0;

        public BattleAction EnemyChoice()
        {
            uint roll = Next() % 100;
            if (CanUse(Enemy, BattleAction.Special) && (ElementChart.Multiplier(Enemy.Element, Player.Element) >= 1f || roll < 40)) return BattleAction.Special;
            if (Enemy.Hp * 10 < Enemy.MaxHp * 3 && roll < 35) return BattleAction.Guard;
            return BattleAction.Attack;
        }

        /// <summary>Plays one full round: faster fighter acts first (player wins ties). Returns the outcome.</summary>
        public BattleOutcome PlayRound(BattleAction playerAction)
        {
            if (Outcome != BattleOutcome.Ongoing) return Outcome;
            if (!CanUse(Player, playerAction)) playerAction = BattleAction.Attack;
            var enemyAction = EnemyChoice(); Turn++;
            Player.Guarding = playerAction == BattleAction.Guard; Enemy.Guarding = enemyAction == BattleAction.Guard;
            bool playerFirst = Player.Spd >= Enemy.Spd;
            Act(playerFirst ? Player : Enemy, playerFirst ? Enemy : Player, playerFirst ? playerAction : enemyAction);
            if (Player.Alive && Enemy.Alive) Act(playerFirst ? Enemy : Player, playerFirst ? Player : Enemy, playerFirst ? enemyAction : playerAction);
            foreach (var f in new[] { Player, Enemy }) { if (f.SpecialCooldown > 0) f.SpecialCooldown--; f.Guarding = false; }
            if (playerAction == BattleAction.Special) Player.SpecialCooldown = SpecialCooldownTurns;
            if (enemyAction == BattleAction.Special) Enemy.SpecialCooldown = SpecialCooldownTurns;
            Outcome = !Enemy.Alive ? BattleOutcome.Victory : !Player.Alive ? BattleOutcome.Defeat : BattleOutcome.Ongoing;
            if (Outcome == BattleOutcome.Victory) Log.Add($"{Enemy.Name} is purified! You win.");
            if (Outcome == BattleOutcome.Defeat) Log.Add($"{Player.Name} needs rest. You lost this one.");
            return Outcome;
        }

        private void Act(Fighter a, Fighter d, BattleAction act)
        {
            if (act == BattleAction.Guard) { Log.Add($"{a.Name} guards."); return; }
            int dmg = Damage(a, d, act); d.Hp = Math.Max(0, d.Hp - dmg);
            float m = act == BattleAction.Special ? ElementChart.Multiplier(a.Element, d.Element) : 1f;
            Log.Add($"{a.Name} {(act == BattleAction.Special ? "unleashes a " + a.Element + " special" : "attacks")}: {dmg} damage" + (m > 1 ? " - super effective!" : m < 1 ? " - not very effective." : "."));
        }

        /// <summary>Corrupted wild opponent scaled to the trainer: deterministic per battle id.</summary>
        public static Fighter Opponent(string battleId, int trainerLevel)
        {
            uint h = 2166136261u; foreach (char c in battleId) h = (h ^ c) * 16777619u;
            var d = ContentDb.All[h % (uint)ContentDb.All.Length];
            int stage = trainerLevel >= 5 ? 2 : 1;
            var f = Fighter.From(d, stage, Math.Max(1, trainerLevel), "Corrupted ");
            f.MaxHp = f.Hp = (int)(f.MaxHp * 1.3f);   // corruption makes wild beasts tougher: fights last ~4-6 turns
            return f;
        }
    }
}

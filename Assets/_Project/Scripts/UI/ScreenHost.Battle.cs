using System;
using System.Linq;
using FitBeasts.Core;
using UnityEngine;
using UnityEngine.UI;
using static FitBeasts.UI.UiKit;

namespace FitBeasts.UI
{
    /// <summary>Milestone 7: turn-based battle against a corrupted wild FitBeast.</summary>
    public sealed partial class ScreenHost
    {
        private BattleEngine _battle; private Text _bLog, _pHp, _eHp, _hint; private RectTransform _pFill, _eFill, _pCard, _eCard; private int _lastPHp, _lastEHp; private Button _bAtk, _bSpec, _bGuard; private bool _bDone;

        private void Battle()
        {
            if (P.CreatureCount == 0)
            {
                Empty("You need a FitBeast partner to battle.\nBond with one in an encounter first!");
                Btn(_content, "Find a FitBeast", Ember, () => S.Go(SceneIds.AREncounter), 140, 44, Hex("1A0B05")); return;
            }
            Size(Label(_content, "A corrupted FitBeast blocks the path. Choose your partner:", 34, Dim).gameObject, 100);
            foreach (var o in P.Data.creatures.GroupBy(c => c.creatureId).Select(g => g.OrderByDescending(x => x.stage).ThenByDescending(x => x.bondReps).First()))
            {
                var def = ContentDb.Get(o.creatureId); var f = Fighter.From(def, o.stage, P.Level, "", o.bondReps, o.stars, o.shiny); var cap = o;
                var card = CardPanel(_content, 230); var h = Horizontal(card.transform, 24); Size(h.gameObject, 180);
                h.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
                Size(ModelPreview.Create(h, def, o.stage, 256, Card).gameObject, 180, 180); card.AddComponent<PressFx>();
                Size(Label(h, $"{def.NameAt(o.stage)}  (stage {o.stage})\n{def.Element}   HP {f.MaxHp}  ATK {f.Atk}  DEF {f.Def}  SPD {f.Spd}", 32, TextCol).gameObject).flexibleWidth = 1;
                var bt = card.AddComponent<Button>(); bt.targetGraphic = card.GetComponent<Image>(); bt.onClick.AddListener(() => StartBattle(cap));
            }
            Size(Label(_content, "Matchups: Water > Fire > Nature > Water.  Electric > Water.  Earth > Electric.", 28, Dim).gameObject, 90);
        }

        private void StartBattle(OwnedCreature o)
        {
            foreach (Transform t in _content) Destroy(t.gameObject);
            string id = Guid.NewGuid().ToString("N"); var def = ContentDb.Get(o.creatureId);
            _battle = new BattleEngine(id, Fighter.From(def, o.stage, P.Level, "", o.bondReps, o.stars, o.shiny), BattleEngine.Opponent(id, P.Level)); _bDone = false; _bStage = o.stage;
            _eCard = FighterCard(_battle.Enemy, out _eHp, out _eFill, Hex("3A1530"), 1);
            _hint = Label(_content, "", 32, Gold, TextAnchor.MiddleCenter, true); Size(_hint.gameObject, 60);
            _pCard = FighterCard(_battle.Player, out _pHp, out _pFill, Card, _bStage);
            var row = Horizontal(_content, 16); Size(row.gameObject, 150);
            _bAtk = Btn(row, "Attack", Ember, () => Play(BattleAction.Attack), 150, 40, Hex("1A0B05"));
            _bSpec = Btn(row, "Special", Hex("7C5CFF"), () => Play(BattleAction.Special), 150, 40, TextCol);
            _bGuard = Btn(row, "Guard", new Color(1, 1, 1, .16f), () => Play(BattleAction.Guard), 150, 40, TextCol);
            var lc = CardPanel(_content, 330, Hex("0F1433")); _bLog = Label(lc.transform, "", 30, Dim, TextAnchor.UpperLeft); Size(_bLog.gameObject, 270);
            float m = ElementChart.Multiplier(_battle.Player.Element, _battle.Enemy.Element);
            _battle.Log.Add($"A {_battle.Enemy.Name} appears! Your special is " + (m > 1 ? "super effective here." : m < 1 ? "weak here, so lean on attacks." : "neutral here."));
            RefreshBattle();
        }

        private int _bStage = 1;
        private RectTransform FighterCard(Fighter f, out Text hp, out RectTransform fill, Color bg, int stage)
        {
            var c = CardPanel(_content, 300, bg); var h = Horizontal(c.transform, 24); Size(h.gameObject, 240); h.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            Size(ModelPreview.Create(h, ContentDb.Get(f.CreatureId), stage, 320, bg).gameObject, 240, 240);
            var v = Vertical(h, 8); Size(v.gameObject).flexibleWidth = 1;
            Size(Label(v, f.Name, 40, TextCol, TextAnchor.MiddleLeft, true).gameObject, 56);
            Size(Label(v, $"{f.Element}  Lv {f.Level}   ATK {f.Atk}  DEF {f.Def}  SPD {f.Spd}", 28, Dim).gameObject, 40);
            var back = Img(v, "HpBack", new Color(1, 1, 1, .12f)); Size(back.gameObject, 26);
            var fi = Img(back.transform, "Hp", Vitalis); fill = fi.rectTransform; fill.anchorMin = Vector2.zero; fill.anchorMax = Vector2.one; fill.offsetMin = fill.offsetMax = Vector2.zero;
            hp = Label(v, "", 28, TextCol); Size(hp.gameObject, 36);
            return c.GetComponent<RectTransform>();
        }

        private void Play(BattleAction a)
        {
            if (_battle == null || _bDone) return;
            _lastPHp = _battle.Player.Hp; _lastEHp = _battle.Enemy.Hp;
            var outcome = _battle.PlayRound(a); RefreshBattle();
            if (_battle.Enemy.Hp < _lastEHp) { StartCoroutine(Tween.Shake(_eCard)); Feedback.Hit(); }
            if (_battle.Player.Hp < _lastPHp) StartCoroutine(Tween.Shake(_pCard, 10f));
            if (outcome == BattleOutcome.Ongoing) return;
            _bDone = true; bool won = outcome == BattleOutcome.Victory; if (won) Feedback.Success(); else Feedback.Fail();
            bool paid = P.CompleteBattle(new BattleRecord { id = _battle.Id, myCreatureId = _battle.Player.CreatureId, opponentId = _battle.Enemy.CreatureId, won = won, turns = _battle.Turn, unix = DateTimeOffset.UtcNow.ToUnixTimeSeconds() });
            Dialog(_canvas.transform, won ? "Victory!" : "Defeat",
                won ? $"{_battle.Enemy.Name} is purified!" + (paid ? $"\n+{ProgressionService.BattleWinXp} XP   +{ProgressionService.BattleWinVitalis} Vitalis" : "")
                    : "Your partner needs rest. Train with real reps to level up, then try again.",
                "Battle again", () => S.Go(SceneIds.Battle), "Close");
        }

        private void RefreshBattle()
        {
            var p = _battle.Player; var e = _battle.Enemy;
            _pHp.text = $"HP {p.Hp} / {p.MaxHp}"; _eHp.text = $"HP {e.Hp} / {e.MaxHp}";
            SetFill(_pFill, p); SetFill(_eFill, e);
            bool live = !_bDone && _battle.Outcome == BattleOutcome.Ongoing;
            _bAtk.interactable = live; _bGuard.interactable = live; _bSpec.interactable = live && _battle.CanUse(p, BattleAction.Special);
            _bSpec.GetComponentInChildren<Text>().text = p.SpecialCooldown > 0 ? $"Special ({p.SpecialCooldown})" : "Special";
            _hint.text = $"Turn {_battle.Turn}   {p.Element} vs {e.Element}";
            _bLog.text = string.Join("\n", _battle.Log.Skip(Math.Max(0, _battle.Log.Count - 6)));
        }

        private static void SetFill(RectTransform r, Fighter f)
        {
            float v = Mathf.Clamp01(f.Hp / (float)f.MaxHp); r.anchorMax = new Vector2(Mathf.Max(0.001f, v), 1);
            r.GetComponent<Image>().color = v > 0.5f ? Vitalis : v > 0.25f ? Gold : Danger;
        }
    }
}

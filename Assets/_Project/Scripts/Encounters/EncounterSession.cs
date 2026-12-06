using System;
using FitBeasts.Core;
using FitBeasts.Exercises;

namespace FitBeasts.Encounters
{
    public enum EncounterPhase { Idle, Active, Success, TimedOut }

    /// <summary>One encounter's lifecycle. Time is injected so it is testable; result comes only from the exercise detector.</summary>
    public sealed class EncounterSession
    {
        public CreatureDef Def { get; }
        public string Id { get; } = Guid.NewGuid().ToString("N");
        public EncounterPhase Phase { get; private set; } = EncounterPhase.Idle;
        public int Attempts { get; private set; }
        private readonly double _createdAt; private double _attemptStart, _endAt; private ExerciseResult _last;
        private readonly long _startUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        public EncounterSession(CreatureDef def, double now) { Def = def; _createdAt = now; }
        public float TimeLeft(double now) => Phase == EncounterPhase.Active ? Math.Max(0f, Def.TimeLimitSeconds - (float)(now - _attemptStart)) : 0f;

        public void StartAttempt(double now) { Attempts++; _attemptStart = now; Phase = EncounterPhase.Active; }

        public EncounterPhase Tick(double now, ExerciseResult r)
        {
            if (Phase != EncounterPhase.Active) return Phase;
            _last = r;
            if (r.ValidReps >= Def.TargetReps) { _endAt = now; Phase = EncounterPhase.Success; }
            else if (now - _attemptStart >= Def.TimeLimitSeconds) { _endAt = now; Phase = EncounterPhase.TimedOut; }
            return Phase;
        }

        public void Abandon(double now) { if (Phase == EncounterPhase.Active) { _endAt = now; Phase = EncounterPhase.Idle; } }

        public EncounterRecord BuildRecord() => new EncounterRecord
        {
            id = Id, creatureId = Def.Id, exercise = Def.Exercise.ToString(), targetReps = Def.TargetReps,
            validReps = _last.ValidReps, invalidReps = _last.InvalidReps, attempts = Attempts,
            durationSec = (float)(_endAt - _attemptStart),
            status = Phase == EncounterPhase.Success ? EncounterStatus.Success : Phase == EncounterPhase.TimedOut ? EncounterStatus.TimedOut : EncounterStatus.Abandoned,
            startUnix = _startUnix, endUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
        };
    }
}

using System;
using System.Collections.Generic;

namespace Meowzooka
{
    public interface IBeatClock { double Now { get; } }
    public enum Phase { Prepare, Draw, Execute, Resolve, End }
    public enum Outcome { Playing, Victory, Defeat, Draw, Timeout }

    public readonly struct CardCommand
    {
        public readonly CardDefinition Card;
        public readonly int Index;
        public readonly double DrawTime, FireTime;

        public CardCommand(TurnPlan plan, int index)
        {
            Index = index;
            Card = plan.Cards[index];
            DrawTime = plan.Start + plan.Beat * index / plan.Cards.Count;
            FireTime = DrawTime + plan.Beat;
        }
    }

    public sealed class TurnPlan
    {
        public readonly Combatant Actor;
        public readonly IReadOnlyList<CardDefinition> Cards;
        public readonly double Start, Beat;
        public double End => Start + 2 * Beat;

        public TurnPlan(Combatant actor, double start, double beat)
        {
            Actor = actor;
            Start = start;
            Beat = beat;
            Cards = actor.Deck.Load(actor.Stats.Capacity);
        }
    }

    public sealed class BattleController
    {
        readonly IBeatClock clock;
        readonly IRandomSource random;
        readonly int limit;
        readonly double baseBeat;
        double speed = 1;
        TurnPlan pending;
        int slot;

        public readonly Combatant Player, Enemy;
        public int Round => Player.Turn;
        public TurnPlan Current { get; private set; }
        public Phase Phase { get; private set; }
        public Outcome Result { get; private set; }
        public event Action<TurnPlan> Planned;
        public event Action<CardCommand, Phase> SlotPlayed;
        public event Action<Outcome> Ended;

        public BattleController(Fighter player, Fighter enemy, IBeatClock clock,
            IRandomSource random, int bpm = 60, int limit = 30)
        {
            if (bpm <= 0 || limit <= 0) throw new ArgumentOutOfRangeException();
            this.clock = clock;
            this.random = random;
            this.limit = limit;
            baseBeat = 60d / bpm;
            Player = new Combatant(player, random);
            Enemy = new Combatant(enemy, random);
        }

        public void RequestSpeed(double value)
        {
            if (!(value > 0 && value <= 3)) throw new ArgumentOutOfRangeException(nameof(value));
            speed = value;
        }

        public void Start(double lead = 0.2)
        {
            if (pending != null || Current != null) throw new InvalidOperationException();
            Queue(Player, clock.Now + lead, baseBeat / speed);
        }

        void Queue(Combatant actor, double start, double beat)
        {
            pending = new TurnPlan(actor, start, beat);
            Planned?.Invoke(pending);
        }

        Outcome Evaluate()
        {
            if (Enemy.Health == 0) return Player.Health == 0 ? Outcome.Draw : Outcome.Victory;
            if (Player.Health == 0) return Outcome.Defeat;
            if (Current.Actor == Enemy && Round >= limit) return Outcome.Timeout;
            return Outcome.Playing;
        }

        // A late frame may cross several slots or even a turn boundary.
        public void Tick()
        {
            double now = clock.Now;
            while (Result == Outcome.Playing)
            {
                if (Phase == Phase.Prepare)
                {
                    if (pending == null || now < pending.Start) return;
                    Current = pending;
                    pending = null;
                    Current.Actor.BeginTurn();
                    slot = 0;
                    Phase = Phase.Draw;
                }

                var actor = Current.Actor;
                var target = actor == Player ? Enemy : Player;
                while (slot < Current.Cards.Count)
                {
                    var command = new CardCommand(Current, slot);
                    if (Phase == Phase.Draw && now < command.DrawTime) return;
                    if (Phase == Phase.Execute)
                    {
                        if (now < command.FireTime) return;
                        actor.Fire(command.Card, target, random);
                    }
                    slot++;
                    SlotPlayed?.Invoke(command, Phase);
                }
                if (Phase == Phase.Draw)
                {
                    if (now < Current.Start + Current.Beat) return;
                    Phase = Phase.Execute;
                    slot = 0;
                    continue;
                }

                // Reserve the next downbeat after the last shot. Commit only at End.
                if (pending == null && Evaluate() == Outcome.Playing)
                    Queue(target, Current.End, target == Player ? baseBeat / speed : Current.Beat);
                if (now < Current.End) return;
                Phase = Phase.Resolve;
                actor.Deck.Discard(Current.Cards);
                Result = Evaluate();
                if (Result != Outcome.Playing)
                {
                    Phase = Phase.End;
                    Ended?.Invoke(Result);
                    return;
                }
                Phase = Phase.Prepare;
            }
        }
    }

    public sealed class BattleFactory
    {
        readonly IBeatClock clock;
        readonly IRandomSource random;

        public BattleFactory(IBeatClock clock, int seed)
        {
            this.clock = clock;
            random = new SeededRandom(seed);
        }

        public BattleController Create(Fighter player, Fighter enemy, int bpm, int limit)
            => new BattleController(player, enemy, clock, random, bpm, limit);
    }
}

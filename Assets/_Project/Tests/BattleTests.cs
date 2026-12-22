using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Meowzooka.Tests
{
    public sealed class BattleTests
    {
        sealed class Clock : IBeatClock { public double Now { get; set; } }
        sealed class Ordered : IRandomSource { public int Next(int max) => max - 1; }
        static readonly Ordered Random = new Ordered();
        static readonly CardDefinition Shot = new CardDefinition(1, CardTag.Projectile, 0, 0, 0, new Damage());
        static readonly CardDefinition Blank = new CardDefinition(2, CardTag.Blank);
        static readonly Fighter Basic = new Fighter(Enumerable.Repeat(Shot, 20));

        [Test]
        public void TagOrderAndSoundKeyAreIndependent()
        {
            var card = new CardDefinition(3, CardTag.None, 1, 0, 0, new Buff(100));
            Assert.AreEqual(CardType.Buff, card.Type);
            Assert.AreEqual(2002, card.SoundKey(2));
            var special = new CardDefinition(4, CardTag.Projectile, 1, 0, 101, new Damage());
            Assert.AreEqual(CardType.Extra, special.Type);
            Assert.AreEqual(2101, special.SoundKey(2));
        }

        [Test]
        public void ReloadKeepsLastCardAndExcludesMagazine()
        {
            var deck = new Deck(Enumerable.Repeat(Shot, 19).Append(Blank), Random);
            deck.Discard(deck.Load(19));
            var cards = deck.Load(3);
            Assert.AreSame(Blank, cards[0]);
            Assert.AreEqual(17, deck.Remaining);
            Assert.AreEqual(0, deck.DiscardCount);
            Assert.AreEqual(3, cards.Count);
        }

        [Test]
        public void ExtraDrawChainsAcrossShuffleAndStopsAtTwo()
        {
            var extra = new CardDefinition(3, CardTag.Projectile, 1, 0, 0, new Damage());
            var deck = new Deck(Enumerable.Repeat(extra, 20), Random);
            deck.Discard(deck.Load(17));
            Assert.AreEqual(5, deck.Load(3).Count);
            Assert.AreEqual(15, deck.Remaining);
            Assert.AreEqual(0, new Deck(new CardDefinition[0], Random).Load(3).Count);
        }

        [Test]
        public void BuffAndShieldExpireOnOwnerTurns()
        {
            var p = new Combatant(Basic, Random);
            var e = new Combatant(Basic, Random);
            var buff = new CardDefinition(3, CardTag.None, 0, 0, 0, new Buff(100, 5, 2), new AddShield(4));
            p.BeginTurn();
            p.Fire(buff, e, Random);
            p.Fire(Blank, e, Random);
            e.BeginTurn();
            Assert.AreEqual(4, p.Shield);
            p.BeginTurn();
            Assert.AreEqual(0, p.Shield);
            Assert.AreEqual(15, p.Attack);
            p.Fire(new CardDefinition(4, CardTag.Projectile, 1, 0, 0, new Damage(50)), e, Random);
            Assert.AreEqual(35, e.Health);
            Assert.AreEqual(0, p.NextPercent);
            p.BeginTurn();
            Assert.AreEqual(10, p.Attack);
        }

        [Test]
        public void DefenseThenShieldAndCritical()
        {
            var p = new Combatant(new Fighter(Basic.Cards, crit: 100), Random);
            var e = new Combatant(new Fighter(Basic.Cards, defense: 2), Random);
            var shield = new CardDefinition(3, CardTag.None, 0, 0, 0, new AddShield(5));
            e.Fire(shield, p, Random);
            e.Fire(shield, p, Random);
            p.Fire(Shot, e, Random);
            Assert.AreEqual(42, e.Health);
            Assert.AreEqual(0, e.Shield);
        }

        [Test]
        public void LethalFirstShotStillRunsEverySlotAndWaitsForBeatEnd()
        {
            var clock = new Clock();
            var battle = new BattleController(Basic, new Fighter(Basic.Cards, health: 1), clock, Random);
            int count = 0;
            battle.SlotPlayed += (cmd, phase) => { if (phase == Phase.Execute) count++; };
            battle.Start(0);
            clock.Now = 1.99;
            battle.Tick();
            Assert.AreEqual(3, count);
            Assert.AreEqual(Outcome.Playing, battle.Result);
            clock.Now = 2;
            battle.Tick();
            Assert.AreEqual(Outcome.Victory, battle.Result);
            Assert.AreEqual(0, battle.Enemy.Turn);
        }

        [Test]
        public void CompoundShotDoesNotConsumeItsOwnNewBuff()
        {
            var p = new Combatant(Basic, Random);
            var e = new Combatant(Basic, Random);
            p.Fire(new CardDefinition(8, CardTag.Projectile, 0, 0, 0,
                new Buff(100), new Damage()), e, Random);
            Assert.AreEqual(40, e.Health);
            Assert.AreEqual(100, p.NextPercent);
            p.Fire(Shot, e, Random);
            Assert.AreEqual(20, e.Health);
        }

        [Test]
        public void SpeedChangesOnNewRoundAndTimeoutWaitsForEnemy()
        {
            var clock = new Clock();
            var planTimes = new List<double>();
            var f = new Fighter(Enumerable.Repeat(Blank, 20));
            var battle = new BattleController(f, f, clock, Random, limit: 2);
            battle.Planned += plan => planTimes.Add(plan.Start);
            battle.Start(0);
            battle.RequestSpeed(2);
            clock.Now = 5.99;
            battle.Tick();
            CollectionAssert.AreEqual(new double[] { 0, 2, 4, 5 }, planTimes);
            Assert.AreEqual(Outcome.Playing, battle.Result);
            clock.Now = 6;
            battle.Tick();
            Assert.AreEqual(Outcome.Timeout, battle.Result);
        }

        [Test]
        public void FactoryStartsFreshCombat()
        {
            var clock = new Clock();
            var factory = new BattleFactory(clock, 1);
            var battle = factory.Create(Basic, Basic, 60, 30);
            battle.Start(0);
            clock.Now = 4;
            battle.Tick();
            Assert.Less(battle.Player.Health, Basic.Health);
            var next = factory.Create(Basic, Basic, 60, 30);
            Assert.AreEqual(Basic.Health, next.Player.Health);
            Assert.AreEqual(20, next.Player.Deck.Remaining);
            Assert.AreEqual(0, next.Player.Turn);
        }

        static List<int> Run(double speed, double step)
        {
            var clock = new Clock();
            var fighter = new Fighter(Enumerable.Repeat(Shot, 12).Concat(Enumerable.Repeat(Blank, 8)));
            var battle = new BattleController(fighter, fighter, clock, new SeededRandom(25));
            var log = new List<int>();
            battle.SlotPlayed += (cmd, phase) => log.Add(cmd.Card.Id + 100 * (int)phase);
            battle.RequestSpeed(speed);
            battle.Start(0);
            while (clock.Now < 130 && battle.Result == Outcome.Playing)
            {
                clock.Now += step;
                battle.Tick();
            }
            Assert.AreNotEqual(Outcome.Playing, battle.Result);
            log.Add((int)battle.Result);
            log.Add(battle.Player.Health);
            log.Add(battle.Enemy.Health);
            return log;
        }

        [Test]
        public void SeededResultsMatchAcrossSpeedsAndDroppedFrames()
        {
            var normal = Run(1, 0.016);
            CollectionAssert.AreEqual(normal, Run(1.5, 0.3));
            CollectionAssert.AreEqual(normal, Run(2, 10));
        }
    }
}

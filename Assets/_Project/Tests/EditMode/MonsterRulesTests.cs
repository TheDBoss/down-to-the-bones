using System.Collections.Generic;
using Game.Shared;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public class MonsterRulesTests
    {
        private static MonsterSettings S => MonsterSettings.Defaults;

        private static MonsterPerception See(float distance, float cooldown = 0f) => new()
        {
            HasTarget = true, TargetDistance = distance, TargetVisible = true, SecondsSinceSeen = 0f,
            DistanceFromHome = 1f, CooldownLeft = cooldown,
        };

        private static MonsterDecision Decide(MonsterKind kind, MonsterState state, MonsterPerception p) =>
            MonsterRules.Decide(kind, state, p, S.For(kind), S);

        [Test]
        public void Idle_NoticesVisiblePlayerInsideAggroRadius()
        {
            Assert.That(Decide(MonsterKind.Warrior, MonsterState.Idle, See(8f)).State, Is.EqualTo(MonsterState.Chase));
            Assert.That(Decide(MonsterKind.Warrior, MonsterState.Idle, See(10f)).State, Is.EqualTo(MonsterState.Idle));

            MonsterPerception hidden = See(5f);
            hidden.TargetVisible = false;
            Assert.That(Decide(MonsterKind.Warrior, MonsterState.Idle, hidden).State, Is.EqualTo(MonsterState.Idle));
        }

        [Test]
        public void Warrior_ChasesThenAttacksInRange()
        {
            MonsterDecision far = Decide(MonsterKind.Warrior, MonsterState.Chase, See(5f));
            Assert.That(far.Move, Is.EqualTo(MonsterMove.TowardTarget));
            Assert.That(far.StartAttack, Is.False);

            MonsterDecision close = Decide(MonsterKind.Warrior, MonsterState.Chase, See(1.5f));
            Assert.That(close.StartAttack, Is.True);
            Assert.That(close.State, Is.EqualTo(MonsterState.Windup));

            MonsterDecision cooling = Decide(MonsterKind.Warrior, MonsterState.Chase, See(1.5f, cooldown: 0.4f));
            Assert.That(cooling.StartAttack, Is.False);
            Assert.That(cooling.Move, Is.EqualTo(MonsterMove.Stop));
        }

        [Test]
        public void Archer_KeepsDistance()
        {
            Assert.That(Decide(MonsterKind.Archer, MonsterState.Chase, See(3f)).Move, Is.EqualTo(MonsterMove.AwayFromTarget));
            Assert.That(Decide(MonsterKind.Archer, MonsterState.Chase, See(11f)).Move, Is.EqualTo(MonsterMove.TowardTarget));
            MonsterDecision shoot = Decide(MonsterKind.Archer, MonsterState.Chase, See(8f));
            Assert.That(shoot.StartAttack, Is.True);
            Assert.That(shoot.Move, Is.EqualTo(MonsterMove.Stop));
        }

        [Test]
        public void Chase_GivesUpWhenTargetLostOrTooFarFromHome()
        {
            MonsterPerception lost = See(6f);
            lost.SecondsSinceSeen = 4.1f;
            Assert.That(Decide(MonsterKind.Warrior, MonsterState.Chase, lost).State, Is.EqualTo(MonsterState.Return));

            MonsterPerception leashed = See(6f);
            leashed.DistanceFromHome = 20f;
            Assert.That(Decide(MonsterKind.Warrior, MonsterState.Chase, leashed).State, Is.EqualTo(MonsterState.Return));

            var none = new MonsterPerception { HasTarget = false, DistanceFromHome = 3f };
            Assert.That(Decide(MonsterKind.Archer, MonsterState.Chase, none).Move, Is.EqualTo(MonsterMove.Home));
        }

        [Test]
        public void Return_BecomesIdleAtHome()
        {
            var away = new MonsterPerception { DistanceFromHome = 5f };
            var home = new MonsterPerception { DistanceFromHome = 0.5f };
            Assert.That(Decide(MonsterKind.Warrior, MonsterState.Return, away).Move, Is.EqualTo(MonsterMove.Home));
            Assert.That(Decide(MonsterKind.Warrior, MonsterState.Return, home).State, Is.EqualTo(MonsterState.Idle));
        }

        [Test]
        public void Nearest_PicksClosestOnTheGround()
        {
            var points = new List<Vector3> { new(5f, 0f, 0f), new(0f, 10f, 2f), new(-3f, 0f, 0f) };
            Assert.That(MonsterRules.Nearest(Vector3.zero, points), Is.EqualTo(1)); // altura não conta
            Assert.That(MonsterRules.Nearest(Vector3.zero, new List<Vector3>()), Is.EqualTo(-1));
        }

        [Test]
        public void Teams_MonstersDoNotHurtMonsters()
        {
            Assert.That(Teams.CanHurt(Teams.Monsters, Teams.Monsters), Is.False);
            Assert.That(Teams.CanHurt(Teams.Monsters, Teams.Players), Is.True);
            Assert.That(Teams.CanHurt(Teams.Players, Teams.Monsters), Is.True);
            Assert.That(Teams.CanHurt(Teams.Players, Teams.Players), Is.True);
        }

        [Test]
        public void Waves_MatchPlanAndStartSecondWave()
        {
            Assert.That(WaveRules.Composition(1), Is.EqualTo(new[] { MonsterKind.Warrior, MonsterKind.Warrior, MonsterKind.Warrior }));
            Assert.That(WaveRules.Composition(2), Is.EqualTo(new[] { MonsterKind.Warrior, MonsterKind.Warrior, MonsterKind.Archer, MonsterKind.Archer }));
            Assert.That(WaveRules.ShouldStartWave2(0, 3f, 25f), Is.True);
            Assert.That(WaveRules.ShouldStartWave2(2, 26f, 25f), Is.True);
            Assert.That(WaveRules.ShouldStartWave2(1, 10f, 25f), Is.False);
        }

        [Test]
        public void Slow_ReducesMonsterSpeed()
        {
            Assert.That(MonsterRules.Speed(S.Warrior, true, 0.4f), Is.EqualTo(3.5f * 0.6f).Within(1e-4f));
            Assert.That(MonsterRules.Speed(S.Warrior, false, 0.4f), Is.EqualTo(3.5f));
        }

        [Test]
        public void Defaults_MatchPlan()
        {
            Assert.That(S.Warrior.MaxHealth, Is.EqualTo(60));
            Assert.That(S.Warrior.Damage, Is.EqualTo(10));
            Assert.That(S.Archer.MaxHealth, Is.EqualTo(40));
            Assert.That(S.Archer.Damage, Is.EqualTo(8));
            Assert.That(S.Archer.AttackIntervalSeconds, Is.EqualTo(1.8f));
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace Game.Shared
{
    public enum MonsterKind : byte
    {
        Warrior = 0,
        Archer = 1,
    }

    public enum MonsterState : byte
    {
        Idle = 0,
        Chase = 1,
        Windup = 2,
        Recover = 3,
        Return = 4,
        Dead = 5,
    }

    /// <summary>Para onde o monstro anda nesta decisão.</summary>
    public enum MonsterMove : byte
    {
        Stop = 0,
        TowardTarget = 1,
        AwayFromTarget = 2,
        Home = 3,
    }

    /// <summary>O que o monstro sabe no momento de decidir. Montado pelo servidor.</summary>
    public struct MonsterPerception
    {
        public bool HasTarget;
        public float TargetDistance;
        public bool TargetVisible;
        public float SecondsSinceSeen;
        public float DistanceFromHome;
        public float CooldownLeft;
    }

    public struct MonsterDecision
    {
        public MonsterState State;
        public MonsterMove Move;
        /// <summary>Começa a preparação do ataque agora.</summary>
        public bool StartAttack;
    }

    /// <summary>
    /// IA dos esqueletos, sem rede e sem Unity Physics: só decide. O servidor mede (distância, linha de visão),
    /// chama <see cref="Decide"/> e executa. Preparação e recuperação do ataque são cronometradas fora.
    /// </summary>
    public static class MonsterRules
    {
        public const float HomeArriveDistance = 0.8f;

        public static MonsterDecision Decide(MonsterKind kind, MonsterState state, in MonsterPerception p,
            MonsterSettings.Stats stats, MonsterSettings settings)
        {
            switch (state)
            {
                case MonsterState.Return:
                    return p.DistanceFromHome <= HomeArriveDistance
                        ? new MonsterDecision { State = MonsterState.Idle, Move = MonsterMove.Stop }
                        : new MonsterDecision { State = MonsterState.Return, Move = MonsterMove.Home };

                case MonsterState.Idle:
                    if (p.HasTarget && p.TargetVisible && p.TargetDistance <= settings.AggroRadius)
                        return Fight(kind, p, stats);
                    return new MonsterDecision { State = MonsterState.Idle, Move = MonsterMove.Stop };

                case MonsterState.Chase:
                    if (!p.HasTarget || p.SecondsSinceSeen >= settings.LoseTargetSeconds || p.DistanceFromHome > settings.LeashDistance)
                        return new MonsterDecision { State = MonsterState.Return, Move = MonsterMove.Home };
                    return Fight(kind, p, stats);

                default:
                    // Windup, Recover e Dead são controlados por tempo no servidor.
                    return new MonsterDecision { State = state, Move = MonsterMove.Stop };
            }
        }

        private static MonsterDecision Fight(MonsterKind kind, in MonsterPerception p, MonsterSettings.Stats s)
        {
            var d = new MonsterDecision { State = MonsterState.Chase };
            bool ready = p.CooldownLeft <= 0f;

            if (kind == MonsterKind.Warrior)
            {
                if (p.TargetDistance <= s.AttackRange && p.TargetVisible)
                {
                    d.Move = MonsterMove.Stop;
                    if (ready)
                    {
                        d.State = MonsterState.Windup;
                        d.StartAttack = true;
                    }
                }
                else
                {
                    d.Move = MonsterMove.TowardTarget;
                }
                return d;
            }

            // Arqueiro: recua se o alvo chega perto, se aproxima se está longe ou sem visão, senão atira.
            if (p.TargetDistance < s.RetreatDistance)
            {
                d.Move = MonsterMove.AwayFromTarget;
            }
            else if (!p.TargetVisible || p.TargetDistance > Mathf.Min(s.AttackRange, s.PreferredDistance + 2f))
            {
                d.Move = MonsterMove.TowardTarget;
            }
            else
            {
                d.Move = MonsterMove.Stop;
                if (ready)
                {
                    d.State = MonsterState.Windup;
                    d.StartAttack = true;
                }
            }
            return d;
        }

        /// <summary>Índice do ponto mais próximo de <paramref name="from"/>, ou -1 se a lista estiver vazia.</summary>
        public static int Nearest(Vector3 from, IReadOnlyList<Vector3> points)
        {
            int best = -1;
            float bestSqr = float.MaxValue;
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 d = points[i] - from;
                d.y = 0f;
                if (d.sqrMagnitude < bestSqr)
                {
                    bestSqr = d.sqrMagnitude;
                    best = i;
                }
            }
            return best;
        }

        /// <summary>Velocidade com a lentidão do gelo aplicada.</summary>
        public static float Speed(MonsterSettings.Stats s, bool slowed, float slow) =>
            s.MoveSpeed * (slowed ? Mathf.Clamp01(1f - slow) : 1f);
    }

    /// <summary>Times: 0 = jogadores, 1 = monstros. Monstro não fere monstro; jogador fere todos (PvP liga).</summary>
    public static class Teams
    {
        public const int Players = 0;
        public const int Monsters = 1;

        public static bool CanHurt(int attackerTeam, int targetTeam) =>
            !(attackerTeam == Monsters && targetTeam == Monsters);
    }

    /// <summary>Ondas da sala de Combate.</summary>
    public static class WaveRules
    {
        private static readonly MonsterKind[] Wave1 = { MonsterKind.Warrior, MonsterKind.Warrior, MonsterKind.Warrior };
        private static readonly MonsterKind[] Wave2 = { MonsterKind.Warrior, MonsterKind.Warrior, MonsterKind.Archer, MonsterKind.Archer };

        public const int WaveCount = 2;

        public static MonsterKind[] Composition(int wave) => wave == 1 ? Wave1 : wave == 2 ? Wave2 : System.Array.Empty<MonsterKind>();

        /// <summary>A onda 2 começa quando a 1 inteira morreu ou depois do tempo limite.</summary>
        public static bool ShouldStartWave2(int wave1Alive, float secondsSinceWave1, float delaySeconds) =>
            wave1Alive <= 0 || secondsSinceWave1 >= delaySeconds;
    }
}

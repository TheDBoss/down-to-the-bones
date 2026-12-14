using System;
using UnityEngine;

namespace Game.Shared
{
    /// <summary>Números dos esqueletos e das ondas. Asset em Assets/_Project/Data/MonsterSettings.asset.</summary>
    [CreateAssetMenu(menuName = "Down to the Bones/Monster Settings")]
    public class MonsterSettings : ScriptableObject
    {
        [Serializable]
        public class Stats
        {
            public int MaxHealth = 60;
            public int Damage = 10;
            [Tooltip("Metros por segundo.")]
            public float MoveSpeed = 3.5f;
            [Tooltip("Distância para começar o ataque (corpo a corpo) ou alcance da flecha.")]
            public float AttackRange = 1.8f;
            [Tooltip("Ângulo do golpe corpo a corpo, em graus.")]
            public float AttackArcDegrees = 120f;
            [Tooltip("Tempo entre ataques, em segundos.")]
            public float AttackIntervalSeconds = 1f;
            [Tooltip("Preparação visível antes do golpe, em segundos.")]
            public float WindupSeconds = 0.35f;
            [Tooltip("Arqueiro: distância que tenta manter do alvo.")]
            public float PreferredDistance = 0f;
            [Tooltip("Arqueiro: recua se o alvo chegar mais perto que isto.")]
            public float RetreatDistance = 0f;
            public float ProjectileSpeed = 0f;
        }

        public Stats Warrior = new()
        {
            MaxHealth = 60, Damage = 10, MoveSpeed = 3.5f, AttackRange = 1.8f, AttackArcDegrees = 120f,
            AttackIntervalSeconds = 1f, WindupSeconds = 0.35f,
        };

        public Stats Archer = new()
        {
            MaxHealth = 40, Damage = 8, MoveSpeed = 3.2f, AttackRange = 12f, AttackArcDegrees = 0f,
            AttackIntervalSeconds = 1.8f, WindupSeconds = 0.5f, PreferredDistance = 8f, RetreatDistance = 5f,
            ProjectileSpeed = 16f,
        };

        [Header("Percepção")]
        [Tooltip("Raio em que o esqueleto percebe um jogador (com linha de visão).")]
        public float AggroRadius = 9f;
        [Tooltip("Sem ver o alvo por este tempo, volta para o ponto de origem.")]
        public float LoseTargetSeconds = 4f;
        [Tooltip("Se afastar mais que isto do ponto de origem, desiste e volta.")]
        public float LeashDistance = 16f;
        [Tooltip("A IA decide a cada X segundos (não todo tick).")]
        public float ThinkIntervalSeconds = 0.15f;
        [Tooltip("Parado, anda um pouco em volta do ponto de origem a cada X segundos.")]
        public float PatrolIntervalSeconds = 4f;
        public float PatrolRadius = 2f;
        [Tooltip("Morto, some depois de X segundos.")]
        public float CorpseSeconds = 2f;

        [Header("Ondas da sala de Combate")]
        public float Wave2DelaySeconds = 25f;

        public Stats For(MonsterKind kind) => kind == MonsterKind.Archer ? Archer : Warrior;

        private static MonsterSettings _defaults;
        public static MonsterSettings Defaults => _defaults != null ? _defaults : _defaults = CreateInstance<MonsterSettings>();
    }
}

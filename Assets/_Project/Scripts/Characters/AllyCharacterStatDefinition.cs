using Erumperem.Progression;
using Game.Core.Domain;
using Game.Core.Models;
using UnityEngine;
using UnityEngine.UI;

namespace Erumperem.Characters
{
    /// <summary>
    /// Stats de combate e estado inicial de exploração de um aliado jogável.
    /// </summary>
    [CreateAssetMenu(
        menuName = "Erumperem/Characters/Ally Character Stat Definition",
        fileName = "AllyCharacterStatDefinition")]
    public sealed class AllyCharacterStatDefinition : ScriptableObject
    {
        /// <summary>HP máximo ganho por nível partilhado (<see cref="PlayerProgressionService"/>).</summary>
        public const int MaxHitPointsPerLevel = 25;

        /// <summary>Defesa ganha por nível partilhado (0,5 ponto percentual).</summary>
        public const double DefenseChancePerLevel = 0.005;

        [Header("Identificação")]
        [Tooltip("Deve coincidir com PlayableCharacter.CharacterName.")]
        [SerializeField] private string characterId;

        [SerializeField] private string displayName;
        [SerializeField] private Sprite icon;

        [Header("Exploração")]
        [SerializeField] private PlayableCharacterState defaultExplorationState = PlayableCharacterState.Resting;

        [Header("Vida")]
        [Min(1)]
        [Tooltip("HP máximo base do aliado, antes do bónus por nível (exploração e combate). O HP atual vive no save de exploração.")]
        [SerializeField] private int maxHitPoints = 100;

        [Header("Combate")]
        [Min(0)]
        [SerializeField] private int speed = 6;

        [Min(0)]
        [SerializeField] private double accuracy = 1.0;

        [Min(0)]
        [SerializeField] private double critChance = 0.05;

        [Tooltip("Incoming damage reduction as a fraction (0.25 = 25%).")]
        [Min(0)]
        [SerializeField] private double defenseChance;

        [SerializeField] private double burnResistance = 0.15;
        [SerializeField] private double blightResistance = 0.15;
        [SerializeField] private double stunResistance = 0.15;

        [SerializeField] private ElementType elementType = ElementType.Fire;

        [Tooltip("ID em skill_trees.json (ex.: wulfric).")]
        [SerializeField] private string progressionCharacterId;

        [Header("Visual de combate")]
        [Tooltip("Prefab instanciado no slot ally_1/ally_2. Use o root do prefab com CapsuleCollider para seleção.")]
        [SerializeField] private GameObject battlePrefab;

        [Tooltip("Legacy formation label only. Combat kits follow the character identity, not Main/Companion slot.")]
        [Min(1)]
        [SerializeField] private int battleFormationRank = 1;

        // Propriedades públicas somente leitura

        public string CharacterId => characterId;
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? characterId : displayName;
        public Sprite Icon => icon;
        public PlayableCharacterState DefaultExplorationState => defaultExplorationState;

        /// <summary>HP máximo base + bónus do nível partilhado atual.</summary>
        public int MaxHitPoints => maxHitPoints + SharedLevel * MaxHitPointsPerLevel;

        private static int SharedLevel
        {
            get
            {
                var progression = PlayerProgressionService.Instance;
                return progression != null ? progression.GetSharedSkillLevel() : 0;
            }
        }

        public int Speed => speed;
        public double Accuracy => accuracy;
        public double CritChance => critChance;

        /// <summary>Defesa base + bónus do nível partilhado atual.</summary>
        public double DefenseChance => defenseChance + SharedLevel * DefenseChancePerLevel;

        public double BurnResistance => burnResistance;
        public double BlightResistance => blightResistance;
        public double StunResistance => stunResistance;

        public ElementType ElementType => elementType;

        public string ProgressionCharacterId => progressionCharacterId;

        public GameObject BattlePrefab => battlePrefab;
        public int BattleFormationRank => battleFormationRank;

        public void ApplyToCombatant(
            Combatant combatant,
            bool preserveCurrentHitPoints = false,
            bool applyHealth = true)
        {
            CharacterCombatStatApplicator.Apply(
                combatant,
                DisplayName,
                MaxHitPoints,
                speed,
                accuracy,
                critChance,
                DefenseChance,
                burnResistance,
                blightResistance,
                stunResistance,
                elementType,
                preserveCurrentHitPoints,
                applyHealth);
        }
    }
}
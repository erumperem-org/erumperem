using System;
using System.Collections.Generic;
using Services.DebugUtilities;
using UnityEngine;
using Core.Economy.Currency;
using Erumperem.Progression;

namespace Core.Shop
{
    /// <summary>
    /// Vende níveis de skill compartilhado seguindo uma progressão de preço
    /// global: consome completamente a faixa de preços de uma moeda antes de
    /// passar para a próxima, na ordem configurada em <see cref="_priceTiers"/>.
    /// Fica indisponível quando o nível chega ao máximo ou os preços acabam.
    /// Não guarda nível próprio: o nível exibido, o preço atual e o limite vêm
    /// sempre do <see cref="PlayerProgressionService"/>, que também os persiste.
    /// </summary>
    public sealed class SkillLevelUpShopButton : MonoBehaviour
    {
        [Serializable]
        public sealed class CurrencyPriceRange
        {
            [Tooltip("Deve implementar ICoin.")]
            [SerializeField] private ScriptableObject _currencyAsset;

            [Tooltip("Ex.: 500, 1000, 1500, 2000")]
            [SerializeField] private int[] _prices = { 500, 1000, 1500, 2000 };

            public ICoin Currency => _currencyAsset as ICoin;
            public IReadOnlyList<int> Prices => _prices;
        }

        [Header("References")]
        [SerializeField] private WalletSystem _wallet;

        [SerializeField] private PlayerProgressionService _playerProgression;

        [Header("Price Progression (ordem = ordem de consumo)")]
        [Tooltip("Cada entrada corresponde a um tier de moeda (ex.: Rare, Epic, Legendary).")]
        [SerializeField] private List<CurrencyPriceRange> _priceTiers = new();

        [Header("Progressão")]
        [Tooltip("Multiplicador de pontos concedidos por nível comprado (equivale ao antigo 'pointsTogive').")]
        [SerializeField] private int _pointsPerLevel = 1;

        public event Action OnPurchaseSucceeded;
        public event Action OnPurchaseFailed;
        public event Action OnExhausted;

        /// <summary>
        /// O singleton vem primeiro: ao voltar do combate, a cópia da cena (a referência
        /// serializada) é destruída porque já existe uma em DontDestroyOnLoad.
        /// </summary>
        public PlayerProgressionService Progression =>
            PlayerProgressionService.Instance != null ? PlayerProgressionService.Instance : _playerProgression;

        /// <summary>Nível compartilhado atual dos personagens.</summary>
        public int CurrentLevel => Progression != null ? Progression.GetSharedSkillLevel() : 0;
        public int MaxLevel => Progression != null ? Progression.MaxSkillPoints : 0;
        public bool IsExhausted => CurrentLevel >= MaxLevel || GlobalTierIndex >= TotalTierCount;

        /// <summary>Quantos níveis já foram ganhos acima do inicial; define o preço atual.</summary>
        public int GlobalTierIndex => Progression != null
            ? Mathf.Max(0, CurrentLevel - Progression.InitialSharedSkillLevel) / Mathf.Max(1, _pointsPerLevel)
            : 0;

        private int TotalTierCount
        {
            get
            {
                int total = 0;
                foreach (var tier in _priceTiers) total += tier.Prices.Count;
                return total;
            }
        }

        public bool TryGetCurrentTier(out ICoin currency, out int price) => TryResolveCurrentTier(out currency, out price);

        public bool TryPurchase()
        {
            if (IsExhausted)
            {
                OnPurchaseFailed?.Invoke();
                return false;
            }

            if (!TryResolveCurrentTier(out ICoin currency, out int price))
            {
                OnPurchaseFailed?.Invoke();
                return false;
            }

            if (!_wallet.TrySpend(currency, price))
            {
                OnPurchaseFailed?.Invoke();
                return false;
            }

            Progression.GiveProgressionPoints(_pointsPerLevel);

            OnPurchaseSucceeded?.Invoke();

            if (IsExhausted)
                OnExhausted?.Invoke();

            return true;
        }

        private bool TryResolveCurrentTier(out ICoin currency, out int price)
        {
            int index = GlobalTierIndex;

            foreach (var tier in _priceTiers)
            {
                if (index < tier.Prices.Count)
                {
                    currency = tier.Currency;
                    price = tier.Prices[index];
                    return currency != null;
                }
                index -= tier.Prices.Count;
            }

            currency = null;
            price = 0;
            return false;
        }

        private void Log(LogLevel level, string msg) =>
            LoggerService.PrintLogMessage(level, $"[SkillLevelUpShopButton:{gameObject.name}] {msg}", LogCategory.Inventory);
    }
}
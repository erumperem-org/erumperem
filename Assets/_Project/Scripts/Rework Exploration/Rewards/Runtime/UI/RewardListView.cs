using System;
using System.Collections.Generic;
using Core.Exploration.Items;
using Core.Rewards.Distribution;
using UnityEngine;

namespace Core.Rewards.UI
{
    /// <summary>
    /// Spawns one RewardView per RewardLine. Show replaces the previous list;
    /// SetItem changes a single item row. Only item rows are clickable.
    /// </summary>
    public sealed class RewardListView : MonoBehaviour
    {
        [SerializeField] private RewardView _rewardViewPrefab;
        [SerializeField] private Transform _container;

        private readonly Dictionary<string, RewardView> _spawned = new();

        public event Action<IIITem> OnItemClicked;

        public void Show(IReadOnlyList<RewardLine> lines)
        {
            Clear();

            if (lines == null) return;

            // Rows start inactive (like the template); RewardPanelAnimator reveals them one by one.
            foreach (var line in lines)
                Spawn(line);
        }

        /// <summary>Updates one item row: creates it if missing, removes it when nothing is left.</summary>
        public void SetItem(IIITem item, int quantity, bool fitsInInventory)
        {
            bool exists = _spawned.TryGetValue(item.StorageableId, out var view);

            if (quantity <= 0)
            {
                if (!exists) return;
                _spawned.Remove(item.StorageableId);
                Destroy(view.gameObject);
                return;
            }

            var line = new RewardLine(item, quantity, fitsInInventory ? quantity : 0);

            if (exists)
            {
                view.Show(line);
                return;
            }

            view = Spawn(line);
            if (view != null) view.gameObject.SetActive(true);
        }

        public void Clear()
        {
            foreach (var view in _spawned.Values)
                if (view != null) Destroy(view.gameObject);

            _spawned.Clear();
        }

        private RewardView Spawn(RewardLine line)
        {
            if (_rewardViewPrefab == null || _container == null || line.Storageable == null) return null;

            var view = Instantiate(_rewardViewPrefab, _container);
            view.Show(line);

            if (line.Storageable is IIITem item)
                view.SetClickHandler(() => OnItemClicked?.Invoke(item));

            _spawned[line.Storageable.StorageableId] = view;
            return view;
        }
    }
}

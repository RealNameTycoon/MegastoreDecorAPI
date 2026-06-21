using System.Collections.Generic;

namespace MegastoreDecorAPI.Core
{
    internal static class DecorPackRegistry
    {
        internal const string CommunityPackId = "megastoredecor.community";
        private static readonly List<DecorPackInfo> _packs = new List<DecorPackInfo>();

        internal static string SelectedPackId { get; private set; }

        internal static IReadOnlyList<DecorPackInfo> Packs
        {
            get { return _packs; }
        }

        internal static void Clear()
        {
            _packs.Clear();
            SelectedPackId = null;
        }

        internal static void Register(DecorPackInfo pack)
        {
            if (pack == null || string.IsNullOrEmpty(pack.id))
            {
                return;
            }

            for (int i = 0; i < _packs.Count; i++)
            {
                if (_packs[i].id == pack.id)
                {
                    _packs[i] = pack;
                    SortPacks();
                    EnsureSelectedPack();
                    return;
                }
            }

            _packs.Add(pack);
            SortPacks();
            EnsureSelectedPack();
        }

        internal static void SelectPack(string packId)
        {
            if (string.IsNullOrEmpty(packId))
            {
                EnsureSelectedPack();
                return;
            }

            for (int i = 0; i < _packs.Count; i++)
            {
                if (_packs[i].id == packId)
                {
                    SelectedPackId = packId;
                    return;
                }
            }

            EnsureSelectedPack();
        }

        internal static DecorPackInfo GetSelectedPack()
        {
            EnsureSelectedPack();
            for (int i = 0; i < _packs.Count; i++)
            {
                if (_packs[i].id == SelectedPackId)
                {
                    return _packs[i];
                }
            }

            return null;
        }

        private static void EnsureSelectedPack()
        {
            if (_packs.Count == 0)
            {
                SelectedPackId = null;
                return;
            }

            for (int i = 0; i < _packs.Count; i++)
            {
                if (_packs[i].id == SelectedPackId)
                {
                    return;
                }
            }

            SelectedPackId = _packs[0].id;
        }

        private static void SortPacks()
        {
            _packs.Sort(ComparePacks);
        }

        private static int ComparePacks(DecorPackInfo a, DecorPackInfo b)
        {
            bool aCommunity = a != null && a.id == CommunityPackId;
            bool bCommunity = b != null && b.id == CommunityPackId;
            if (aCommunity && !bCommunity)
            {
                return -1;
            }
            if (!aCommunity && bCommunity)
            {
                return 1;
            }

            string aName = a == null || string.IsNullOrEmpty(a.name) ? "" : a.name;
            string bName = b == null || string.IsNullOrEmpty(b.name) ? "" : b.name;
            int nameCompare = string.Compare(aName, bName, System.StringComparison.OrdinalIgnoreCase);
            if (nameCompare != 0)
            {
                return nameCompare;
            }

            string aId = a == null || string.IsNullOrEmpty(a.id) ? "" : a.id;
            string bId = b == null || string.IsNullOrEmpty(b.id) ? "" : b.id;
            return string.Compare(aId, bId, System.StringComparison.OrdinalIgnoreCase);
        }
    }
}

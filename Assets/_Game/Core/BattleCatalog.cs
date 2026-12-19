using System;
using TankGame.Data;
using UnityEngine;

namespace TankGame.Core
{
    public static class BattleCatalog
    {
        private static readonly string[] tankNames = { "Scout", "Vanguard", "Bastion" };
        private static readonly string[] shieldNames = { "None", "Light", "Heavy" };
        public static TankDefinition Tank(int index) => Resources.Load<TankDefinition>("Battle/Tanks/Tank_" + tankNames[Validate(index)]);
        public static ShieldData Shield(int index) => Resources.Load<ShieldData>("Battle/Shield_" + shieldNames[Validate(index)]);
        public static MatchRules Rules => Resources.Load<MatchRules>("Battle/DefaultMatchRules");
        public static EconomyRules Economy => Resources.Load<EconomyRules>("Battle/DefaultEconomyRules");
        public static TankDefinition Tank(string id) { for (int i=0;i<3;i++) if (Tank(i).tankId==id) return Tank(i); return Tank(1); }
        public static ShieldData Shield(string id) { for (int i=0;i<3;i++) if (Shield(i).shieldId==id) return Shield(i); return Shield(1); }
        private static int Validate(int i) => i >= 0 && i < 3 ? i : throw new ArgumentOutOfRangeException(nameof(i));
    }
}

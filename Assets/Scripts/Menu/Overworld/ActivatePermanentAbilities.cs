using System.Collections.Generic;

// Save files identify maps by scene name, including when loaded outside the level select menu.
internal static class ActivatePermanentAbilities
{
    internal static void Recover(List<Map_SaveInfo> maps, AbilitiesGot owned, HashSet<Abilities> added)
    {
        added.Clear();
        if (maps == null) return;

        void Grant(Abilities ability)
        {
            if (owned.Grant(ability)) added.Add(ability);
        }

        foreach (var map in maps)
        {
            if (map?.isCompleted != true) continue;
            switch (map.mapName)
            {
                case "Rivergreen_Lv_5":
                    Grant(Abilities.Snorkel);
                    Grant(Abilities.OxygenTank);
                    Grant(Abilities.Flippers);
                    break;
                case "Sandlands_Lv_5":
                    Grant(Abilities.DrillHelmet);
                    Grant(Abilities.DrillBoots);
                    break;
                case "Frostfield_Lv_5": Grant(Abilities.HandDrill); break;
                case "Firevein_Lv_5": Grant(Abilities.GrapplingHook); break;
                case "Witchmire_Lv_5": Grant(Abilities.SpringShoes); break;
                case "Metalworks_Lv_5": Grant(Abilities.ClimingGloves); break;
            }
        }
    }
}

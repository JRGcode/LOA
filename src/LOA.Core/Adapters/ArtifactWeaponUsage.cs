using TaleWorlds.Core;

namespace LOA.Adapters
{
    // WeaponClass and WeaponComponentData in refs/1.5.7. Missile collision records can carry ammunition.
    internal static class ArtifactWeaponUsage
    {
        internal static string? Family(WeaponClass? weapon) => weapon switch
        {
            WeaponClass.OneHandedSword or WeaponClass.TwoHandedSword => "sword",
            WeaponClass.Dagger => "dagger",
            WeaponClass.OneHandedAxe or WeaponClass.TwoHandedAxe => "axe",
            WeaponClass.Mace or WeaponClass.TwoHandedMace or WeaponClass.Pick => "mace",
            WeaponClass.OneHandedPolearm or WeaponClass.TwoHandedPolearm or WeaponClass.LowGripPolearm => "polearm",
            WeaponClass.Bow or WeaponClass.Arrow => "bow",
            WeaponClass.Crossbow or WeaponClass.Bolt => "crossbow",
            WeaponClass.Sling or WeaponClass.SlingStone => "sling",
            WeaponClass.Javelin => "javelin",
            WeaponClass.ThrowingAxe => "throwing_axe",
            WeaponClass.ThrowingKnife => "throwing_knife",
            _ => null,
        };
    }
}

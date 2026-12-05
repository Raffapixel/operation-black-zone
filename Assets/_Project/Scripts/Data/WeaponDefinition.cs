using UnityEngine;

namespace BlackZone
{
    /// <summary>
    /// Designer-facing asset wrapper. Create via Assets > Create > Black Zone > Weapon to tune
    /// weapons in the inspector. The prototype falls back to <see cref="WeaponCatalog"/> defaults.
    /// </summary>
    [CreateAssetMenu(menuName = "Black Zone/Weapon", fileName = "Weapon")]
    public class WeaponDefinition : ScriptableObject
    {
        public WeaponStats stats = new WeaponStats();
    }
}

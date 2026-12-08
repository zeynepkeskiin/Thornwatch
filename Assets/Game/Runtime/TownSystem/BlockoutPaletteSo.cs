using UnityEngine;

namespace Game.Runtime.TownSystem
{
    /// <summary>
    /// Category → shared material for blockout boxes. The colours are a reading code for the top-down
    /// captures (services, military, houses…), not an art direction.
    /// </summary>
    [CreateAssetMenu(menuName = "Thornwatch/Blockout Palette", fileName = "BlockoutPalette")]
    public sealed class BlockoutPaletteSo : ScriptableObject
    {
        [Tooltip("One material per BlockoutCategory, in enum order. Changing one recolours every box of that category.\nHer kategori için bir malzeme, enum sırasıyla. Birini değiştirmek o kategorideki bütün kutuları boyar.")]
        public Material[] Materials = new Material[0];

        public Material MaterialFor(BlockoutCategory category)
        {
            return Materials[(int)category];
        }
    }
}

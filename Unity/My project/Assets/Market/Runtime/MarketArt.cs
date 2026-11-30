using UnityEngine;

namespace MarketGame
{
    [CreateAssetMenu(menuName = "Магазин/Оформление", fileName = "MarketArt")]
    public sealed class MarketArt : ScriptableObject
    {
        //спрайты берутся из набора оформления сцены.
        public Sprite player, floor, shelf, wall, terminal, marking, workbench, delivery, door;
        public Material sceneMaterial;
        public Texture2D menuBackground;
        public GUISkin interfaceSkin;
    }
}

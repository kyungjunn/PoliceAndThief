using UnityEngine;
using Slot = MinimoCharacterCustomizer.PartSlot;

namespace CatchMe
{
    [CreateAssetMenu(menuName = "ThiefTag/MINIMO costume")]
    public class CostumePreset : ScriptableObject
    {
        [System.Serializable]
        public struct Part
        {
            public Slot slot;
            [Tooltip("Enable to use a part from the installed MINIMO slot library.")]
            public bool swapMesh;
            public int variantIndex;
            public Color color;
        }

        [Min(1)] public int id;
        public string displayName;
        public Part[] parts;

        public void Apply(MinimoCharacterCustomizer character)
        {
            foreach (var part in parts)
            {
                if (part.swapMesh)
                {
                    character.SetPartVariant(part.slot, part.variantIndex);
                    character.ApplyPartSelection(part.slot);
                }
                character.SetPartColor(part.slot, part.color);
            }
        }
    }
}

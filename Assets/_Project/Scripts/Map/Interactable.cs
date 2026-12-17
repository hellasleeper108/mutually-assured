using UnityEngine;

namespace MutuallyAssured
{
    /// <summary>Marks a collider as a house station the local player can look at and use.</summary>
    public class Interactable : MonoBehaviour
    {
        public int House;
        public Station Kind;
    }

    /// <summary>Marks a family NPC's collider so the local player can pick it up.</summary>
    public class FamilyTag : MonoBehaviour
    {
        public int Index;
    }
}

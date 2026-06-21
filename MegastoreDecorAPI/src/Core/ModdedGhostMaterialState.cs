using System.Collections.Generic;
using UnityEngine;

namespace MegastoreDecorAPI.Core
{
    internal class ModdedGhostMaterialState : MonoBehaviour
    {
        internal readonly Dictionary<Renderer, Material[]> originalMaterials = new Dictionary<Renderer, Material[]>();
        internal Material originalValidMaterial;
        internal Material originalInvalidMaterial;
        internal bool isGhost;
    }
}

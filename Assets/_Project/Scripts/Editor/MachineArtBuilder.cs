using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using CultivationGame.Core;
using CultivationGame.Data;

namespace CultivationGame.Editor
{
    /// <summary>Do not overwrite the authored workshop variants when rebuilding the slice.</summary>
    public static class MachineArtBuilder
    {
        public const string Folder = "Assets/_Project/Prefabs/Machines";
        public static void BuildAll() => MachinePrefabValidator.ValidateAll();
    }
}

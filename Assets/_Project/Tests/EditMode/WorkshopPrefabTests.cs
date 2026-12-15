using CultivationGame.Editor;
using NUnit.Framework;

namespace CultivationGame.Tests
{
    public sealed class WorkshopPrefabTests
    {
        [Test]
        public void EveryCatalogMachineHasSeparateScaledPhysicsAndInteractionVolumes()
        {
            CollectionAssert.IsEmpty(MachinePrefabValidator.Inspect());
        }
    }
}

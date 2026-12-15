using CultivationGame.Core;
using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;
using CultivationGame.Data;
using CultivationGame.UI;

namespace CultivationGame.Presentation.UI
{
    /// <summary>
    /// Displays a short "+N Item Name" notification whenever the player collects something:
    /// mining by hand, pickups, essences, loot, or taking items out of a machine or chest.
    /// Machines producing, extracting or piping items never raise it.
    /// </summary>
    public class ResourcePickupNotificationUI : MonoBehaviour
    {
        private VisualElement _container;

        public void InitializeUI(VisualElement root)
        {
            _container = root.Q<VisualElement>("ResourcePickupContainer");
            EventBus<ResourceExtractedEvent>.Subscribe(ReceiveResourceExtracted);
        }

        private void OnDisable()
        {
            EventBus<ResourceExtractedEvent>.Unsubscribe(ReceiveResourceExtracted);
            StopAllCoroutines();
            _container?.Clear();
        }

        private void ReceiveResourceExtracted(ResourceExtractedEvent value) => HandleResourceExtracted(value.Resource, value.Amount);

        private void HandleResourceExtracted(ItemData resource, int amount)
        {
            if (_container == null || resource == null || amount <= 0) return;

            string itemName = resource.DisplayName;
            StartCoroutine(ShowNotification($"+{amount} {itemName}"));
        }

        private IEnumerator ShowNotification(string text)
        {
            var label = new Label(text);
            label.AddToClassList("resource-pickup");
            _container.Add(label);

            // Yield one frame so the initial style is applied before adding the visible class
            yield return null;

            label.AddToClassList("resource-pickup--visible");

            yield return new WaitForSeconds(1.5f);

            label.RemoveFromClassList("resource-pickup--visible");

            yield return new WaitForSeconds(0.5f);

            label.RemoveFromHierarchy();
        }

    }
}

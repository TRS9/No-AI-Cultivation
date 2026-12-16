using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.InputSystem;
using CultivationGame.Core;
using CultivationGame.Presentation.UI.Feedback;
using CultivationGame.Presentation.UI.RecipeBook;
using CultivationGame.UI;

namespace CultivationGame.Presentation.UI
{
    [RequireComponent(typeof(UIDocument))]
    [DefaultExecutionOrder(-60)] // Reject duplicate event systems before their OnEnable.
    public class UIManager : MonoBehaviour
    {
        private static UIManager CurrentService => Services.Get<UIManager>();


        public VisualElement Root { get; private set; }
        private ReturnGuidanceView _returnGuidance;

        private void Awake()
        {
            // UI Toolkit's input module is a separate root in the authored hub.
            // Adopt only this scene's module, including on duplicates that are discarded.
            foreach (var root in gameObject.scene.GetRootGameObjects())
                if (root != gameObject && root.TryGetComponent<UnityEngine.EventSystems.EventSystem>(out var events))
                    events.transform.SetParent(transform, true);
            if (CurrentService != null && CurrentService != this)
            {
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }
            Services.Register(this);
            SceneLoader.Keep(gameObject);

            Root = GetComponent<UIDocument>().rootVisualElement;
            Services.Register(Root);
            UiPointerGuard.HitTest = IsPointerOverPanel;
            // Code-only controllers ride along on the UI object so no scene needs re-authoring.
            if (GetComponent<RecipeBookController>() == null) gameObject.AddComponent<RecipeBookController>();
            gameObject.AddComponent<ValleyAtlas>();
            BroadcastMessage("InitializeUI", Root, SendMessageOptions.DontRequireReceiver);
            _returnGuidance = new ReturnGuidanceView(Root);
        }

        private void OnDestroy()
        {
            Services.Unregister(Root);
            _returnGuidance?.Dispose();
            if (CurrentService == this) { Services.Unregister(this); UiPointerGuard.HitTest = null; }
        }

        private bool IsPointerOverPanel()
        {
            if (Root?.panel == null || !SessionInput.HasPointer) return false;
            var position = SessionInput.Pointer;
            position.y = Screen.height - position.y;
            var hit = Root.panel.Pick(RuntimePanelUtils.ScreenToPanel(Root.panel, position));
            for (var element = hit; element != null && element != Root; element = element.parent)
                if (element.ClassListContains("panel") || element.ClassListContains("panel-card") ||
                    element.name == "FactoryDashboardPanel" || element.name == "ControlsOverlay" ||
                    element.name == "HotbarPanel" || element.name == "MachineCataloguePanel") return true;
            return false;
        }
    }
}

using System;
using UnityEngine.UIElements;
using CultivationGame.UI;

namespace CultivationGame.Presentation.UI
{
    internal static class PanelTemplate
    {
        public static VisualTreeAsset Require(VisualElement panel, string name)
        {
            // Resolve the dependencies of the panel, not the top-level HUD document.
            var source = panel.GetFirstAncestorOfType<TemplateContainer>()?.templateSource ?? panel.visualTreeAssetSource;
            if (source)
                foreach (var template in source.templateDependencies)
                    if (template && template.name == name) return template;
            throw new InvalidOperationException($"Missing {name} template on {panel.name}");
        }

        public static T CreateRow<T>(this VisualTreeAsset template) where T : VisualElement
        {
            var instance = template.Instantiate();
            // The authored root must be a direct child for flex layout and keyboard navigation.
            if (instance.childCount != 1 || instance[0] is not T row)
                throw new InvalidOperationException($"{template.name} must contain one {typeof(T).Name}");
            row.RemoveFromHierarchy();
            return row;
        }
    }
}

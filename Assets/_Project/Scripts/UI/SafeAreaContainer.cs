using UnityEngine;
using UnityEngine.UIElements;

namespace MarbleCraft.UI
{
    /// <summary>UI Toolkit root container that dynamically applies Screen.safeArea margins across mobile cutouts.</summary>
    [UxmlElement]
    public sealed partial class SafeAreaContainer : VisualElement
    {
        /// <summary>Initializes safe-area listener on geometry updates.</summary>
        public SafeAreaContainer()
        {
            RegisterCallback<AttachToPanelEvent>(_ => ApplySafeArea());
            RegisterCallback<GeometryChangedEvent>(_ => ApplySafeArea());
        }

        /// <summary>Applies normalized Screen.safeArea insets onto this element's padding.</summary>
        public void ApplySafeArea()
        {
            if (panel == null || Screen.width <= 0 || Screen.height <= 0)
            {
                return;
            }

            Rect safe = Screen.safeArea;
            float left = safe.xMin;
            float right = Screen.width - safe.xMax;
            float top = Screen.height - safe.yMax;
            float bottom = safe.yMin;

            float scaleX = resolvedStyle.width > 1f ? resolvedStyle.width / Screen.width : 1f;
            float scaleY = resolvedStyle.height > 1f ? resolvedStyle.height / Screen.height : 1f;

            style.paddingLeft = left * scaleX;
            style.paddingRight = right * scaleX;
            style.paddingTop = top * scaleY;
            style.paddingBottom = bottom * scaleY;
        }
    }
}

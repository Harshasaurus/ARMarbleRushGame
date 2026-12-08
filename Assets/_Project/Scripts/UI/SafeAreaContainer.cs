using UnityEngine;
using UnityEngine.UIElements;

namespace MarbleCraft.UI
{
    /// <summary>UI Toolkit root container that dynamically applies Screen.safeArea margins across mobile cutouts.</summary>
    [UxmlElement]
    public sealed partial class SafeAreaContainer : VisualElement
    {
        /// <summary>Initializes safe-area listener and ensures full-screen flex bounds.</summary>
        public SafeAreaContainer()
        {
            style.width = Length.Percent(100);
            style.height = Length.Percent(100);
            style.flexGrow = 1f;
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
            float left = Mathf.Max(0f, safe.xMin);
            float right = Mathf.Max(0f, Screen.width - safe.xMax);
            float top = Mathf.Max(0f, Screen.height - safe.yMax);
            float bottom = Mathf.Max(0f, safe.yMin);

            float rw = resolvedStyle.width;
            float rh = resolvedStyle.height;
            float scaleX = float.IsFinite(rw) && rw > 10f ? rw / Screen.width : 1f;
            float scaleY = float.IsFinite(rh) && rh > 10f ? rh / Screen.height : 1f;

            style.paddingLeft = left * scaleX;
            style.paddingRight = right * scaleX;
            style.paddingTop = top * scaleY;
            style.paddingBottom = bottom * scaleY;
        }
    }
}

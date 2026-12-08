using UnityEngine;
using UnityEngine.UI;

namespace Flameworks.Runtime.UI
{
    [RequireComponent(typeof(ScrollRect))]
    public class ScrollToCenter : MonoBehaviour
    {
        public ScrollRect scrollRect;

        /// <summary>
        /// Call this to center `target` inside the scrollRect’s viewport.
        /// </summary>
        public void CenterOn(RectTransform target)
        {
            Canvas.ForceUpdateCanvases();
        
            RectTransform content = scrollRect.content;
            RectTransform viewport = scrollRect.viewport;
            if (viewport == null)
                viewport = scrollRect.transform as RectTransform;
        
            // Get the positions of viewport and target in world space
            Vector3[] viewportCorners = new Vector3[4];
            viewport.GetWorldCorners(viewportCorners);
            Vector3 viewportCenter = (viewportCorners[0] + viewportCorners[2]) * 0.5f;
        
            Vector3[] targetCorners = new Vector3[4];
            target.GetWorldCorners(targetCorners);
            Vector3 targetCenter = (targetCorners[0] + targetCorners[2]) * 0.5f;
        
            // Calculate offset needed
            Vector3 offset = targetCenter - viewportCenter;
        
            // Convert offset to content's local space
            Vector3 localOffset = content.InverseTransformVector(offset);
        
            // Start with current position
            Vector2 newPosition = content.anchoredPosition;
            
            // Only modify axes that are enabled for scrolling
            if (scrollRect.horizontal)
            {
                newPosition.x -= localOffset.x;
                
                // Apply bounds for horizontal scrolling
                float contentWidth = content.rect.width;
                float viewportWidth = viewport.rect.width;
                if (contentWidth > viewportWidth)
                {
                    float maxHorizontalScroll = 0;
                    float minHorizontalScroll = -(contentWidth - viewportWidth);
                    newPosition.x = Mathf.Clamp(newPosition.x, minHorizontalScroll, maxHorizontalScroll);
                }
            }
        
            if (scrollRect.vertical)
            {
                newPosition.y -= localOffset.y;
                
                // Apply bounds for vertical scrolling
                float contentHeight = content.rect.height;
                float viewportHeight = viewport.rect.height;
                if (contentHeight > viewportHeight)
                {
                    float maxVerticalScroll = 0;
                    float minVerticalScroll = -(contentHeight - viewportHeight);
                    newPosition.y = Mathf.Clamp(newPosition.y, minVerticalScroll, maxVerticalScroll);
                }
            }
        
            content.anchoredPosition = newPosition;
        }
    }
}
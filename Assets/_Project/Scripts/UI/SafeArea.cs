using UnityEngine;

namespace BlackZone
{

    /// <summary>Keeps a RectTransform inside Screen.safeArea (notches, rounded corners, home bar).</summary>
    public sealed class SafeArea : MonoBehaviour
    {
        Rect applied;
        Vector2Int screen;

        void Update()
        {
            Rect sa = Screen.safeArea;
            if (sa == applied && screen.x == Screen.width && screen.y == Screen.height) return;
            applied = sa;
            screen = new Vector2Int(Screen.width, Screen.height);
            var rt = (RectTransform)transform;
            rt.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
            rt.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}

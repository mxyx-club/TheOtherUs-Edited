#nullable enable

namespace TheOtherRoles.Modules.UI;

public class ScrollCuller : MonoBehaviour
{
    static ScrollCuller() => ClassInjector.RegisterTypeInIl2Cpp<ScrollCuller>();

    private Transform inner = null!;
    private float viewHeight;
    private List<(GameObject obj, float top, float bottom)> entries = new();

    public float MinVisibleRatio = 0.62f;

    public void AddEntry(GameObject obj, float top, float bottom)
    {
        if (obj != null) entries.Add((obj, top, bottom));
    }

    public void Setup(Transform inner, float viewHeight, List<(GameObject obj, float top, float bottom)> entries)
    {
        this.inner = inner;
        this.viewHeight = viewHeight;
        this.entries = entries;
    }

    public void LateUpdate()
    {
        if (inner == null || entries.Count == 0) return;

        var scrollY = inner.localPosition.y;

        var halfH = viewHeight * 0.5f;

        foreach (var (obj, top, bottom) in entries)
        {
            if (obj == null) continue;

            var visTop = top + scrollY;
            var visBottom = bottom + scrollY;

            var height = Mathf.Max(0.0001f, visTop - visBottom);
            var visibleTop = Mathf.Min(visTop, halfH);
            var visibleBottom = Mathf.Max(visBottom, -halfH);
            var visibleRatio = Mathf.Max(0f, visibleTop - visibleBottom) / height;

            obj.SetActive(visibleRatio >= MinVisibleRatio);
        }
    }
}

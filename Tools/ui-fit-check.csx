var sb = new System.Text.StringBuilder();
float W = UnityEngine.Screen.width, H = UnityEngine.Screen.height;
var cs = new UnityEngine.Vector3[4];
int n = 0, seen = 0;
foreach (var g in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Graphic>(UnityEngine.FindObjectsSortMode.None))
{
    if (!g.isActiveAndEnabled || g.canvas == null || g.canvas.renderMode != UnityEngine.RenderMode.ScreenSpaceOverlay) continue;
    bool text = g is UnityEngine.UI.Text;
    if (!text && g.GetComponent<UnityEngine.UI.Button>() == null) continue;
    if (g.GetComponentInParent<UnityEngine.UI.ScrollRect>() != null || g.GetComponentInParent<UnityEngine.UI.RectMask2D>() != null || g.GetComponentInParent<UnityEngine.UI.Mask>() != null) continue;
    if (g.color.a < 0.05f) continue;
    bool hidden = false, marker = false;
    for (var t = g.transform; t != null; t = t.parent)
    {
        var cg = t.GetComponent<UnityEngine.CanvasGroup>();
        if (cg != null && cg.alpha < 0.05f) hidden = true;
        if (t.name == "Markers") marker = true;
        if (t.localScale.x < 0.01f) hidden = true;
    }
    if (hidden || marker) continue;
    g.rectTransform.GetWorldCorners(cs);
    float x0 = cs[0].x, y0 = cs[0].y, x1 = cs[2].x, y1 = cs[2].y;
    if (text)
    {
        var tx = (UnityEngine.UI.Text)g;
        if (string.IsNullOrEmpty(tx.text)) continue;
        // the drawn glyphs, not the label's box (boxes are often stretched wider than their words)
        float s = g.canvas.scaleFactor, pw = UnityEngine.Mathf.Min(tx.preferredWidth * s, x1 - x0), cx = (x0 + x1) / 2;
        if (tx.horizontalOverflow == UnityEngine.HorizontalWrapMode.Overflow) pw = tx.preferredWidth * s;
        var a = tx.alignment;
        bool left = a == UnityEngine.TextAnchor.UpperLeft || a == UnityEngine.TextAnchor.MiddleLeft || a == UnityEngine.TextAnchor.LowerLeft;
        bool right = a == UnityEngine.TextAnchor.UpperRight || a == UnityEngine.TextAnchor.MiddleRight || a == UnityEngine.TextAnchor.LowerRight;
        if (left) x1 = x0 + pw; else if (right) x0 = x1 - pw; else { x0 = cx - pw / 2; x1 = cx + pw / 2; }
    }
    if (x1 - x0 < 1 || y1 - y0 < 1) continue;
    seen++;
    if (x0 < -1.5f || y0 < -1.5f || x1 > W + 1.5f || y1 > H + 1.5f)
    {
        n++;
        if (n <= 6)
        {
            string p = g.name; var q = g.transform.parent; int d = 0;
            while (q != null && d++ < 5) { p = q.name + "/" + p; q = q.parent; }
            sb.Append(" | " + p + (text ? " '" + ((UnityEngine.UI.Text)g).text.Replace("\n", " ").Substring(0, System.Math.Min(24, ((UnityEngine.UI.Text)g).text.Length)) + "'" : "") + " x " + (int)x0 + ".." + (int)x1 + " y " + (int)y0 + ".." + (int)y1);
        }
    }
}
var cv = UnityEngine.Object.FindFirstObjectByType<Ironhorse.Game.CanvasFit>();
string res = (int)W + "x" + (int)H + " canvas " + (int)(W / cv.GetComponent<UnityEngine.Canvas>().scaleFactor) + "x" + (int)(H / cv.GetComponent<UnityEngine.Canvas>().scaleFactor) + " checked " + seen + " off-screen " + n + sb;

// App Store screenshot: renders the game camera plus all overlay UI offscreen at an exact size (the
// Editor Game view cannot), with the world-anchored bubbles hidden. Run in Play mode via
//   unity command script eval --result-only "$(sed "s/__W__/2868/; s/__H__/1320/; s/__HUD__/true/; s#__OUT__#/abs/out.png#" Tools/store-shot.cs)"
// iPhone 6.9": 2868x1320; iPad 13": 2752x2064. __HUD__ false renders the world alone (no HUD, boards or popups), for
// captioned store shots and key art: then Tools/store-compose.py.
int W = __W__, H = __H__;
bool hud = __HUD__;
var cam = Ironhorse.Game.CameraRig.Instance.Cam;
var rt = new UnityEngine.RenderTexture(W, H, 24, UnityEngine.RenderTextureFormat.ARGB32, UnityEngine.RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
var mk = UnityEngine.GameObject.Find("Markers"); if (mk != null) mk.SetActive(false);
var changed = new System.Collections.Generic.List<UnityEngine.Canvas>();
var scales = new System.Collections.Generic.Dictionary<UnityEngine.UI.CanvasScaler, float>();
var hidden = new System.Collections.Generic.List<UnityEngine.Canvas>();
foreach (var c in UnityEngine.Object.FindObjectsByType<UnityEngine.Canvas>(UnityEngine.FindObjectsSortMode.None))
    if (c.isRootCanvas && c.renderMode == UnityEngine.RenderMode.ScreenSpaceOverlay && c.gameObject.activeInHierarchy)
    {
        if (!hud) { c.enabled = false; hidden.Add(c); continue; }
        c.renderMode = UnityEngine.RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = cam.nearClipPlane + 0.2f; changed.Add(c);
        // the interface at the picture's size, not the Editor window's (CanvasFit puts it back)
        var fit = c.GetComponent<UnityEngine.UI.CanvasScaler>();
        if (fit != null) { scales[fit] = fit.scaleFactor; fit.scaleFactor = c.scaleFactor = (float)Ironhorse.Core.UiFit.Scale(W, H); }
    }
var prev = cam.targetTexture;
cam.targetTexture = rt;
UnityEngine.Canvas.ForceUpdateCanvases();
cam.Render();
UnityEngine.Canvas.ForceUpdateCanvases();
cam.Render();
var prevActive = UnityEngine.RenderTexture.active;
UnityEngine.RenderTexture.active = rt;
var tex = new UnityEngine.Texture2D(W, H, UnityEngine.TextureFormat.RGB24, false);
tex.ReadPixels(new UnityEngine.Rect(0, 0, W, H), 0, 0);
tex.Apply();
UnityEngine.RenderTexture.active = prevActive;
cam.targetTexture = prev;
foreach (var c in changed) { c.renderMode = UnityEngine.RenderMode.ScreenSpaceOverlay; }
foreach (var k in scales) { k.Key.scaleFactor = k.Value; k.Key.GetComponent<UnityEngine.Canvas>().scaleFactor = k.Value; }
foreach (var c in hidden) c.enabled = true;
System.IO.File.WriteAllBytes("__OUT__", tex.EncodeToPNG());
rt.Release();
if (mk != null) mk.SetActive(true);
return W + "x" + H;

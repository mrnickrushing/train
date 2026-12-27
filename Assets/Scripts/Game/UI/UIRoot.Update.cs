using System;
using System.Collections;
using Ironhorse.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace Ironhorse.Game
{
    /// <summary>
    /// A newer version in the store. The stats server knows the versions (LATEST_ and REQUIRED_ in Tools/ridership/wrangler.toml); the game
    /// asks at launch and on return. Normally it offers the update, with a Later button, at most once a day. Below the required
    /// version the page stays until the game is updated. Without an answer (offline) the game just plays.
    /// </summary>
    public sealed partial class UIRoot
    {
        const string UpdateLaterPref = "update.later", AppleAppUrl = "https://apps.apple.com/app/id6830036020";
        GameObject _mustUpdate;
        bool _askingVersion, _updateQueued;

#pragma warning disable 0649
        [Serializable] sealed class StoreVersion { public string latest; public string required; }
        [Serializable] sealed class StoreVersions { public StoreVersion ios; public StoreVersion android; }
#pragma warning restore 0649

        public void CheckForUpdate() { if (!Application.isEditor && !_askingVersion) StartCoroutine(AskVersion()); }

        IEnumerator AskVersion()
        {
            _askingVersion = true;
            StoreVersions all = null;
            using (var req = UnityWebRequest.Get(Ridership.Endpoint + "/v1/version"))
            {
                req.timeout = 15;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                    try { all = JsonUtility.FromJson<StoreVersions>(req.downloadHandler.text); } catch (Exception) { }
            }
            _askingVersion = false;
            var v = all == null ? null : Application.platform == RuntimePlatform.Android ? all.android : all.ios;
            if (v != null) StoreHas(v.latest, v.required);
        }

        /// <summary>The server's answer.</summary>
        public void StoreHas(string latest, string required)
        {
            var need = AppUpdate.Need(Application.version, latest, required);
            if (need != UpdateNeed.Must && _mustUpdate != null) Destroy(_mustUpdate);
            if (need == UpdateNeed.Must && _mustUpdate == null) _mustUpdate = UpdatePage(null);
            string today = latest + "@" + DateTime.Now.ToString("yyyy-MM-dd");
            if (need != UpdateNeed.Offer || _updateQueued || PlayerPrefs.GetString(UpdateLaterPref, "") == today) return;
            _updateQueued = true;
            _welcome.Enqueue(() =>
            {
                _updateQueued = false;
                if (!S.State.settings.tutorialDone) return; // not over the first-launch guide
                PlayerPrefs.SetString(UpdateLaterPref, today);
                PlayerPrefs.Save();
                _welcomeCard = UpdatePage(() => { Destroy(_welcomeCard); _welcomeCard = null; });
            });
        }

        /// <summary>The page over the game's key art. Without <paramref name="later"/> it covers everything and has no way out but the store.</summary>
        GameObject UpdatePage(Action later)
        {
            bool must = later == null;
            AudioManager.Play(Sfx.Bell);
            var dim = UIKit.Panel(must ? _canvas.transform : _popupLayer, Color.black, "Update"); // the last on the canvas: above celebrations too
            dim.sprite = null;
            UIKit.Stretch(dim.gameObject);
            dim.gameObject.AddComponent<FadeIn>();
            var photo = Photo(dim.transform, Resources.Load<Texture2D>("UI/LoadingArt"), -1, -1);
            photo.sprite = null;
            UIKit.Stretch(photo.gameObject);
            Overlay(photo.transform, Fade(false), new Color(0.03f, 0.05f, 0.09f, 0.94f));
            Overlay(photo.transform, Fade(true), new Color(0.03f, 0.05f, 0.09f, 0.7f));
            var safe = UIKit.Node("Safe", dim.transform);
            UIKit.Stretch(safe);
            safe.AddComponent<SafeArea>();
            var col = VBox(safe.transform, 20, 0, TextAnchor.MiddleLeft);
            UIKit.Anchor(col, new Vector2(0, 0), new Vector2(0, 1), new Vector2(90, 60), new Vector2(1130, -60));
            T(col.transform, must ? "Update needed" : "Update available", 38, Color.white, TextAnchor.MiddleLeft, true, UIKit.Heading);
            T1(col.transform, must ? "Time for a New Engine" : "A New Version Is In", 96, BGold, TextAnchor.MiddleLeft, true);
            T(col.transform, must
                ? "This version of Ironhorse Frontier can't run any longer. Get the new one from " + StoreWord + " and carry on where you left off."
                : "Get the newest Ironhorse Frontier from " + StoreWord + ". Your railroad stays just as it is.", 38, Color.white, TextAnchor.UpperLeft, true, UIKit.Heading);
            var row = HBox(col.transform, 18, 0, TextAnchor.MiddleLeft, -1, 120);
            Big(row.transform, "Update", UIKit.Green, () => OpenStorePage(AppleAppUrl), 380, 104, true, 50);
            if (!must) Big(row.transform, "Later", UIKit.WoodLight, () => later(), 220, 104, true, 38);
            return dim.gameObject;
        }
    }
}

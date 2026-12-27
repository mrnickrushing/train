using UnityEngine;

namespace Ironhorse.Game
{
    /// <summary>
    /// Deep links: ironhorse://christmas opens the Christmas board (the App Store in-app event card links here),
    /// ironhorse://christmas/advent|wishes|market a tab of it, ironhorse://shop the shop, ironhorse://story[/pass|shop|rank] the story season, ironhorse://apple-mail the
    /// browser coming back from Sign in with Apple on Android (AppleAccount). The scheme is registered
    /// for iOS and Android in ProjectSetup. Links wait in the welcome queue, so they open after the away card.
    /// </summary>
    public sealed partial class UIRoot
    {
        public const string LinkScheme = "ironhorse";

        static string _coldLink;

        void ListenForLinks()
        {
            Application.deepLinkActivated += OnDeepLink;
            // Cold start from a link. The address stays the same when the scene is built again (a charter, another railroad).
            if (string.IsNullOrEmpty(Application.absoluteURL) || Application.absoluteURL == _coldLink) return;
            _coldLink = Application.absoluteURL;
            OnDeepLink(_coldLink);
        }

        void OnDestroy() { Application.deepLinkActivated -= OnDeepLink; }

        public void OnDeepLink(string url)
        {
            _coldLink = url; // the scene built again must not open it a second time
            var parts = ParseLink(url);
            if (parts == null) return;
            string tab = parts.Length > 1 ? parts[1] : null;
            switch (parts[0])
            {
                case "christmas":
                    if (tab != "advent" && tab != "wishes" && tab != "market") tab = null;
                    _welcome.Enqueue(() => { if (S.State.settings.tutorialDone) OpenChristmas(tab); });
                    break;
                case "apple-mail":
                    AppleAccount.MailLink(url);
                    break;
                case "story":
                    _welcome.Enqueue(() => { if (S.StoryActive) OpenStory(tab == "pass" || tab == "shop" || tab == "rank" ? tab : "overview"); });
                    break;
                case "shop":
                    _welcome.Enqueue(() => { if (S.State.settings.tutorialDone) OpenShop(); });
                    break;
            }
        }

        /// <summary>"ironhorse://christmas/market?x" -> ["christmas", "market"]; null for other schemes.</summary>
        public static string[] ParseLink(string url)
        {
            if (string.IsNullOrEmpty(url)) return null;
            string prefix = LinkScheme + "://";
            url = url.Trim();
            if (!url.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase)) return null;
            string path = url.Substring(prefix.Length);
            int q = path.IndexOfAny(new[] { '?', '#' });
            if (q >= 0) path = path.Substring(0, q);
            var parts = path.ToLowerInvariant().Split(new[] { '/' }, System.StringSplitOptions.RemoveEmptyEntries);
            return parts.Length > 0 ? parts : null;
        }
    }
}

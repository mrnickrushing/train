using UnityEngine;

namespace Ironhorse.Game
{
    /// <summary>
    /// Telling a friend about the game. The Settings row opens the phone's own share sheet (Messages, Mail, social
    /// apps) holding one line about the player's town and the game's store link. Nothing is sent by the game itself
    /// and nothing is rewarded for it: the player picks the app and the person, or closes the sheet.
    /// </summary>
    public sealed partial class UIRoot
    {
        public const string AppStorePage = "https://apps.apple.com/app/id6830036020";

        /// <summary>The store page a friend should land on, for the platform this copy runs on.</summary>
        public static string SharePage(bool android) { return android ? PlayWebUrl : AppStorePage; }

        /// <summary>The line that goes with the link. A town still carrying no name of its own is left out.</summary>
        public static string ShareLine(string town)
        {
            town = town == null ? "" : town.Trim();
            return town.Length > 0
                ? "I'm running the railroad out of " + town + " in Ironhorse Frontier. Come lay some track of your own."
                : "I'm building a railroad in Ironhorse Frontier. Come lay some track of your own.";
        }

#if UNITY_IOS && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void IHShareInvite(string message, string link);
#endif

        /// <summary>Open the share sheet (the Settings row).</summary>
        /// <summary>Settings: an email to the studio about the railroad, with the version, phone and system set out under
        /// the space for the player's own words.</summary>
        void WriteTheRailroad()
        {
            Ridership.Clip("setting", "feedback:open");
            string waybill = "\r\n\r\n\r\n---\r\nIronhorse Frontier " + Application.version + "\r\nPhone: " + SystemInfo.deviceModel + "\r\nSystem: " + SystemInfo.operatingSystem;
            Application.OpenURL("mailto:nickrushing@rushingtechnologies.com?subject=" + System.Uri.EscapeDataString("Ironhorse Frontier feedback") + "&body=" + System.Uri.EscapeDataString(waybill));
        }

        void ShareNow()
        {
            string line = ShareLine(S.State.townName);
            Ridership.Clip("share.open");
#if UNITY_IOS && !UNITY_EDITOR
            IHShareInvite(line, SharePage(false));
#elif UNITY_ANDROID && !UNITY_EDITOR
            if (!AndroidShare(line + "\n" + SharePage(true))) Toast("Sharing isn't available on this device", true);
#else
            GUIUtility.systemCopyBuffer = line + "\n" + SharePage(Application.platform == RuntimePlatform.Android);
            Toast("Invitation copied", true);
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        /// <summary>Android's chooser with the invitation as plain text; false when no app can take it.</summary>
        static bool AndroidShare(string text)
        {
            try
            {
                using (var activity = Activity())
                using (var send = new AndroidJavaObject("android.content.Intent", "android.intent.action.SEND"))
                using (var intents = new AndroidJavaClass("android.content.Intent"))
                {
                    send.Call<AndroidJavaObject>("setType", "text/plain").Dispose();
                    send.Call<AndroidJavaObject>("putExtra", "android.intent.extra.TEXT", text).Dispose();
                    using (var chooser = intents.CallStatic<AndroidJavaObject>("createChooser", send, "Tell a friend"))
                        activity.Call("startActivity", chooser);
                }
                return true;
            }
            catch (System.Exception e) { Debug.LogWarning("[Ironhorse] share: " + e.Message); return false; }
        }
#endif
    }
}

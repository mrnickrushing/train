using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using Ironhorse.Core;
using UnityEngine;

namespace Ironhorse.Game
{
    /// <summary>
    /// The railroad's copy in the player's own iCloud (key-value storage, Plugins/iOS/IronhorseStrongbox.mm), so it
    /// follows them to a new iPhone or iPad. Written after a save at most once a minute and whenever the game goes to the
    /// background.
    ///
    /// Each copy carries a stamp (device + a counter). The device remembers the stamp of the last copy it wrote or chose
    /// (<c>KnownPref</c>). A copy in iCloud with any other stamp was written by another device since: it is never written
    /// over. A new install takes it by itself; otherwise the player is asked (<see cref="Offer"/>, also from Settings until
    /// answered), and nothing is written to iCloud until they answer. iCloud can deliver a copy late (after launch), so
    /// the check is made again before every write. Erasing the railroad empties iCloud too, or later if iCloud is
    /// unavailable then. iCloud key-value storage has no compare-and-swap: two devices saving within the same moment can
    /// still both write, and the later one stands. Only on iPhone and iPad; elsewhere every call does nothing.
    /// </summary>
    public static class Strongbox
    {
        const string Key = "ironhorse.railroad";
        const string KnownPref = "ih.cloud.known", EmptyOwedPref = "ih.cloud.erase", CounterPref = "ih.cloud.counter";
        const float PutEvery = 60f;

        [Serializable]
        public sealed class Crate
        {
            public string stamp;        // device + counter: which write this is
            public double savedAt;      // the game's clock when it was written
            public int level, trains;
            public string townName;
            public string data;         // the save's JSON, gzipped, base64
        }

        /// <summary>A railroad from another device, waiting for the player's answer.</summary>
        public static Crate Offer;
        static bool _offerShown;
        static float _lastPutAt = -999;

        static bool Here { get { return Application.platform == RuntimePlatform.IPhonePlayer; } }
        public static bool Ready { get { return Here && IHBoxReady(); } }
        static string Known { get { return PlayerPrefs.GetString(KnownPref, ""); } }
        static void Know(string stamp) { PlayerPrefs.SetString(KnownPref, stamp ?? ""); PlayerPrefs.Save(); }

        /// <summary>An offer that hasn't been put in front of the player yet (GameRoot asks every few seconds).</summary>
        public static Crate TakeNewOffer()
        {
            if (Offer == null || _offerShown) return null;
            _offerShown = true;
            return Offer;
        }

        /// <summary>At launch: the railroad to play. A fresh game takes the iCloud copy; otherwise a copy written by
        /// another device is left in <see cref="Offer"/>.</summary>
        public static GameState Choose(GameState local, bool fresh, out Crate adopted)
        {
            adopted = null;
            if (!Ready) return local;
            PayEmptyOwed();
            var crate = Read();
            if (crate == null) return local;
            // No railroad here (new install, or the local save is gone): the iCloud copy, even one this device wrote.
            if (fresh) { var mine = Open(crate); if (mine != null) { adopted = crate; return mine; } return local; }
            if (crate.stamp == Known || Open(crate) == null) return local;
            Offer = crate; _offerShown = false;
            return local;
        }

        /// <summary>The iCloud copy is now the railroad saved here: from now on it counts as seen.</summary>
        public static void Accepted(Crate crate) { if (crate != null) { Know(crate.stamp); if (Offer == crate) Offer = null; } }

        /// <summary>After a save: the copy in iCloud, at most once a minute unless <paramref name="now"/>. False when it
        /// wasn't written (no iCloud, a choice waiting, or a newer copy from another device found).</summary>
        public static bool Put(GameState s, bool now)
        {
            if (!Ready || Offer != null || s == null) return false;
            if (!now && Time.unscaledTime - _lastPutAt < PutEvery) return false;
            _lastPutAt = Time.unscaledTime;
            PayEmptyOwed();
            var there = Read();
            if (there != null && there.stamp != Known && Open(there) != null) { Offer = there; _offerShown = false; return false; }
            return Write(s);
        }

        static bool Write(GameState s)
        {
            try
            {
                int n = PlayerPrefs.GetInt(CounterPref, 0) + 1;
                PlayerPrefs.SetInt(CounterPref, n);
                var crate = new Crate { stamp = SystemInfo.deviceUniqueIdentifier + "#" + n, savedAt = s.lastSavedAt, level = s.level, trains = s.trains.Count, townName = s.townName, data = Pack(JsonUtility.ToJson(s)) };
                if (!IHBoxPut(Key, JsonUtility.ToJson(crate))) return false;
                Know(crate.stamp);
                return true;
            }
            catch (Exception e) { Debug.LogWarning("iCloud save: " + e.Message); return false; }
        }

        /// <summary>The player kept the railroad here over <paramref name="offered"/>. If iCloud changed again while they
        /// were deciding, the newer copy is offered instead and nothing is written.</summary>
        public static bool KeepHere(GameState s, Crate offered)
        {
            var there = Read();
            if (there != null && offered != null && there.stamp != offered.stamp && there.stamp != Known) { Offer = there; _offerShown = false; return false; }
            Offer = null;
            return Ready && s != null && Write(s);
        }

        /// <summary>The player chose the copy they were shown. Null (with the offer brought up to date) if iCloud has changed
        /// since, or the copy is gone or unreadable; it is marked seen only once it is saved here (<see cref="Accepted"/>).</summary>
        public static GameState Take(Crate offered, out string why)
        {
            why = null;
            var there = Read();
            if (there == null) { Offer = null; why = "That iCloud railroad is no longer there"; return null; }
            if (there.stamp != offered.stamp) { Offer = there; _offerShown = false; why = "iCloud changed while you were choosing: have a look at the newer copy"; return null; }
            var state = Open(there);
            if (state == null) { why = "That iCloud copy couldn't be read. Try again from Settings"; _offerShown = false; }
            return state;
        }

        /// <summary>Settings: show the waiting choice again.</summary>
        public static void AskAgain() { _offerShown = false; }

        /// <summary>Erase: the iCloud copy goes too (later, if iCloud can't be reached now).</summary>
        public static void Empty()
        {
            Offer = null;
            // Only this device's own copy is removed: the stamp it last wrote or chose. A copy another device wrote since
            // (or another iCloud account's) is left alone.
            if (Known.Length > 0) { PlayerPrefs.SetString(EmptyOwedPref, Known); PlayerPrefs.Save(); }
            Know("");
            PayEmptyOwed();
        }

        static void PayEmptyOwed()
        {
            string owed = PlayerPrefs.GetString(EmptyOwedPref, "");
            if (owed.Length == 0 || !Ready) return;
            var there = Read();
            if (there != null && there.stamp == owed && !IHBoxDrop(Key)) return;   // tried again next time
            PlayerPrefs.DeleteKey(EmptyOwedPref);
            PlayerPrefs.Save();
        }

        public static GameState Open(Crate crate)
        {
            try
            {
                if (crate == null || string.IsNullOrEmpty(crate.data)) return null;
                var s = JsonUtility.FromJson<GameState>(Unpack(crate.data));
                return s != null && s.trains != null && s.trains.Count > 0 ? s : null;
            }
            catch (Exception) { return null; }
        }

        static Crate Read()
        {
            try
            {
                string raw = IHBoxGet(Key);
                var c = string.IsNullOrEmpty(raw) ? null : JsonUtility.FromJson<Crate>(raw);
                return c != null && !string.IsNullOrEmpty(c.stamp) ? c : null;
            }
            catch (Exception) { return null; }
        }

        static string Pack(string json)
        {
            using (var mem = new MemoryStream())
            {
                using (var gz = new GZipStream(mem, System.IO.Compression.CompressionLevel.Optimal, true)) { var b = Encoding.UTF8.GetBytes(json); gz.Write(b, 0, b.Length); }
                return Convert.ToBase64String(mem.ToArray());
            }
        }

        static string Unpack(string data)
        {
            using (var gz = new GZipStream(new MemoryStream(Convert.FromBase64String(data)), CompressionMode.Decompress))
            using (var read = new StreamReader(gz, Encoding.UTF8)) return read.ReadToEnd();
        }

#if UNITY_IOS && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern bool IHBoxReady();
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern bool IHBoxPut(string key, string value);
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern string IHBoxGet(string key);
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern bool IHBoxDrop(string key);
#else
        static bool IHBoxReady() { return false; }
        static bool IHBoxPut(string key, string value) { return false; }
        static string IHBoxGet(string key) { return null; }
        static bool IHBoxDrop(string key) { return false; }
#endif
    }
}

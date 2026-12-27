using System;

namespace Ironhorse.Core
{
    public enum UpdateNeed { None, Offer, Must }

    /// <summary>Whether this copy of the game is behind the store's. Anything unreadable counts as up to date: a bad answer never locks a player out.</summary>
    public static class AppUpdate
    {
        public static UpdateNeed Need(string mine, string latest, string required)
        {
            Version m = Read(mine), l = Read(latest), r = Read(required);
            if (m == null || l == null || m >= l) return UpdateNeed.None;
            return r != null && m < r && r <= l ? UpdateNeed.Must : UpdateNeed.Offer; // a version the store doesn't have can't be demanded
        }

        static Version Read(string s) { return Version.TryParse(s, out var v) ? new Version(v.Major, v.Minor, Math.Max(0, v.Build)) : null; } // 2.5 and 2.5.0 are the same
    }
}

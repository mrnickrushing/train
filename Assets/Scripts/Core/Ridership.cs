using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Ironhorse.Core
{
    /// <summary>One play-statistics event waiting to be sent (see <see cref="RidershipLog"/>).</summary>
    [Serializable]
    public sealed class PlayEvent
    {
        public string name;
        public long at;          // unix seconds
        public int level;
        public double minutes = -1; // play.time only
        public string detail;
    }

    [Serializable]
    sealed class PlayEventList { public List<PlayEvent> items = new List<PlayEvent>(); }

    /// <summary>
    /// The anonymous play statistics the game reports (Tools/ridership): when a session starts, how long it was
    /// played, levels, the first-launch guide, purchases, adverts and charters. This class only keeps the queue
    /// and decides what to record; the game sends it (Game/Platform/Ridership.cs). Play time is recorded in
    /// stretches: up to each send, and up to each time the app goes to the background.
    /// </summary>
    public sealed class RidershipLog
    {
        /// <summary>The oldest events are dropped beyond this (a phone offline for days).</summary>
        public const int MaxQueued = 300;
        public const int BatchSize = 50;
        /// <summary>Back after this long in the background counts as a new session.</summary>
        public const double NewSessionGap = 300;

        public readonly List<PlayEvent> Queue = new List<PlayEvent>();
        double _activeSince = -1;
        double _pausedAt = -1;

        public bool Started { get { return _activeSince >= 0 || _pausedAt >= 0; } }

        public void Add(string name, double now, int level, string detail = null, double minutes = -1)
        {
            Queue.Add(new PlayEvent { name = name, at = (long)Math.Floor(now), level = level, detail = detail, minutes = minutes });
            if (Queue.Count > MaxQueued) Queue.RemoveRange(0, Queue.Count - MaxQueued);
        }

        /// <summary>The game opened. <paramref name="firstLaunch"/>: a brand-new railroad on this device.</summary>
        public void Launch(double now, int level, bool firstLaunch)
        {
            Add("session.start", now, level, firstLaunch ? "new" : null);
            _activeSince = now;
            _pausedAt = -1;
        }

        /// <summary>Records the play time since the last stretch ended (before a send, or going to the background).</summary>
        public void Checkpoint(double now, int level)
        {
            if (_activeSince < 0) return;
            double minutes = (now - _activeSince) / 60.0;
            if (minutes >= 0.05) Add("play.time", now, level, null, Math.Min(Math.Round(minutes, 2), 1440));
            _activeSince = now;
        }

        public void Pause(double now, int level)
        {
            if (_activeSince < 0) return;
            Checkpoint(now, level);
            _activeSince = -1;
            _pausedAt = now;
        }

        public void Resume(double now, int level)
        {
            if (_activeSince >= 0) return;
            if (_pausedAt < 0 || now - _pausedAt >= NewSessionGap) Add("session.start", now, level);
            _activeSince = now;
            _pausedAt = -1;
        }

        /// <summary>Sharing was turned off: nothing more is kept or sent.</summary>
        public void Stop()
        {
            Queue.Clear();
            _activeSince = -1;
            _pausedAt = -1;
        }

        public List<PlayEvent> NextBatch()
        {
            return Queue.GetRange(0, Math.Min(BatchSize, Queue.Count));
        }

        /// <summary>The first <paramref name="count"/> events were stored by the server.</summary>
        public void Sent(int count)
        {
            Queue.RemoveRange(0, Math.Min(count, Queue.Count));
        }

        /// <summary>Squeezes free text into what the server keeps in <c>detail</c>: letters, digits and _ . : - only
        /// (anything else becomes _, runs of it one _), at most 64 characters; null when nothing is left.</summary>
        /// <summary>The events of a batch the server stored, taken off the queue one by one: any of them already gone
        /// (sharing turned off, the oldest dropped while the batch was on its way) is skipped, and nothing else is touched.</summary>
        public void Delivered(IList<PlayEvent> batch)
        {
            foreach (var e in batch) Queue.Remove(e);
        }

        public static string Gauge(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var sb = new StringBuilder(Math.Min(text.Length, 64));
            foreach (char c in text)
            {
                if (sb.Length >= 64) break;
                bool fits = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '.' || c == ':' || c == '-';
                if (fits) sb.Append(c);
                else if (sb.Length > 0 && sb[sb.Length - 1] != '_') sb.Append('_');
            }
            string s = sb.ToString().Trim('_');
            return s.Length > 0 ? s : null;
        }

        public static string BatchJson(string player, string os, string version, bool test, IList<PlayEvent> events)
        {
            var sb = new StringBuilder(256 + events.Count * 80);
            sb.Append("{\"player\":").Append(Quote(player))
              .Append(",\"os\":").Append(Quote(os))
              .Append(",\"version\":").Append(Quote(version))
              .Append(",\"test\":").Append(test ? 1 : 0)
              .Append(",\"events\":[");
            for (int i = 0; i < events.Count; i++)
            {
                var e = events[i];
                if (i > 0) sb.Append(',');
                sb.Append("{\"name\":").Append(Quote(e.name))
                  .Append(",\"at\":").Append(e.at.ToString(CultureInfo.InvariantCulture))
                  .Append(",\"level\":").Append(e.level.ToString(CultureInfo.InvariantCulture));
                if (e.minutes >= 0) sb.Append(",\"minutes\":").Append(e.minutes.ToString("0.##", CultureInfo.InvariantCulture));
                if (!string.IsNullOrEmpty(e.detail)) sb.Append(",\"detail\":").Append(Quote(e.detail));
                sb.Append('}');
            }
            return sb.Append("]}").ToString();
        }

        static string Quote(string s)
        {
            var sb = new StringBuilder(s.Length + 2).Append('"');
            foreach (char c in s ?? "")
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                else sb.Append(c);
            }
            return sb.Append('"').ToString();
        }

        /// <summary>The queue as text, kept on the device between launches so nothing is lost offline.</summary>
        public string SaveQueue(Func<object, string> toJson)
        {
            var list = new PlayEventList();
            list.items.AddRange(Queue);
            return toJson(list);
        }

        public void LoadQueue(string text, Func<string, Type, object> fromJson)
        {
            if (string.IsNullOrEmpty(text)) return;
            try
            {
                var list = fromJson(text, typeof(PlayEventList)) as PlayEventList;
                if (list?.items == null) return;
                Queue.InsertRange(0, list.items.FindAll(e => e != null && !string.IsNullOrEmpty(e.name)));
                if (Queue.Count > MaxQueued) Queue.RemoveRange(0, Queue.Count - MaxQueued);
            }
            catch (Exception) { /* a damaged queue is dropped */ }
        }
    }
}

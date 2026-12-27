using System;
using System.Collections.Generic;
using System.Linq;
using Ironhorse.Core;
using UnityEngine;
#if UNITY_IOS
using Unity.Notifications.iOS;
#endif
#if UNITY_ANDROID
using Unity.Notifications.Android;
#endif

namespace Ironhorse.Game
{
    /// <summary>
    /// Local reminder notifications, scheduled when the game goes to the background and cleared when it
    /// comes back: trains arriving, fuel topped up, production done, and a nudge after a day away.
    /// Permission is asked the first time the player dispatches a train (when a reminder makes sense).
    /// </summary>
    public static class Reminders
    {
        const string AskedKey = "notif.asked";
        const int MaxTrainAlerts = 6;

        public static bool Enabled { get { return G.Session != null && G.Session.State.settings.notifications; } }

        /// <summary>Asks for permission once (after the first dispatch): iOS, and Android 13+ (POST_NOTIFICATIONS).</summary>
        public static void AskOnce()
        {
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
            if (PlayerPrefs.GetInt(AskedKey, 0) == 1) return;
            PlayerPrefs.SetInt(AskedKey, 1);
            GameRoot.Instance.StartCoroutine(Ask());
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        const string Channel = "reminders";
        static bool _channel;

        /// <summary>The one notification channel (Android 8+ shows it in the app's notification settings).</summary>
        static void EnsureChannel()
        {
            if (_channel) return;
            _channel = true;
            AndroidNotificationCenter.RegisterNotificationChannel(new AndroidNotificationChannel(Channel, "Railroad reminders",
                "Trains arriving, goods ready, payday and the advent calendar.", Importance.Default));
        }

        static System.Collections.IEnumerator Ask()
        {
            EnsureChannel();
            var req = new PermissionRequest(); // Android 13+ shows the system prompt; older versions are granted already
            while (req.Status == PermissionStatus.RequestPending) yield return null;
            Ridership.Clip("notify.permit", req.Status == PermissionStatus.Allowed ? "yes" : "no");
        }
#endif

#if UNITY_IOS && !UNITY_EDITOR
        static System.Collections.IEnumerator Ask()
        {
            using (var req = new AuthorizationRequest(AuthorizationOption.Alert | AuthorizationOption.Badge | AuthorizationOption.Sound, false))
            {
                while (!req.IsFinished) yield return null;
                Ridership.Clip("notify.permit", req.Granted ? "yes" : "no");
            }
        }
#endif

        /// <summary>The batch of reminders whose tap was last counted: the phone keeps answering with the same tap.</summary>
        static string _heardBatch;

        /// <summary>Launch and resume: counts the game being opened by tapping one of its reminders. Each batch carries the
        /// moment it was scheduled, so one tap is counted once.</summary>
        public static void Whistled()
        {
#if UNITY_IOS && !UNITY_EDITOR
            GameRoot.Instance.StartCoroutine(Listen());
#elif UNITY_ANDROID && !UNITY_EDITOR
            string batch = null;
            try { var intent = AndroidNotificationCenter.GetLastNotificationIntent(); if (intent != null) batch = intent.Notification.IntentData; }
            catch (Exception) { }
            Heard(batch);
#endif
        }

        static void Heard(string batch)
        {
            if (string.IsNullOrEmpty(batch) || batch == _heardBatch) return;
            _heardBatch = batch;
            Ridership.Clip("notify.open");
        }

#if UNITY_IOS && !UNITY_EDITOR
        static System.Collections.IEnumerator Listen()
        {
            var op = iOSNotificationCenter.QueryLastRespondedNotification();
            yield return op;
            Heard(op.State == QueryLastRespondedNotificationState.HaveRespondedNotification && op.Notification != null ? op.Notification.Data : null);
        }
#endif

        /// <summary>Clears pending and delivered reminders and the app badge (on launch and resume).</summary>
        public static void Clear()
        {
#if UNITY_IOS && !UNITY_EDITOR
            iOSNotificationCenter.RemoveAllScheduledNotifications();
            iOSNotificationCenter.RemoveAllDeliveredNotifications();
            iOSNotificationCenter.ApplicationBadge = 0;
#elif UNITY_ANDROID && !UNITY_EDITOR
            AndroidNotificationCenter.CancelAllNotifications(); // scheduled and shown
#endif
        }

        /// <summary>Everything worth a reminder from now, as (seconds from now, title, body).</summary>
        public static List<(double secs, string title, string body)> Plan(GameSession s)
        {
            var list = new List<(double, string, string)>();
            double now = s.Now;
            foreach (var t in s.State.trains.Where(t => !t.IsIdle && t.arrivesAt > now + 30).OrderBy(t => t.arrivesAt).Take(MaxTrainAlerts))
            {
                var loco = GameDatabase.Locomotive(t.defId);
                var dest = GameDatabase.Destination(t.destinationId);
                string name = !string.IsNullOrEmpty(t.nickname) ? t.nickname : loco != null ? loco.Name : "Your train";
                list.Add((t.arrivesAt - now, name + " is back", dest != null ? "Home from " + dest.Name + " with a full load. Unload it at the station!" : "Unload its cargo at the station!"));
            }
            // Haulers: one alert per project, when the last load on the way gets there.
            foreach (var g in s.State.haulers.Where(h => !h.IsIdle && h.arrivesAt > now + 30).GroupBy(h => h.projectId)
                         .Select(g => g.OrderBy(h => h.arrivesAt).Last()).OrderBy(h => h.arrivesAt).Take(2))
            {
                var p = DepthContent.Project(g.projectId);
                if (p == null) continue;
                list.Add((g.arrivesAt - now, "Delivered to " + p.Name, "Your haulers dropped off their loads. Send the next batch to keep the crew building!"));
            }
            double fuel = s.FullFuelIn;
            if (fuel > 600) list.Add((fuel, "Fuel's topped up", "Your coal bunkers are full. Time to send the trains out!"));
            // The factory whose conveyor empties first (the legacy productionEndsAt field is always 0 now).
            var done = s.State.buildings.Where(b => b.queue.Count > 0 && b.queue[b.queue.Count - 1].endsAt > now + 60)
                .OrderBy(b => b.queue[b.queue.Count - 1].endsAt).FirstOrDefault();
            if (done != null)
            {
                var def = GameDatabase.Building(done.defId);
                list.Add((done.queue[done.queue.Count - 1].endsAt - now, (def != null ? def.Name : "Your workshop") + " is finished", "Fresh goods are ready to collect."));
            }
            // Payday: a nudge later today if it's unclaimed, otherwise tomorrow morning at 10.
            if (s.State.settings.tutorialDone)
            {
                double pay = s.CanClaimPayday ? Math.Min(3 * 3600, s.NextPaydayIn - 1800) : s.NextPaydayIn + 10 * 3600;
                int streak = s.PaydayStreak;
                if (pay > 600) list.Add((pay, "Payday in " + s.State.townName, streak > 1 ? "Your " + streak + "-day streak is on the line. Collect today's pay!" : "Your daily pay is waiting at the station."));
            }
            var tg = s.Telegram;
            if (tg != null && s.TelegramLeft(tg) > 45 * 60)
                list.Add((s.TelegramLeft(tg) - 30 * 60, "Telegram expiring!", GameSession.TelegramText(tg).Replace("in 2 hours", "in 30 minutes")));
            var rush = s.RushOrder;
            if (rush != null && s.TelegramLeft(rush) > 3 * 3600)
                list.Add((s.TelegramLeft(rush) - 2 * 3600, "Rush order ends at midnight", GameSession.RushText(rush)));
            // Things that run out or begin while the player is away.
            if (s.PeddlerHere && s.PeddlerLeft > 45 * 60)
                list.Add((s.PeddlerLeft - 30 * 60, "The peddler is packing up", "Half an hour left on the deals at the station."));
            foreach (var e in s.State.events.Where(e => s.Brewing(e) && s.BrewLeft(e) > 300 && (e.kind == MapEventKind.GoldStrike || e.kind == MapEventKind.Bandits)).Take(2))
            {
                var d = GameDatabase.Destination(e.destinationId);
                if (d == null) continue;
                list.Add((s.BrewLeft(e), e.kind == MapEventKind.GoldStrike ? "Gold strike at " + d.Name + "!" : "Bandits on the " + d.Name + " line",
                    e.kind == MapEventKind.GoldStrike ? "Every load from there is doubled while the rush lasts." : "Pay the posse or send your trains another way."));
            }
            var sp = s.SpecialToday;
            if (sp != null && s.SpecialStartsIn > 600)
                list.Add((s.SpecialStartsIn, "The Six O'Clock Special", "Loads from " + sp.Name + " are worth half as much again for the next two hours."));
            // The story season: the works' last batch, and a new chapter (told when it opens, but not before half past nine in the morning).
            if (s.StoryActive)
            {
                var jobs = s.State.story.jobs;
                if (jobs.Count > 0 && jobs[jobs.Count - 1].endsAt > now + 60)
                    list.Add((jobs[jobs.Count - 1].endsAt - now, s.StorySeason.WorksName + " is finished", "The goods for the story are ready to collect."));
                var next = s.NextStoryChapter;
                if (next != null)
                {
                    double opens = s.ChapterOpensIn(next), at = s.Now + s.UtcOffsetSeconds + opens;
                    opens += Math.Max(0, 9.5 * 3600 - (at - Math.Floor(at / 86400.0) * 86400.0));
                    list.Add((opens, "New chapter: " + next.Def.Name, next.CharacterName + " is waiting for you, and the leaderboard starts again from zero."));
                }
            }
            // Christmas: tomorrow's advent door, at 9 in the morning local time.
            if (s.ChristmasActive && s.ChristmasDay < Christmas.AdventDays)
            {
                double local = s.Now + s.UtcOffsetSeconds;
                double door = (Math.Floor(local / 86400.0) + 1) * 86400.0 + 9 * 3600 - local;
                list.Add((door, "Advent door " + (s.ChristmasDay + 1) + " is ready", s.ChristmasDay + 1 == Christmas.AdventDays ? "Merry Christmas! The biggest gift of the calendar is waiting." : "A new gift in the Christmas calendar. Open it before the day is out!"));
            }
            list.Add((24 * 3600, "The railhead is quiet", "Contracts are piling up on the board in " + s.State.townName + "."));
            return list;
        }

        /// <summary>Schedules the plan (on going to the background).</summary>
        public static void Schedule()
        {
#if UNITY_IOS && !UNITY_EDITOR
            Clear();
            if (!Enabled || G.Session == null) return;
            if (iOSNotificationCenter.GetNotificationSettings().AuthorizationStatus != AuthorizationStatus.Authorized) return;
            int i = 0;
            string batch = "ih" + DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            foreach (var (secs, title, body) in Plan(G.Session))
            {
                iOSNotificationCenter.ScheduleNotification(new iOSNotification
                {
                    Data = batch,
                    Identifier = "ironhorse." + (i++),
                    Title = title,
                    Body = body,
                    ShowInForeground = false,
                    ForegroundPresentationOption = PresentationOption.Alert | PresentationOption.Sound,
                    Trigger = new iOSNotificationTimeIntervalTrigger { TimeInterval = TimeSpan.FromSeconds(Math.Max(1, secs)), Repeats = false },
                });
            }
#elif UNITY_ANDROID && !UNITY_EDITOR
            Clear();
            if (!Enabled || G.Session == null) return;
            if (AndroidNotificationCenter.UserPermissionToPost != PermissionStatus.Allowed) return;
            EnsureChannel();
            string batch = "ih" + DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            foreach (var (secs, title, body) in Plan(G.Session))
            {
                AndroidNotificationCenter.SendNotification(new AndroidNotification
                {
                    IntentData = batch,
                    Title = title,
                    Text = body,
                    SmallIcon = "icon_0", // Notifications settings: the white silhouette icon
                    FireTime = DateTime.Now.AddSeconds(Math.Max(1, secs)),
                }, Channel);
            }
#endif
        }
    }
}

using System.Linq;
using Ironhorse.Core;
using NUnit.Framework;

namespace Ironhorse.Tests
{
    public class RidershipTests
    {
        [Test]
        public void Play_time_is_recorded_in_stretches_and_a_long_break_is_a_new_session()
        {
            var log = new RidershipLog();
            log.Launch(1000, 1, true);
            log.Checkpoint(1000 + 120, 1);          // a send after two minutes
            log.Pause(1000 + 300, 2);               // to the background three minutes later
            log.Resume(1000 + 300 + 60, 2);         // back after a minute: same session
            log.Pause(1000 + 300 + 60 + 600, 2);
            log.Resume(1000 + 300 + 60 + 600 + 3600, 2); // back after an hour: new session

            Assert.AreEqual(new[] { "session.start", "play.time", "play.time", "play.time", "session.start" },
                log.Queue.Select(e => e.name).ToArray());
            Assert.AreEqual("new", log.Queue[0].detail);
            Assert.AreEqual(new[] { 2.0, 3.0, 10.0 }, log.Queue.Where(e => e.name == "play.time").Select(e => e.minutes).ToArray());
            Assert.IsNull(log.Queue[4].detail);
        }

        [Test]
        public void The_queue_keeps_the_newest_events_and_sends_in_batches()
        {
            var log = new RidershipLog();
            for (int i = 0; i < RidershipLog.MaxQueued + 20; i++) log.Add("level.up", i, i);
            Assert.AreEqual(RidershipLog.MaxQueued, log.Queue.Count);
            Assert.AreEqual(20, log.Queue[0].level);
            Assert.AreEqual(RidershipLog.BatchSize, log.NextBatch().Count);
            log.Sent(RidershipLog.BatchSize);
            Assert.AreEqual(RidershipLog.MaxQueued - RidershipLog.BatchSize, log.Queue.Count);
            log.Stop();
            Assert.AreEqual(0, log.Queue.Count);
        }

        [Test]
        public void Batch_json_is_escaped_and_leaves_out_empty_fields()
        {
            var log = new RidershipLog();
            log.Add("purchase", 1765300000.7, 7, "ironhorse.\"x\"");
            log.Add("play.time", 1765300001, 7, null, 2.5);
            string json = RidershipLog.BatchJson("ab", "ios", "1.4.1", true, log.Queue);
            Assert.AreEqual("{\"player\":\"ab\",\"os\":\"ios\",\"version\":\"1.4.1\",\"test\":1,\"events\":[" +
                "{\"name\":\"purchase\",\"at\":1765300000,\"level\":7,\"detail\":\"ironhorse.\\\"x\\\"\"}," +
                "{\"name\":\"play.time\",\"at\":1765300001,\"level\":7,\"minutes\":2.5}]}", json);
        }

        [Test]
        public void Goals_and_adverts_raise_their_events()
        {
            var clock = new ManualClock();
            var s = new GameSession(GameSession.NewGame(clock.Now, 3), clock);
            string goal = null; AdReward? ad = null;
            s.GoalClaimed += id => goal = id;
            s.AdRewarded += r => ad = r;
            Assert.IsTrue(s.RewardAd(AdReward.Nuggets).Ok);
            Assert.AreEqual(AdReward.Nuggets, ad);
            Assert.IsTrue(s.State.settings.shareStats, "sharing is on for a new railroad");
            Assert.AreEqual("g1", s.CurrentGoal.Id);
            s.Dispatch(s.State.trains[0].uid, "pinecrest");
            Assert.IsTrue(s.ClaimGoal().Ok);
            Assert.AreEqual("g1", goal);
        }

        [Test]
        public void Details_are_squeezed_to_what_the_server_keeps()
        {
            Assert.AreEqual("NullReferenceException:UIRoot.OpenShop", RidershipLog.Gauge("NullReferenceException:UIRoot.OpenShop"));
            Assert.AreEqual("network:ironhorse.nuggets_small", RidershipLog.Gauge("network:ironhorse.nuggets_small"));
            Assert.AreEqual("a_b_c", RidershipLog.Gauge("a b  (c)"));
            Assert.IsNull(RidershipLog.Gauge(" !! "));
            Assert.IsNull(RidershipLog.Gauge(null));
            Assert.AreEqual(64, RidershipLog.Gauge(new string('x', 100)).Length);
        }

        [Test]
        public void A_delivered_batch_takes_off_only_its_own_events()
        {
            var log = new RidershipLog();
            log.Launch(1000, 1, false);
            log.Add("shop.open", 1001, 1);
            var batch = log.NextBatch();
            log.Stop();                                  // sharing turned off while the batch was on its way
            log.Launch(1100, 1, false);
            log.Add("setting", 1101, 1, "music:off");
            log.Delivered(batch);
            Assert.AreEqual(new[] { "session.start", "setting" }, log.Queue.Select(e => e.name).ToArray());
        }
    }
}

package com.rushingtech.ironhorsefrontier;

import android.app.Activity;
import android.util.Log;

import com.google.android.gms.games.PlayGames;
import com.google.android.gms.games.PlayGamesSdk;
import com.google.android.gms.games.SnapshotsClient;
import com.google.android.gms.games.leaderboard.LeaderboardVariant;
import com.google.android.gms.games.snapshot.Snapshot;
import com.google.android.gms.games.snapshot.SnapshotMetadataChange;
import com.unity3d.player.UnityPlayer;

import java.nio.charset.StandardCharsets;

/**
 * Google Play Games for Ironhorse Frontier (Game/Platform/Signalbox.cs): the Play Games sign-in, one saved game (the
 * "shed") that holds the railroad's crate, and the leaderboards and achievements. Every answer is a UnitySendMessage
 * to the object named in open(), arriving on Unity's main thread, as "tag\npayload"; the tag is the ticket or write
 * number the caller gave, so it can drop answers it no longer waits for. The shed's contents travel as UTF-8 text.
 *
 *   OnCrewAboard("tag\nplayerId\nname")   signed in        OnCrewAshore("tag\nreason")   not signed in / player unknown
 *   OnShedRead("tag\ntext")               the shed now ("" = empty)        OnShedUnread("tag\nreason")
 *   OnShedStored("tag\ntext")             written          OnShedTaken("tag\ntext")  NOT written: it no longer held
 *                                                                          what the caller expected (another device)
 *   OnShedNotStored("tag\nreason")        OnTally("tag\n1|0")   a score or achievement taken or not
 */
public final class SignalboxBridge {
    private static final String TAG = "Signalbox";
    private static final int MERGE = SnapshotsClient.RESOLUTION_POLICY_MOST_RECENTLY_MODIFIED;
    private static String unityObject = "PlayGamesSignalbox";
    private static boolean sdkUp;

    private SignalboxBridge() { }

    private static void reply(String method, String tag, String payload) {
        try {
            UnityPlayer.UnitySendMessage(unityObject, method, tag + "\n" + (payload == null ? "" : payload));
        } catch (Throwable t) {
            Log.w(TAG, "no reply for " + method, t);
        }
    }

    private static String why(Throwable t) {
        if (t == null) return "unknown";
        return t.getMessage() == null || t.getMessage().isEmpty() ? t.getClass().getSimpleName() : t.getMessage();
    }

    /** Runs {@code work} on the UI thread once Play Games is up; if it can't, {@code failed} is sent (when given). */
    private static void onMain(final String failed, final String tag, final java.util.function.Consumer<Activity> work) {
        final Activity act = UnityPlayer.currentActivity;
        if (act == null) { if (failed != null) reply(failed, tag, "no activity"); return; }
        act.runOnUiThread(() -> {
            try {
                if (!sdkUp) { PlayGamesSdk.initialize(act.getApplicationContext()); sdkUp = true; }
                work.accept(act);
            } catch (Throwable t) {
                if (failed != null) reply(failed, tag, why(t)); else Log.w(TAG, "request failed", t);
            }
        });
    }

    /** Starts Play Games (a returning player is signed in by it at launch) and says who is aboard. */
    public static void open(String receiver, final String tag) {
        if (receiver != null && receiver.length() > 0) unityObject = receiver;
        onMain("OnCrewAshore", tag, act -> PlayGames.getGamesSignInClient(act).isAuthenticated().addOnCompleteListener(task -> {
            boolean aboard = task.isSuccessful() && task.getResult() != null && task.getResult().isAuthenticated();
            if (aboard) rollCall(act, tag);
            else reply("OnCrewAshore", tag, task.isSuccessful() ? "" : why(task.getException()));
        }));
    }

    /** Play Games' own sign-in sheet (the Settings button). */
    public static void board(final String tag) {
        onMain("OnCrewAshore", tag, act -> PlayGames.getGamesSignInClient(act).signIn().addOnCompleteListener(task -> {
            boolean aboard = task.isSuccessful() && task.getResult() != null && task.getResult().isAuthenticated();
            if (aboard) rollCall(act, tag);
            else reply("OnCrewAshore", tag, task.isSuccessful() ? "cancelled" : why(task.getException()));
        }));
    }

    private static void rollCall(Activity act, final String tag) {
        try {
            PlayGames.getPlayersClient(act).getCurrentPlayer().addOnCompleteListener(task -> {
                String id = task.isSuccessful() && task.getResult() != null ? task.getResult().getPlayerId() : null;
                if (id == null || id.isEmpty()) { reply("OnCrewAshore", tag, "player unknown"); return; }
                String name = task.getResult().getDisplayName();
                reply("OnCrewAboard", tag, id + "\n" + (name == null ? "" : name.replace('\n', ' ')));
            });
        } catch (Throwable t) {
            reply("OnCrewAshore", tag, why(t));
        }
    }

    private static String text(Snapshot s) throws java.io.IOException {
        byte[] b = s.getSnapshotContents().readFully();
        return b == null ? "" : new String(b, StandardCharsets.UTF_8);
    }

    /** Reads the shed (an empty one is made the first time). */
    public static void inspect(final String shed, final String tag) {
        onMain("OnShedUnread", tag, act -> {
            final SnapshotsClient snaps = PlayGames.getSnapshotsClient(act);
            snaps.open(shed, true, MERGE).addOnCompleteListener(task -> {
                try {
                    if (!task.isSuccessful() || task.getResult() == null || task.getResult().isConflict() || task.getResult().getData() == null) {
                        reply("OnShedUnread", tag, task.isSuccessful() ? "conflict" : why(task.getException()));
                        return;
                    }
                    Snapshot s = task.getResult().getData();
                    String now = text(s);
                    snaps.discardAndClose(s);
                    reply("OnShedRead", tag, now);
                } catch (Throwable t) {
                    reply("OnShedUnread", tag, why(t));
                }
            });
        });
    }

    /**
     * Puts {@code contents} in the shed if it still holds {@code expected} (what the caller last read or wrote);
     * otherwise writes nothing and answers OnShedTaken with what is there. {@code number} tags the answer.
     */
    public static void store(final String shed, final String contents, final String expected, final String note, final int number) {
        final String tag = String.valueOf(number);
        onMain("OnShedNotStored", tag, act -> {
            final SnapshotsClient snaps = PlayGames.getSnapshotsClient(act);
            snaps.open(shed, true, MERGE).addOnCompleteListener(task -> {
                try {
                    if (!task.isSuccessful() || task.getResult() == null || task.getResult().isConflict() || task.getResult().getData() == null) {
                        reply("OnShedNotStored", tag, task.isSuccessful() ? "conflict" : why(task.getException()));
                        return;
                    }
                    Snapshot s = task.getResult().getData();
                    String now = text(s);
                    if (!now.equals(expected == null ? "" : expected)) {
                        snaps.discardAndClose(s);
                        reply("OnShedTaken", tag, now);
                        return;
                    }
                    final String body = contents == null ? "" : contents;
                    if (!s.getSnapshotContents().writeBytes(body.getBytes(StandardCharsets.UTF_8))) {
                        snaps.discardAndClose(s);
                        reply("OnShedNotStored", tag, "write refused");
                        return;
                    }
                    snaps.commitAndClose(s, new SnapshotMetadataChange.Builder().setDescription(note == null ? "" : note).build())
                        .addOnCompleteListener(done -> {
                            if (done.isSuccessful()) reply("OnShedStored", tag, body);
                            else reply("OnShedNotStored", tag, why(done.getException()));
                        });
                } catch (Throwable t) {
                    reply("OnShedNotStored", tag, why(t));
                }
            });
        });
    }

    /** Posts a score to a leaderboard. */
    public static void tally(final String board, final long score, final String tag) {
        onMain("OnTally", tag, act -> PlayGames.getLeaderboardsClient(act).submitScoreImmediate(board, score)
            .addOnCompleteListener(t -> reply("OnTally", tag, t.isSuccessful() ? "1" : "0")));
    }

    /** Unlocks an achievement. */
    public static void award(final String achievement, final String tag) {
        onMain("OnTally", tag, act -> PlayGames.getAchievementsClient(act).unlockImmediate(achievement)
            .addOnCompleteListener(t -> reply("OnTally", tag, t.isSuccessful() ? "1" : "0")));
    }

    /** Play Games' leaderboard screen: one board, or all of them when {@code board} is empty. */
    public static void showBoard(final String board) {
        onMain(null, "", act -> {
            com.google.android.gms.games.LeaderboardsClient c = PlayGames.getLeaderboardsClient(act);
            (board == null || board.isEmpty() ? c.getAllLeaderboardsIntent() : c.getLeaderboardIntent(board, LeaderboardVariant.TIME_SPAN_ALL_TIME))
                .addOnSuccessListener(i -> act.startActivityForResult(i, 0x4948))
                .addOnFailureListener(t -> Log.w(TAG, "leaderboard screen", t));
        });
    }

    /** Play Games' achievements screen. */
    public static void showAwards() {
        onMain(null, "", act -> PlayGames.getAchievementsClient(act).getAchievementsIntent()
            .addOnSuccessListener(i -> act.startActivityForResult(i, 0x4949))
            .addOnFailureListener(t -> Log.w(TAG, "achievements screen", t)));
    }
}

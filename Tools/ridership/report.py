#!/usr/bin/env python3
"""Who's playing Ironhorse Frontier: players today / this week / this month, new players, sessions and play
time, how far they get, retention, purchases and adverts, by store, version and country.

    python3 Tools/ridership/report.py            # App Store and Google Play copies
    python3 Tools/ridership/report.py --test     # TestFlight, development and Editor copies only

Reads the D1 database through wrangler (logged in to the Rushing Technologies Cloudflare account).
"""
import json
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
TEST = 1 if "--test" in sys.argv else 0
W = f"test = {TEST}"

QUERIES = [
    ("Players", f"""
        SELECT
          (SELECT COUNT(DISTINCT player) FROM plays WHERE {W} AND day = date('now')) AS today,
          (SELECT COUNT(DISTINCT player) FROM plays WHERE {W} AND day >= date('now','-6 days')) AS last_7_days,
          (SELECT COUNT(DISTINCT player) FROM plays WHERE {W} AND day >= date('now','-29 days')) AS last_30_days,
          (SELECT COUNT(DISTINCT player) FROM plays WHERE {W}) AS all_time"""),
    ("Day by day (last 14 days)", f"""
        WITH first AS (SELECT player, MIN(day) AS d FROM plays WHERE {W} GROUP BY player)
        SELECT p.day,
               COUNT(DISTINCT p.player) AS players,
               (SELECT COUNT(*) FROM first f WHERE f.d = p.day) AS new_players,
               SUM(p.name = 'session.start') AS sessions,
               ROUND(SUM(CASE WHEN p.name = 'play.time' THEN p.minutes ELSE 0 END)
                     / MAX(COUNT(DISTINCT p.player), 1), 1) AS minutes_each
        FROM plays p WHERE p.{W} AND p.day >= date('now','-13 days')
        GROUP BY p.day ORDER BY p.day DESC"""),
    ("Coming back (of players who started at least that long ago)", f"""
        WITH first AS (SELECT player, MIN(day) AS d FROM plays WHERE {W} GROUP BY player)
        SELECT
          (SELECT COUNT(*) FROM first WHERE d <= date('now','-1 day')) AS started_1d_ago,
          (SELECT ROUND(100.0 * COUNT(DISTINCT f.player) / MAX((SELECT COUNT(*) FROM first WHERE d <= date('now','-1 day')),1))
             FROM first f JOIN plays p ON p.player = f.player AND p.{W} AND p.day = date(f.d,'+1 day')
             WHERE f.d <= date('now','-1 day')) AS next_day_pct,
          (SELECT COUNT(*) FROM first WHERE d <= date('now','-7 days')) AS started_7d_ago,
          (SELECT ROUND(100.0 * COUNT(DISTINCT f.player) / MAX((SELECT COUNT(*) FROM first WHERE d <= date('now','-7 days')),1))
             FROM first f JOIN plays p ON p.player = f.player AND p.{W} AND p.day >= date(f.d,'+7 days')
             WHERE f.d <= date('now','-7 days')) AS after_a_week_pct"""),
    ("How far players get (highest level reached)", f"""
        WITH top AS (SELECT player, MAX(level) AS lv FROM plays WHERE {W} GROUP BY player)
        SELECT CASE WHEN lv IS NULL OR lv <= 1 THEN '1'
                    WHEN lv <= 3 THEN '2-3' WHEN lv <= 5 THEN '4-5' WHEN lv <= 9 THEN '6-9'
                    WHEN lv <= 14 THEN '10-14' WHEN lv <= 19 THEN '15-19' ELSE '20+' END AS level,
               COUNT(*) AS players
        FROM top GROUP BY 1 ORDER BY MIN(COALESCE(lv,1))"""),
    ("First-launch guide (players who finished each goal)", f"""
        SELECT COALESCE(detail, name) AS step, COUNT(DISTINCT player) AS players FROM plays
        WHERE {W} AND (name = 'guide.done' OR (name = 'goal.done' AND detail IN ('g1','g2','g3','g4','g5')))
        GROUP BY 1 ORDER BY 1"""),
    ("Purchases (last 30 days)", f"""
        SELECT detail AS product, COUNT(*) AS bought, COUNT(DISTINCT player) AS players FROM plays
        WHERE {W} AND name = 'purchase' AND day >= date('now','-29 days') GROUP BY detail ORDER BY bought DESC"""),
    ("Adverts watched (last 30 days)", f"""
        SELECT detail AS reward, COUNT(*) AS watched, COUNT(DISTINCT player) AS players FROM plays
        WHERE {W} AND name = 'advert' AND day >= date('now','-29 days') GROUP BY detail ORDER BY watched DESC"""),
    ("Purchase attempts (last 30 days)", f"""
        SELECT name, detail, COUNT(*) AS times, COUNT(DISTINCT player) AS players FROM plays
        WHERE {W} AND name IN ('shop.open','buy.start','buy.cancel','buy.fail','restore.done') AND day >= date('now','-29 days')
        GROUP BY name, detail ORDER BY name, times DESC"""),
    ("Adverts asked for, not available, not finished (last 30 days)", f"""
        SELECT name, detail, COUNT(*) AS times FROM plays
        WHERE {W} AND name IN ('advert.ask','advert.none','advert.short') AND day >= date('now','-29 days')
        GROUP BY name, detail ORDER BY name, times DESC"""),
    ("Settings switched (last 30 days)", f"""
        SELECT detail AS setting, COUNT(DISTINCT player) AS players FROM plays
        WHERE {W} AND name = 'setting' AND day >= date('now','-29 days') GROUP BY detail ORDER BY players DESC"""),
    ("Errors (last 30 days)", f"""
        SELECT version, detail AS error, COUNT(*) AS times, COUNT(DISTINCT player) AS players FROM plays
        WHERE {W} AND name = 'error' AND day >= date('now','-29 days') GROUP BY version, detail ORDER BY times DESC LIMIT 20"""),
    ("Frame rate (last 30 days)", f"""
        SELECT os, detail, COUNT(*) AS samples FROM plays
        WHERE {W} AND name = 'fps' AND day >= date('now','-29 days') GROUP BY os, detail ORDER BY os, samples DESC LIMIT 30"""),
    ("Store and version (last 30 days)", f"""
        SELECT os, version, COUNT(DISTINCT player) AS players FROM plays
        WHERE {W} AND day >= date('now','-29 days') GROUP BY os, version ORDER BY os, players DESC"""),
    ("Countries (last 30 days)", f"""
        SELECT COALESCE(country,'?') AS country, COUNT(DISTINCT player) AS players FROM plays
        WHERE {W} AND day >= date('now','-29 days') GROUP BY 1 ORDER BY players DESC LIMIT 15"""),
]


def run(sql):
    out = subprocess.run(
        ["npx", "-y", "wrangler@latest", "d1", "execute", "ironhorse-stats", "--remote", "--json", "--command", sql],
        cwd=HERE, capture_output=True, text=True)
    if out.returncode != 0:
        sys.exit(out.stderr.strip() or out.stdout.strip())
    return json.loads(out.stdout)[0]["results"]


def table(rows):
    if not rows:
        print("  (nothing yet)")
        return
    cols = list(rows[0].keys())
    width = {c: max(len(c), *(len("" if r[c] is None else str(r[c])) for r in rows)) for c in cols}
    print("  " + "  ".join(c.ljust(width[c]) for c in cols))
    for r in rows:
        print("  " + "  ".join(("" if r[c] is None else str(r[c])).ljust(width[c]) for c in cols))


def main():
    print("Ironhorse Frontier: " + ("TEST copies" if TEST else "store copies") + " (days are UTC)\n")
    for title, sql in QUERIES:
        print(title)
        table(run(" ".join(sql.split())))
        print()


if __name__ == "__main__":
    main()

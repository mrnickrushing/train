using System.Collections.Generic;
using Ironhorse.Core;
using UnityEngine;

namespace Ironhorse.Game
{
    /// <summary>
    /// Where the haulers drive and sail. Wagons leave the freight yard on the meadow between town and Silver Lake and
    /// follow dirt roads out to each project; boats cast off from the landing on the lake and steam up the river.
    /// Roads are smoothed through hand-placed waypoints and laid on the terrain, so the painted road, the vehicles
    /// and the scenery clearance all come from the same curve.
    /// </summary>
    public static class HaulRoutes
    {
        /// <summary>The teamsters' freight yard (wagons park here) and its gate onto the roads.</summary>
        public static readonly Vector3 Yard = new Vector3(-73, 0, 46);
        public static readonly Vector3 YardGate = new Vector3(-64, 0, 46);
        /// <summary>The boat landing on the river's east bank just above the trestle, upstream of every rail bridge, so
        /// the boats have open water to the trestle and up to Eagle Lake: the pier head, and where it meets the bank.</summary>
        public static readonly Vector3 Landing = new Vector3(-88, 0, 248);
        public static readonly Vector3 PierRoot = new Vector3(-75, 0, 251);
        /// <summary>Boat landings at the Eagle Lake projects.</summary>
        public static readonly Vector3 LighthouseDock = new Vector3(-47, 0, 586);
        public static readonly Vector3 LodgeDock = new Vector3(42, 0, 515);
        /// <summary>The timber road bridge over the river below the dam (the road west to the mine).</summary>
        public static readonly Vector3 BridgeEast = new Vector3(-90, 0, 54), BridgeWest = new Vector3(-114, 0, 54);
        /// <summary>The level crossing over the station throat, west of the platforms.</summary>
        public const float CrossingX = -55f;

        static readonly Dictionary<string, Vector3[]> RoadPoints = new Dictionary<string, Vector3[]>
        {
            // The cart track down to the river landing (not a project road: the boats' wharf).
            { "landing", new[] { V(-64, 46), V(-62, 64), V(-56, 100), V(-50, 140), V(-46, 178), V(-52, 206), V(-58, 236), V(-73, 251) } },
            // North along the river's east bank, over the scenic loop, to the trestle camp.
            { "trestle", new[] { V(-64, 46), V(-62, 64), V(-56, 100), V(-50, 140), V(-46, 178), V(-52, 206), V(-64, 220) } },
            // On past the trestle up the river's mountain valley to Eagle Lake and the lodge on its south shore.
            { "lodge", new[] { V(-64, 46), V(-62, 64), V(-56, 100), V(-50, 140), V(-46, 178), V(-52, 206), V(-56, 240), V(-62, 290), V(-66, 340),
                V(-56, 390), V(-44, 430), V(-34, 462), V(-14, 484), V(18, 488), V(44, 482) } },
            // Later storylines: the winery and the capitol up the valley road, the opera house east, the mission south-west.
            { "winery", new[] { V(-64, 46), V(-62, 64), V(-56, 100), V(-50, 140), V(-46, 178), V(-52, 206), V(-56, 240), V(-62, 290), V(-66, 340),
                V(-56, 390), V(-20, 404), V(30, 414), V(78, 420) } },
            { "capitol", new[] { V(-64, 46), V(-62, 64), V(-56, 100), V(-50, 140), V(-46, 178), V(-52, 206), V(-56, 240), V(-62, 290), V(-66, 340),
                V(-56, 372), V(-30, 380), V(-8, 382) } },
            { "opera", new[] { V(-64, 46), V(-56, 38), V(-20, 38), V(20, 38), V(56, 38), V(80, 42), V(106, 46), V(150, 64), V(190, 65), V(206, 73), V(229, 88), V(243, 101), V(248, 122), V(252, 152) } },
            { "mission", new[] { V(-64, 46), V(-56, 34), V(-50, 14), V(-50, -8), V(-55, -20), V(-55, -64), V(-72, -76), V(-104, -92), V(-136, -101), V(-143, -118), V(-131, -141), V(-122, -162), V(-119, -190), V(-124, -220), V(-140, -231), V(-160, -232) } },
            // A short spur up to the dam's east abutment.
            { "dam", new[] { V(-64, 46), V(-72, 58), V(-84, 66) } },
            // West over the river bridge and along the north side of the roundhouse to the mine.
            { "mineshaft", new[] { V(-64, 46), V(-76, 52), V(-90, 54), V(-114, 54), V(-138, 50), V(-166, 46), V(-192, 43) } },
            // East through town along the 38 m street, then out past the freight yard to the fort's depot.
            { "resupply", new[] { V(-64, 46), V(-56, 38), V(-20, 38), V(20, 38), V(56, 38), V(80, 42), V(106, 46), V(120, 50) } },
            // South down the west street, over the tracks at the station throat, across the badlands to the wire camp.
            { "telegraph", new[] { V(-64, 46), V(-56, 34), V(-50, 14), V(-50, -8), V(-55, -20), V(-55, -64), V(-40, -80), V(0, -88), V(36, -98), V(56, -108) } },
            // The same crossing, then west along the old wagon trail to the spike plaza.
            { "goldenspike", new[] { V(-64, 46), V(-56, 34), V(-50, 14), V(-50, -8), V(-55, -20), V(-55, -64), V(-72, -76), V(-92, -78), V(-106, -74) } },
            // The story season's five places (ProjectSites.StorySpots); Stories.SiteMeters holds their lengths.
            { "story0", new[] { V(-64, 46), V(-62, 64), V(-56, 100), V(-46, 116), V(-32, 122) } },
            { "story1", new[] { V(-64, 46), V(-56, 38), V(-20, 38), V(20, 38), V(56, 38), V(80, 42), V(106, 46), V(138, 62), V(148, 76), V(138, 84) } },
            { "story2", new[] { V(-64, 46), V(-56, 34), V(-50, 14), V(-50, -8), V(-55, -20), V(-55, -64), V(-40, -80), V(-10, -87), V(8, -80) } },
            { "story3", new[] { V(-64, 46), V(-76, 52), V(-90, 54), V(-114, 54), V(-128, 58), V(-133, 68), V(-132, 79) } },
            { "story4", new[] { V(-64, 46), V(-62, 64), V(-56, 100), V(-46, 116), V(-24, 117), V(4, 118), V(34, 121) } },
        };

        static Vector3 V(float x, float z) { return new Vector3(x, 0, z); }

        static readonly Dictionary<string, TrackPath> _roads = new Dictionary<string, TrackPath>();
        static readonly Dictionary<string, TrackPath> _water = new Dictionary<string, TrackPath>();

        public static IEnumerable<string> RoadIds { get { return RoadPoints.Keys; } }

        /// <summary>The road from the yard gate to a project (null when no road goes there).</summary>
        public static TrackPath Road(string projectId)
        {
            var chapter = Stories.Chapter(projectId);
            if (chapter != null) return Road("story" + chapter.Site);
            TrackPath p;
            if (_roads.TryGetValue(projectId, out p)) return p;
            Vector3[] pts;
            if (!RoadPoints.TryGetValue(projectId, out pts)) return null;
            p = Smooth(pts, 2f, true);
            _roads[projectId] = p;
            return p;
        }

        /// <summary>The boat route from the landing to a project on the water (null when boats can't go there).</summary>
        public static TrackPath Water(string projectId)
        {
            TrackPath p;
            if (_water.TryGetValue(projectId, out p)) return p;
            var route = Haulage.Route(projectId);
            if (route == null || route.WaterMeters <= 0) return null;
            // From the landing along the river: a few lengths downstream to the trestle, or all the way up
            // into Eagle Lake and across it to the lighthouse or the lodge (River runs from the lake down to Silver Lake).
            var river = WorldLayout.River;
            float from = river.Project(Landing);
            float to = projectId == "trestle" ? river.Project(new Vector3(-86, 0, 236)) : 0;
            var pts = new List<Vector3> { Landing };
            float dir = Mathf.Sign(to - from);
            for (float s = from + dir * 6f; dir > 0 ? s < to : s > to; s += dir * 6f)
            {
                var q = river.PositionAt(s);
                pts.Add(new Vector3(q.x, 0, q.z));
            }
            var end = river.PositionAt(to);
            pts.Add(new Vector3(end.x, 0, end.z));
            if (projectId == "lighthouse") { pts.Add(V(-50, 545)); pts.Add(V(-46, 572)); pts.Add(LighthouseDock); }
            if (projectId == "lodge") { pts.Add(V(-24, 530)); pts.Add(V(10, 528)); pts.Add(LodgeDock); }
            p = Smooth(pts.ToArray(), 2f, false);
            _water[projectId] = p;
            return p;
        }

        /// <summary>The route a hauler takes to a project, or null.</summary>
        public static TrackPath For(HaulerDef d, string projectId) { return d.OnWater ? Water(projectId) : d.OnRail ? Rail(projectId) : Road(projectId); }

        static readonly Dictionary<string, TrackPath> _rails = new Dictionary<string, TrackPath>();

        /// <summary>Where a work train stands on the loop link with nothing to do: its nose this far along it (the
        /// first train; any more stand behind it).</summary>
        public const float RailPark = 118f;

        /// <summary>The work train's run to a rail project's railhead, on track that is always there: from its stand on
        /// the loop link, onto the scenic loop at its west end and east along the north side to the cut-off junction,
        /// where the trestle line is being laid. Null for projects the rails don't reach.</summary>
        public static TrackPath Rail(string projectId)
        {
            TrackPath p;
            if (_rails.TryGetValue(projectId, out p)) return p;
            if (projectId != "trestle") return _rails[projectId] = null;
            var pts = new List<Vector3>();
            var link = DestinationRoutes.LoopLink;
            for (float s = RailPark; s < link.Length; s += 2f) pts.Add(link.PositionAt(s));
            var loop = WorldLayout.ScenicLoop;
            float from = loop.Project(link.PositionAt(link.Length)), to = loop.Project(new Vector3(-22, 0, 195.5f));
            // Clockwise (decreasing s) from the west end along the north side.
            for (float s = from - 2f; s > to; s -= 2f) pts.Add(loop.PositionAt(s));
            pts.Add(loop.PositionAt(to));
            p = new TrackPath();
            p.Add(pts[0]);
            for (int i = 1; i < pts.Count; i++) p.Line(pts[i], 1000);
            p = p.Build();
            _rails[projectId] = p;
            return p;
        }

        /// <summary>Catmull-Rom through the waypoints, sampled every <paramref name="step"/> metres; on land the
        /// curve sits on the terrain, on water at the surface.</summary>
        static TrackPath Smooth(Vector3[] pts, float step, bool onLand)
        {
            var path = new TrackPath();
            bool first = true;
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector3 p0 = pts[Mathf.Max(0, i - 1)], p1 = pts[i], p2 = pts[i + 1], p3 = pts[Mathf.Min(pts.Length - 1, i + 2)];
                float len = Vector3.Distance(p1, p2);
                int n = Mathf.Max(2, Mathf.CeilToInt(len / step));
                for (int k = first ? 0 : 1; k <= n; k++)
                {
                    float t = k / (float)n;
                    var q = CatmullRom(p0, p1, p2, p3, t);
                    q.y = onLand ? ValleyTerrain.Height(q.x, q.z) : WorldLayout.WaterLevel;
                    if (first) { path.Add(q); first = false; }
                    else path.Line(q, 1000);
                }
            }
            return path.Build();
        }

        static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (3 * p1 - p0 - 3 * p2 + p3) * t3);
        }

        // ---------------------------------------------------------------- clearance

        const float Cell = 4f;
        static HashSet<long> _blocked;

        /// <summary>True on or beside a haul road, the yard or the landing (scenery stays off).</summary>
        public static bool Blocks(float x, float z)
        {
            if (_blocked == null) BuildBlocked();
            return _blocked.Contains(Key(Mathf.FloorToInt(x / Cell), Mathf.FloorToInt(z / Cell)));
        }

        static long Key(int cx, int cz) { return ((long)cx << 32) ^ (uint)cz; }

        static void BuildBlocked()
        {
            _blocked = new HashSet<long>();
            foreach (var id in RoadIds)
            {
                var road = Road(id);
                for (float s = 0; s <= road.Length; s += 1.5f) Mark(road.PositionAt(s), 5.5f);
            }
            Mark(Yard, 14f);
            Mark(Yard + new Vector3(-2, 0, 15), 11f); // the freight barn
            for (float t = 0; t <= 1; t += 0.1f) Mark(Vector3.Lerp(PierRoot, Landing, t), 5f);
        }

        static void Mark(Vector3 p, float r)
        {
            int x0 = Mathf.FloorToInt((p.x - r) / Cell), x1 = Mathf.FloorToInt((p.x + r) / Cell);
            int z0 = Mathf.FloorToInt((p.z - r) / Cell), z1 = Mathf.FloorToInt((p.z + r) / Cell);
            for (int i = x0; i <= x1; i++)
                for (int j = z0; j <= z1; j++) _blocked.Add(Key(i, j));
        }
    }
}

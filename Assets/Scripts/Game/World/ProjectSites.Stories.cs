using System;
using System.Collections.Generic;
using Ironhorse.Core;
using UnityEngine;

namespace Ironhorse.Game
{
    /// <summary>
    /// The story season's five places in the valley, each used by two chapters: dressed for the season from the day the first
    /// opens, growing with every delivery like the territory projects; the second builds on around it. The first and last chapters
    /// end in the season's centrepiece (Models/Buildings/event_{season}). Rebuilt when a new season starts.
    /// </summary>
    public sealed partial class ProjectSites
    {
        /// <summary>Centre of each story site; the haul road "story{n}" ends beside it (HaulRoutes).</summary>
        public static readonly Vector3[] StorySpots =
        {
            new Vector3(-20, 0, 127), new Vector3(125, 0, 87), new Vector3(18, 0, -75), new Vector3(-131, 0, 91), new Vector3(46, 0, 126),
        };
        const float StoryRadius = 17f;
        const int Around = 6; // pieces round the edge; the rest stand in the middle and give way to the centrepiece

        StorySeasonDef _storySeason;

        static bool StoryBlocks(float x, float z)
        {
            // Centred a little south: trees there would stand between the camera and the site.
            foreach (var c in StorySpots) if ((c.x - x) * (c.x - x) + (c.z - 5 - z) * (c.z - 5 - z) < StoryRadius * StoryRadius) return true;
            return StoryWorks.Blocks(x, z);
        }

        /// <summary>Swaps the sites when the season changes and adds each chapter's the day it opens.</summary>
        void SyncStorySites()
        {
            var s = G.Session;
            if (s == null || !s.StoryActive) return;
            if (_storySeason != s.StorySeason)
            {
                _storySeason = s.StorySeason;
                foreach (var old in _sites.FindAll(x => x.Story))
                {
                    if (old.Built != null) Destroy(old.Built);
                    if (old.Extras != null) Destroy(old.Extras);
                }
                _sites.RemoveAll(x => x.Story);
            }
            foreach (var c in s.OpenChapters)
            {
                if (HasSite(c.Def.Id)) continue;
                var site = StorySite(c);
                _sites.Add(site);
                Refresh(site, false);
            }
        }

        Site StorySite(ChapterStory c)
        {
            var at = At(StorySpots[c.Site].x, StorySpots[c.Site].z);
            var s = new Site { Id = c.Def.Id, Story = true, Focus = at + Vector3.up * 3, Distance = 62 };
            string season = _storySeason.Id;
            Func<float, float, Vector3> p = (dx, dz) => At(at.x + dx, at.z + dz);
            Action<Vector3, Action<MeshBuilder>> add = (pivot, build) => s.Pieces.Add(new Piece(pivot, build));
            bool second = Array.Exists(_storySeason.Chapters, x => x.Site == c.Site && x.Index < c.Index), centre = c.Index == 0 || c.Index == Stories.Chapters - 1;
            if (centre) { s.DoneModel = "event_" + season; s.DoneAt = at; s.DoneYaw = 180; s.KeepPieces = Around; }
            if (second) { SecondPhase(s, season, at, add); if (centre) s.KeepPieces = s.Pieces.Count; return s; }
            bool leave = Array.Exists(_storySeason.Chapters, x => x.Site == c.Site && x.Index == Stories.Chapters - 1); // the last chapter's centrepiece goes in the middle here

            // Around the edge: supplies and lights common to every camp, with the season's own set pieces between.
            Vector3 a = p(-8.5f, -4), b = p(8.5f, -5), d = p(-8, 5.5f), e = p(8.5f, 5), f = p(-3.5f, -8.5f), g = p(4, -8.5f), mid = at;
            add(f, mb => { Lantern(mb, f); Lantern(mb, g); });
            switch (season)
            {
                case "expo":
                    add(a, mb => Pavilion(mb, a, 2.6f, 2.4f, Palette.PaintRed));
                    add(b, mb => Pavilion(mb, b, 2.6f, 2.4f, Palette.PaintBlue));
                    add(d, mb => Crates(mb, d));
                    add(e, mb => { FlagPole(mb, e, 8); FlagPole(mb, p(-9.5f, 1), 8); });
                    add(f, mb => { Bunting(mb, f + Vector3.up * 3.2f, a + Vector3.up * 4.4f); Bunting(mb, g + Vector3.up * 3.2f, b + Vector3.up * 4.4f); Bunting(mb, f + Vector3.up * 3.2f, g + Vector3.up * 3.2f); });
                    add(mid, mb => Pavilion(mb, mid, 5.2f, 3.4f, Palette.PaintRed));
                    add(mid + Vector3.up * 8, mb => Bunting(mb, mid + Vector3.up * 7.4f, e + Vector3.up * 7.4f));
                    break;
                case "highwater":
                    add(a, mb => Sandbags(mb, a, 90, 6));
                    add(b, mb => Sandbags(mb, b, 90, 6));
                    add(d, mb => BrickPile(mb, d));
                    add(e, mb => Skiff(mb, e, 25));
                    add(f, mb => Sandbags(mb, p(0, -9.5f), 0, 8));
                    add(mid, mb => { Sandbags(mb, p(0, 3), 0, 9); Sandbags(mb, p(-3.5f, -2), 60, 5); });
                    add(mid, mb => { Barrels(mb, p(1.5f, -1)); FlagPole(mb, p(4.5f, 1), 8); });
                    break;
                case "bonerush":
                    add(a, mb => Awning(mb, a, 0));
                    add(b, mb => Crates(mb, b));
                    add(d, mb => Drift(mb, d, 0.6f, DugEarth));
                    add(e, mb => Scaffold(mb, e));
                    add(f, mb => BoardSign(mb, p(0, -9)));
                    add(mid, mb => DigPit(mb, mid));
                    add(mid, mb => Ribs(mb, mid + Vector3.up * 0.3f));
                    break;
                default: // whiteout
                    add(a, mb => { Drift(mb, a, 1f); LogPile(mb, p(-8, -1)); });
                    add(b, mb => { Drift(mb, p(9.5f, -2), 0.9f); Sacks(mb, b); });
                    add(d, mb => Barrels(mb, d));
                    add(e, mb => Awning(mb, e, 180));
                    add(f, mb => { FlagPole(mb, p(-10, 1.5f), 8); BoardSign(mb, p(0, -9)); });
                    add(mid, mb => { Sacks(mb, p(-2, 0)); Crates(mb, p(2, 1)); });
                    add(mid, mb => Bonfire(mb, mid + new Vector3(0, 0, -3.5f)));
                    break;
            }
            if (leave) s.Pieces.RemoveRange(s.Pieces.Count - 2, 2);
            s.Stakes = mb =>
            {
                Stake(mb, a); Stake(mb, b);
                Camp(mb, new Vector2(at.x + 2, at.z + 8), season == "highwater" ? CampKind.Stone : CampKind.Crates);
                if (season == "whiteout") { Drift(mb, p(-1.5f, 0.5f), 1.45f); Drift(mb, p(4.8f, -1.6f), 0.9f); Drift(mb, p(-6, 2.5f), 0.8f); }
                else if (season == "bonerush") { Drift(mb, mid, 1.2f, DugEarth); Drift(mb, p(4.5f, -1.5f), 0.7f, Palette.RockDark); }
            };
            s.Camp = mb =>
            {
                Camp(mb, new Vector2(at.x + 2, at.z + 8), season == "highwater" ? CampKind.Stone : CampKind.Crates);
                if (season == "whiteout") Drift(mb, mid + new Vector3(0, 0, 1), 1.4f * (1.1f - Built(c.Def.Id)));
            };
            if (c.Def.Id == "whiteout1") s.Dress = under =>
            {
                // The night mail itself, nose down in the drift.
                var coach = ModelRegistry.Spawn(ModelRegistry.Wagons, "mailcoach", under);
                if (coach == null) return;
                coach.transform.position = mid + new Vector3(1.2f, 0.1f, 0.4f);
                coach.transform.rotation = Quaternion.Euler(5, 74, 6) * coach.transform.rotation;
            };
            return s;
        }

        /// <summary>Level ground round a place, clear of track, roads and water and of what already stands: the nearest to where it is wanted.</summary>
        static Vector3 FreeGround(Vector3 at, float dx, float dz, List<Vector3> taken)
        {
            Vector3 best = Vector3.zero;
            float near = float.MaxValue, h = GY(at.x, at.z);
            for (int k = 0; k < 90; k++)
            {
                float r = 12.5f + k / 30 * 1.7f, a = k % 30 * Mathf.PI / 15, x = at.x + Mathf.Cos(a) * r, z = at.z + Mathf.Sin(a) * r, d;
                float far = (x - at.x - dx) * (x - at.x - dx) + (z - at.z - dz) * (z - at.z - dz);
                if (far >= near) continue;
                if (HaulRoutes.Blocks(x, z) || DestinationRoutes.Distance(x, z) < 7 || Mathf.Abs(z - WorldLayout.MainZ) < 9 || WorldLayout.ScenicLoop.SqrDistanceXZ(x, z) < 7 * 7) continue;
                if (Cutoff.SqrDistanceXZ(x, z) < 8 * 8 || WireRoute.SqrDistanceXZ(x, z) < 5 * 5 || taken.Exists(t => (t.x - x) * (t.x - x) + (t.z - z) * (t.z - z) < 5.5f * 5.5f)) continue;
                bool level = true;
                for (int c = 0; c < 4 && level; c++)
                {
                    float px = x + (c % 2 == 0 ? 3 : -3), pz = z + (c < 2 ? 3 : -3);
                    level = Mathf.Abs(GY(px, pz) - h) < 1.6f && ValleyTerrain.WaterMask(px, pz, out d) < 0.02f;
                }
                if (!level) continue;
                near = far;
                best = At(x, z);
            }
            if (best == Vector3.zero) best = At(at.x + dx * 0.4f, at.z - 7); // no room round it: between the first ring's pieces
            taken.Add(best);
            return best;
        }

        /// <summary>What the later chapter adds at a place that has been built on: a ring outside the first one, on whatever ground is free there.</summary>
        void SecondPhase(Site s, string season, Vector3 at, Action<Vector3, Action<MeshBuilder>> add)
        {
            var taken = new List<Vector3>();
            Vector3 a = FreeGround(at, -14, -3, taken), b = FreeGround(at, 14, -3, taken), d = FreeGround(at, -11, -10, taken), e = FreeGround(at, 11, -10, taken), f = FreeGround(at, -4, -14, taken), g = FreeGround(at, 4, -14, taken);
            Func<Vector3, float, float, Vector3> by = (o, x, z) => At(o.x + x, o.z + z);
            switch (season)
            {
                case "expo":
                    add(d, mb => Pavilion(mb, d, 2.2f, 2.2f, Palette.PaintBlue));
                    add(e, mb => Pavilion(mb, e, 2.2f, 2.2f, Palette.PaintRed));
                    add(a, mb => { FlagPole(mb, a, 9); Crates(mb, by(a, 1.5f, -1)); });
                    add(b, mb => { FlagPole(mb, b, 9); Barrels(mb, by(b, 1.5f, -1)); });
                    add(f, mb => Awning(mb, f, 0));
                    add(g, mb => { Awning(mb, g, 0); Lantern(mb, by(g, 2.6f, 0)); });
                    break;
                case "highwater":
                    add(d, mb => Sandbags(mb, d, 70, 6));
                    add(e, mb => Sandbags(mb, e, 110, 6));
                    add(a, mb => Skiff(mb, a, 80));
                    add(b, mb => { Awning(mb, b, 0); Lantern(mb, by(b, 2.6f, 0)); });
                    add(f, mb => BrickPile(mb, f));
                    add(g, mb => { Bonfire(mb, g); Barrels(mb, by(g, 2, 1)); });
                    break;
                case "bonerush":
                    add(d, mb => { Awning(mb, d, 0); Lantern(mb, by(d, 2.6f, 0)); });
                    add(e, mb => Scaffold(mb, e));
                    add(a, mb => Drift(mb, a, 0.7f, DugEarth));
                    add(b, mb => Crates(mb, b));
                    add(f, mb => Sacks(mb, f));
                    add(g, mb => LogPile(mb, g));
                    break;
                default: // whiteout
                    add(d, mb => { Awning(mb, d, 0); Lantern(mb, by(d, 2.6f, 0)); });
                    add(e, mb => LogPile(mb, e));
                    add(a, mb => { Drift(mb, a, 0.7f); FlagPole(mb, by(a, 2, -2), 8); });
                    add(b, mb => { Awning(mb, b, 0); Lantern(mb, by(b, 2.6f, 0)); });
                    add(f, mb => Bonfire(mb, f));
                    add(g, mb => Crates(mb, g));
                    break;
            }
            s.Stakes = mb => { Stake(mb, d); Stake(mb, e); };
            s.Camp = mb => { Stake(mb, by(d, 2.5f, -2)); Stake(mb, by(e, 2.5f, -2)); };
        }

        // ================================================================ set pieces

        static readonly Color SnowWhite = Palette.Hex(0xE9F1F8), DugEarth = Palette.Hex(0x9A6844);

        /// <summary>Wind-packed snow (or a heap of dug earth) over the ground: steep on the lee side, a long tail to windward, ridged by the wind.</summary>
        static void Drift(MeshBuilder mb, Vector3 c, float k, Color? heap = null)
        {
            mb.Matte();
            var col = heap ?? SnowWhite;
            const int nx = 22, nz = 16;
            float rx = 4.6f * k, rz = 3.1f * k;
            Func<float, float, Vector3> at = (u, v) =>
            {
                float x = c.x + u * rx, z = c.z + v * rz;
                float r = Mathf.Sqrt(u * u + v * v) / (0.84f + 0.16f * Mathf.PerlinNoise(c.x + Mathf.Atan2(v, u) * 0.9f + 9, c.z));
                float body = Mathf.SmoothStep(0, 1, Mathf.Clamp01(1 - r)) * (1 + 0.35f * u);
                float lumps = 0.62f + 0.6f * Mathf.PerlinNoise(x * 0.42f + 40, z * 0.6f + 70) + 0.07f * Mathf.Sin((x + z * 0.35f) * 3.1f);
                return new Vector3(x, GY(x, z) - 0.06f + body * lumps * 2.3f * k, z);
            };
            Func<float, float, Vector3> normal = (u, v) => Vector3.Cross(at(u, v + 0.04f) - at(u, v - 0.04f), at(u + 0.04f, v) - at(u - 0.04f, v)).normalized;
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    float u0 = -1.1f + 2.2f * i / nx, u1 = -1.1f + 2.2f * (i + 1) / nx, v0 = -1.1f + 2.2f * j / nz, v1 = -1.1f + 2.2f * (j + 1) / nz;
                    mb.QuadSmooth(at(u0, v0), at(u0, v1), at(u1, v1), at(u1, v0), normal(u0, v0), normal(u0, v1), normal(u1, v1), normal(u1, v0), col, col, col, col);
                }
        }

        static void Sacks(MeshBuilder mb, Vector3 p)
        {
            mb.Matte();
            for (int row = 0; row < 3; row++)
                for (int i = 0; i < 4 - row; i++)
                    mb.Sphere(p + new Vector3(-1.4f + i * 0.95f + row * 0.47f, 0.32f + row * 0.52f, (i % 2) * 0.12f), new Vector3(0.52f, 0.34f, 0.4f), 8, MeshBuilder.Darken(Palette.Hex(0xC9AE7C), 0.85f + 0.08f * ((i + row) % 3)));
        }

        static void LogPile(MeshBuilder mb, Vector3 p)
        {
            mb.Matte();
            for (int row = 0; row < 3; row++)
                for (int i = 0; i < 4 - row; i++)
                {
                    var q = p + new Vector3(-1.5f, 0.24f + row * 0.42f, -0.8f + i * 0.5f + row * 0.25f);
                    mb.Cylinder(q, q + Vector3.right * 3, 0.24f, 8, MeshBuilder.Darken(Palette.Wood, 0.8f + 0.1f * ((i + row) % 3)));
                }
        }

        static void Bonfire(MeshBuilder mb, Vector3 p)
        {
            p.y = GY(p.x, p.z);
            mb.Matte();
            for (int i = 0; i < 6; i++)
            {
                var o = Quaternion.Euler(0, i * 60, 0) * Vector3.forward;
                mb.Cylinder(p + o * 0.9f, p + o * 0.1f + Vector3.up * 1.3f, 0.1f, 5, Palette.WoodDark);
                mb.Sphere(p + o * 1.2f + Vector3.up * 0.1f, Vector3.one * 0.28f, 6, Palette.Stone);
            }
            mb.Lit();
            mb.Cylinder(p + Vector3.up * 0.2f, p + Vector3.up * 1.7f, 0.42f, 0.05f, 7, Palette.Hex(0xFF9A3C));
            mb.Matte();
        }

        /// <summary>A round show tent: striped wall, scalloped edge and a peaked striped roof with a pennant.</summary>
        static void Pavilion(MeshBuilder mb, Vector3 c, float r, float wall, Color stripe)
        {
            mb.Matte();
            const int n = 16;
            float peak = wall + r * 0.85f;
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2 / n, a1 = (i + 1) * Mathf.PI * 2 / n;
                Vector3 o0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)), o1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                var col = i % 2 == 0 ? stripe : Palette.Cream;
                Vector3 w0 = c + o0 * r, w1 = c + o1 * r;
                if (i != 11 && i != 12) mb.Quad(w1, w0, w0 + Vector3.up * wall, w1 + Vector3.up * wall, col); // open at the front
                Vector3 e0 = c + o0 * r * 1.12f + Vector3.up * wall, e1 = c + o1 * r * 1.12f + Vector3.up * wall;
                var top = c + Vector3.up * peak;
                mb.Tri(e1, e0, top, col);
                mb.Tri(e0, e1, (e0 + e1) / 2 + Vector3.down * 0.5f, i % 2 == 0 ? Palette.Cream : stripe);
                mb.Tri(e1, e0, (e0 + e1) / 2 + Vector3.down * 0.5f, i % 2 == 0 ? Palette.Cream : stripe);
            }
            mb.Shiny();
            mb.Cylinder(c + Vector3.up * peak, c + Vector3.up * (peak + 1.4f), 0.06f, 5, Palette.Brass);
            mb.Matte();
            mb.Tri(c + Vector3.up * (peak + 1.4f), c + Vector3.up * (peak + 0.7f), c + new Vector3(1.3f, peak + 1.05f, 0), stripe);
            mb.Tri(c + Vector3.up * (peak + 0.7f), c + Vector3.up * (peak + 1.4f), c + new Vector3(1.3f, peak + 1.05f, 0), stripe);
        }

        static void Sandbags(MeshBuilder mb, Vector3 c, float yaw, float length)
        {
            mb.Matte();
            var along = Quaternion.Euler(0, yaw, 0) * Vector3.right;
            var turn = Quaternion.Euler(0, yaw, 0);
            for (int row = 0; row < 3; row++)
                for (float x = -length / 2 + row * 0.5f; x <= length / 2 - row * 0.5f; x += 1.0f)
                {
                    var p = c + along * x;
                    p.y = GY(p.x, p.z) + 0.24f + row * 0.42f;
                    mb.Push().Translate(p).Rotate(turn);
                    mb.Sphere(Vector3.zero, new Vector3(0.56f, 0.28f, 0.42f), 8, MeshBuilder.Darken(Palette.Hex(0xBFA878), 0.82f + 0.07f * (Mathf.RoundToInt(x + row + 20) % 3)));
                    mb.Pop();
                }
        }

        static void BrickPile(MeshBuilder mb, Vector3 p)
        {
            mb.Matte();
            mb.Surf = SurfaceKind.Brick;
            for (int i = 0; i < 3; i++) mb.Box(p + new Vector3(-1.9f + i * 1.7f, 0.6f, (i % 2) * 0.3f), new Vector3(1.5f, 1.2f, 1.5f), MeshBuilder.Darken(Palette.Hex(0xA8432F), 0.9f + 0.08f * i));
            mb.Box(p + new Vector3(-1f, 1.7f, 0.1f), new Vector3(1.5f, 1f, 1.4f), Palette.Hex(0xA8432F));
            mb.Surf = SurfaceKind.Auto;
        }

        static void Skiff(MeshBuilder mb, Vector3 p, float yaw)
        {
            mb.Push().Translate(p + Vector3.up * 0.55f).RotateY(yaw);
            mb.Matte();
            Color wood = Palette.Hex(0xA06A3A), dark = Palette.WoodDark;
            Vector3 bow = new Vector3(3, 0.55f, 0);
            foreach (float k in new[] { -1f, 1f })
            {
                Vector3 s0 = new Vector3(-2.2f, 0.4f, k * 0.8f), m0 = new Vector3(0.6f, 0.4f, k * 0.95f), s1 = new Vector3(-2.2f, -0.3f, k * 0.45f), m1 = new Vector3(0.6f, -0.3f, k * 0.5f), b1 = new Vector3(2.6f, -0.2f, 0);
                mb.Quad(s0, m0, m1, s1, wood); mb.Quad(s1, m1, m0, s0, dark);
                mb.Quad(m0, bow, b1, m1, wood); mb.Quad(m1, b1, bow, m0, dark);
            }
            mb.Box(new Vector3(-0.2f, -0.3f, 0), new Vector3(4.2f, 0.08f, 0.95f), wood);
            mb.Box(new Vector3(-2.2f, 0.05f, 0), new Vector3(0.1f, 0.75f, 1.5f), wood);
            foreach (float x in new[] { -1.2f, 0.4f }) mb.Box(new Vector3(x, 0.2f, 0), new Vector3(0.4f, 0.07f, 1.6f), Palette.WoodPale);
            foreach (float x in new[] { -1.4f, 1.2f }) mb.Box(new Vector3(x, -0.45f, 0), new Vector3(0.2f, 0.25f, 1.7f), dark);
            mb.Pop();
        }

        static void Awning(MeshBuilder mb, Vector3 p, float yaw)
        {
            mb.Push().Translate(p).RotateY(yaw);
            mb.Matte();
            foreach (var o in new[] { new Vector3(-1.8f, 0, -1.4f), new Vector3(1.8f, 0, -1.4f), new Vector3(-1.8f, 0, 1.4f), new Vector3(1.8f, 0, 1.4f) })
                mb.Cylinder(o, o + Vector3.up * (o.z < 0 ? 2.1f : 2.8f), 0.08f, 5, Palette.WoodDark);
            mb.Quad(new Vector3(-2.1f, 2.05f, -1.8f), new Vector3(-2.1f, 2.95f, 1.8f), new Vector3(2.1f, 2.95f, 1.8f), new Vector3(2.1f, 2.05f, -1.8f), Palette.Cream);
            mb.Quad(new Vector3(2.1f, 2.0f, -1.8f), new Vector3(2.1f, 2.9f, 1.8f), new Vector3(-2.1f, 2.9f, 1.8f), new Vector3(-2.1f, 2.0f, -1.8f), Palette.Hex(0xC8B890));
            mb.Surf = SurfaceKind.Planks;
            mb.Box(new Vector3(0, 0.85f, 0.2f), new Vector3(3, 0.12f, 1.2f), Palette.WoodPale);
            foreach (float x in new[] { -1.3f, 1.3f }) mb.Box(new Vector3(x, 0.4f, 0.2f), new Vector3(0.14f, 0.8f, 1), Palette.Wood);
            mb.Surf = SurfaceKind.Auto;
            mb.Box(new Vector3(-0.7f, 1.1f, 0.2f), new Vector3(0.7f, 0.4f, 0.6f), Palette.Wood);
            mb.Pop();
        }

        static void Scaffold(MeshBuilder mb, Vector3 p)
        {
            mb.Matte();
            foreach (float x in new[] { -1.6f, 1.6f }) foreach (float z in new[] { -0.9f, 0.9f }) mb.Cylinder(p + new Vector3(x, 0, z), p + new Vector3(x, 4.6f, z), 0.09f, 5, Palette.WoodDark);
            foreach (float y in new[] { 1.8f, 3.8f }) mb.Box(p + Vector3.up * y, new Vector3(3.8f, 0.12f, 2.1f), Palette.WoodPale);
            mb.Cylinder(p + new Vector3(-1.6f, 0, -0.9f), p + new Vector3(1.6f, 1.8f, -0.9f), 0.06f, 4, Palette.Wood);
            mb.Cylinder(p + new Vector3(1.6f, 1.8f, -0.9f), p + new Vector3(-1.6f, 3.8f, -0.9f), 0.06f, 4, Palette.Wood);
        }

        static void DigPit(MeshBuilder mb, Vector3 c)
        {
            mb.Matte();
            mb.Box(c + Vector3.up * 0.06f, new Vector3(10, 0.14f, 6), Palette.Hex(0x8C5A3A));
            foreach (float z in new[] { -3f, 3f }) mb.Box(c + new Vector3(0, 0.35f, z), new Vector3(10.2f, 0.7f, 0.18f), Palette.Wood);
            foreach (float x in new[] { -5f, 5f }) mb.Box(c + new Vector3(x, 0.35f, 0), new Vector3(0.18f, 0.7f, 6), Palette.Wood);
        }

        /// <summary>A skeleton half out of the ground: backbone, rib arches and a long tail.</summary>
        static void Ribs(MeshBuilder mb, Vector3 c)
        {
            mb.Matte();
            var bone = Palette.Hex(0xE8DDC0);
            for (int i = 0; i < 9; i++)
            {
                float x = -3.8f + i * 0.85f;
                mb.Sphere(c + new Vector3(x, 0.25f, 0), new Vector3(0.36f, 0.26f, 0.3f), 7, bone);
                if (i < 2 || i > 7) continue;
                float r = 1.7f - Mathf.Abs(i - 4.5f) * 0.28f;
                foreach (float k in new[] { -1f, 1f })
                    for (int j = 0; j < 4; j++)
                    {
                        float a0 = j * 0.42f, a1 = (j + 1) * 0.42f;
                        mb.Cylinder(c + new Vector3(x, 0.2f + Mathf.Sin(a0 * 1.6f) * r * 0.9f, k * (0.2f + a0 * r * 0.62f)), c + new Vector3(x, 0.2f + Mathf.Sin(a1 * 1.6f) * r * 0.9f, k * (0.2f + a1 * r * 0.62f)), 0.1f, 5, bone);
                    }
            }
            mb.Sphere(c + new Vector3(4.5f, 0.6f, 0), new Vector3(1.1f, 0.6f, 0.65f), 9, bone); // skull
            mb.Sphere(c + new Vector3(4.9f, 0.9f, -0.45f), Vector3.one * 0.2f, 6, Palette.Black);
        }
    }
}

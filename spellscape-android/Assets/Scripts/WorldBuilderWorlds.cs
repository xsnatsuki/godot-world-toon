using UnityEngine;

// Per-world theme builders for WorldBuilder (partial class).
public partial class WorldBuilder
{
    // ------------------------------------------------------------ cities
    private void BuildCity(WorldDef def, System.Random rnd, bool hasSea, bool grey)
    {
        CommonGround(def);
        var mats = BuildingMaterials(def);
        Material asphalt = ProceduralFactory.Mat(new Color(0.16f, 0.17f, 0.2f));
        Material stone = ProceduralFactory.Mat(new Color(0.62f, 0.63f, 0.66f));
        Material poleMat = ProceduralFactory.Mat(new Color(0.15f, 0.16f, 0.18f));
        Material lampMat = ProceduralFactory.Mat(def.Accent, false, grey ? 0.7f : 1.3f);
        Material trunkMat = ProceduralFactory.Mat(new Color(0.35f, 0.24f, 0.16f));
        Material leafMat = ProceduralFactory.Mat(grey ? new Color(0.3f, 0.42f, 0.3f) : new Color(0.3f, 0.62f, 0.3f));

        // Streets (parented to the ground so Invert/Rotate flips them too).
        ProceduralFactory.Box(_groundRoot, "RoadNS", new Vector3(0f, 0.03f, 0f), new Vector3(7f, 0.06f, 150f), asphalt, collide: false, castShadow: false, isStatic: true);
        ProceduralFactory.Box(_groundRoot, "RoadEW", new Vector3(20f, 0.035f, 0f), new Vector3(120f, 0.06f, 7f), asphalt, collide: false, castShadow: false, isStatic: true);
        // Plaza disc between spawn and the bosses.
        ProceduralFactory.Cylinder(_groundRoot, "Plaza", new Vector3(0f, 0.05f, -10f), new Vector3(27f, 0.1f, 27f), stone, collide: true, castShadow: false, isStatic: true);

        // Building grid.
        int destCap = Scaled(14);
        int destMade = 0;
        for (int gx = -4; gx <= 4; gx++)
        for (int gz = -4; gz <= 4; gz++)
        {
            float x = gx * 16f, z = gz * 16f;
            if (Mathf.Abs(x) < 8f || Mathf.Abs(z) < 8f) continue;              // avenues
            if (Mathf.Abs(z + 34f) < 6f && Mathf.Abs(x) < 21f) continue;       // cleft-wall row
            float dx = x, dz = z + 10f;
            if (dx * dx + dz * dz < 17f * 17f) continue;                       // plaza
            if (hasSea && x < -40f) continue;                                  // water
            if (rnd.NextDouble() < 0.16) continue;                             // gaps
            float w = 6f + (float)rnd.NextDouble() * 4f;
            float d = 6f + (float)rnd.NextDouble() * 4f;
            int levels = grey ? 3 + rnd.Next(4) : 2 + rnd.Next(4);
            bool central = Mathf.Abs(x) < 36f && Mathf.Abs(z) < 36f;
            bool destructible = central && destMade < destCap;
            if (destructible) destMade++;
            CreateBuilding(new Vector3(x, 0f, z), w, d, levels, mats, destructible, 70f, rnd, rnd.Next(2) * 90f);
        }

        // The CityCleft wall: a row of tall slabs across the north avenue.
        // Excalibur / Sky Cleft / fire Chi Blast tears its middle out —
        // then fly the gap to the Waygate behind it.
        for (int i = 0; i < 7; i++)
        {
            float x = -16f + i * 5.35f;
            float hp = (i == 3) ? 42f : 85f;
            CreateBuilding(new Vector3(x, 0f, -34f), 5f, 3.2f, 4, mats, true, hp, rnd, 0f);
        }

        // Lamps along the avenue + park trees.
        int lampStep = PerfScale < 0.8f ? 32 : 24;
        for (float z = -64f; z <= 64f; z += lampStep)
        {
            CreateLamp(new Vector3(-5f, 0f, z), poleMat, lampMat);
            CreateLamp(new Vector3(5f, 0f, z), poleMat, lampMat);
        }
        var treeSpots = new[] { new Vector3(-14f, 0f, 14f), new Vector3(15f, 0f, 12f), new Vector3(-22f, 0f, -18f), new Vector3(23f, 0f, -20f), new Vector3(-14f, 0f, -44f), new Vector3(15f, 0f, -46f), new Vector3(30f, 0f, 26f), new Vector3(-31f, 0f, 28f) };
        int treeCount = Mathf.Min(treeSpots.Length, Scaled(8));
        for (int i = 0; i < treeCount; i++)
            CreateTree(treeSpots[i], 1f + (float)rnd.NextDouble() * 0.3f, trunkMat, leafMat, rnd);

        if (hasSea)
        {
            Material seaMat = ProceduralFactory.MatAlpha(new Color(0.12f, 0.42f, 0.72f), 0.88f);
            ProceduralFactory.Box(_root, "Sea", new Vector3(-135f, -0.22f, 0f), new Vector3(185f, 0.5f, 380f), seaMat, collide: false, castShadow: false, isStatic: true);
            Material sandMat = ProceduralFactory.MatWithTexture(ProceduralFactory.GroundTexture(new Color(0.85f, 0.78f, 0.6f), 777), Color.white, 8f);
            ProceduralFactory.Box(_groundRoot, "Beach", new Vector3(-42f, 0.02f, 0f), new Vector3(11f, 0.08f, 190f), sandMat, collide: true, castShadow: false, isStatic: true);
        }
        else
        {
            // Greyhaven harbour: grey water + a short stone pier.
            Material seaMat = ProceduralFactory.MatAlpha(new Color(0.25f, 0.36f, 0.48f), 0.9f);
            ProceduralFactory.Box(_root, "Harbour", new Vector3(-110f, -0.22f, 0f), new Vector3(140f, 0.5f, 260f), seaMat, collide: false, castShadow: false, isStatic: true);
            ProceduralFactory.Box(_root, "Pier", new Vector3(-52f, 0.4f, -8f), new Vector3(22f, 0.8f, 6f), stone, collide: true, isStatic: true);
        }

        if (def.Index == 0) BuildStormWall(new Vector3(-56f, 7f, -46f), 18f);
    }

    private void BuildStormWall(Vector3 pos, float yawDeg)
    {
        _stormMat = ProceduralFactory.UniqueMat(new Color(0.7f, 0.85f, 1f, 0.65f), true);
        _stormMat.mainTexture = ProceduralFactory.StormTexture();
        var wall = ProceduralFactory.Box(_root, "StormWall", pos, new Vector3(2.5f, 15f, 48f), _stormMat,
            new Vector3(0f, yawDeg, 0f), collide: false, castShadow: false, isStatic: true);
        wall.isStatic = true;
    }

    // ------------------------------------------------------------ ring world
    private void BuildRingWorld(WorldDef def, System.Random rnd)
    {
        float R = 120f, centreY = 120f;
        Material groundMat = ProceduralFactory.MatWithTexture(
            ProceduralFactory.GroundTexture(def.Ground, 200), Color.white, 18f);
        Material roadMat = ProceduralFactory.Mat(new Color(0.17f, 0.18f, 0.21f));
        Material[] mats = BuildingMaterials(def);
        Material poleMat = ProceduralFactory.Mat(new Color(0.15f, 0.16f, 0.18f));
        Material lampMat = ProceduralFactory.Mat(def.Accent, false, 1.4f);

        // Curved floor tiles (the inside of the O'Neill cylinder, bottom arc).
        for (float deg = -52f; deg <= 52f; deg += 8f)
        {
            float th = deg * Mathf.Deg2Rad;
            var surf = new Vector3(Mathf.Sin(th) * R, centreY - Mathf.Cos(th) * R, 0f);
            var inward = new Vector3(-Mathf.Sin(th), Mathf.Cos(th), 0f);
            var tile = ProceduralFactory.Box(_groundRoot, "RingTile", surf - inward * 1.1f,
                new Vector3(17.5f, 2.2f, 195f), groundMat, new Vector3(0f, 0f, -deg), collide: true, castShadow: false, isStatic: true);
            tile.isStatic = true;
            ProceduralFactory.Box(_groundRoot, "RingRoad", surf + inward * 0.06f,
                new Vector3(4.5f, 0.1f, 195f), roadMat, new Vector3(0f, 0f, -deg), collide: false, castShadow: false, isStatic: true);
        }

        // The sun line down the axis + end rings.
        Material sunMat = ProceduralFactory.Mat(new Color(1f, 0.97f, 0.85f), true, 1.6f);
        ProceduralFactory.Cylinder(_root, "AxisSun", new Vector3(0f, centreY, 0f), new Vector3(2.2f, 195f, 2.2f),
            sunMat, new Vector3(90f, 0f, 0f), collide: false, castShadow: false, isStatic: true);
        Material endMat = ProceduralFactory.Mat(def.Accent, false, 0.5f);
        ProceduralFactory.Torus(_root, "EndRingN", new Vector3(0f, centreY, -96f), R, 1.3f, endMat, isStatic: true);
        ProceduralFactory.Torus(_root, "EndRingS", new Vector3(0f, centreY, 96f), R, 1.3f, endMat, isStatic: true);

        // Far side of the cylinder overhead: blocks on the "other side" of the ring.
        Material farMat = ProceduralFactory.Mat(new Color(def.BuildingTint.r * 0.8f, def.BuildingTint.g * 0.8f, def.BuildingTint.b * 0.85f));
        for (int i = 0; i < 8; i++)
        {
            float a = (140f + i * 11f) * Mathf.Deg2Rad;
            var p = new Vector3(Mathf.Sin(a) * R, centreY - Mathf.Cos(a) * R, -70f + i * 18f);
            ProceduralFactory.Box(_root, "FarBlock", p, new Vector3(13f, 9f, 13f), farMat, new Vector3(0f, i * 37f % 360, 0f), collide: false, castShadow: false, isStatic: true);
        }

        // Buildings along the flat bottom strip.
        int destCap = Scaled(10);
        int destMade = 0;
        for (float z = -72f; z <= 72f; z += 16f)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                if (rnd.NextDouble() < 0.25) continue;
                float x = s * (21f + (float)rnd.NextDouble() * 7f);
                bool destructible = destMade < destCap && Mathf.Abs(z) < 40f;
                if (destructible) destMade++;
                CreateBuilding(new Vector3(x, RingFloorY(x) - 0.4f, z), 6f + (float)rnd.NextDouble() * 3f, 6f,
                    2 + rnd.Next(3), mats, destructible, 70f, rnd, rnd.Next(2) * 90f);
                if (Mathf.Abs(z) % 32f < 1f) CreateLamp(new Vector3(s * 6.5f, RingFloorY(s * 6.5f), z + 8f), poleMat, lampMat);
            }
        }
    }

    // ------------------------------------------------------------ mars
    private void BuildMars(WorldDef def, System.Random rnd)
    {
        CommonGround(def);
        Material[] rockMats =
        {
            ProceduralFactory.Mat(new Color(0.62f, 0.34f, 0.22f)),
            ProceduralFactory.Mat(new Color(0.52f, 0.28f, 0.19f)),
            ProceduralFactory.Mat(new Color(0.72f, 0.44f, 0.3f)),
        };
        Material domeMat = ProceduralFactory.Mat(new Color(0.92f, 0.88f, 0.8f));
        Material glowMat = ProceduralFactory.Mat(new Color(1f, 0.75f, 0.35f), false, 1.4f);

        int rocks = Scaled(34);
        int destCap = Scaled(10);
        for (int i = 0; i < rocks; i++)
        {
            float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
            float r = 15f + (float)(rnd.NextDouble() * 62);
            var p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            float s = 0.9f + (float)rnd.NextDouble() * 2.2f;
            Material m = rockMats[rnd.Next(rockMats.Length)];
            var rot = new Vector3((float)(rnd.NextDouble() * 30 - 15), (float)(rnd.NextDouble() * 360), (float)(rnd.NextDouble() * 30 - 15));
            if (i < destCap)
            {
                CreateDestructibleBlock(_root, p + new Vector3(0f, s * 0.32f, 0f), new Vector3(s, s * 0.7f, s), m, 55f, rot);
            }
            else if (rnd.NextDouble() < 0.5f)
            {
                ProceduralFactory.Cone(_root, "Rock", p + new Vector3(0f, s * 0.4f, 0f), new Vector3(s * 1.6f, s * 0.9f, s * 1.6f), m, rot, collide: true, isStatic: true);
            }
            else
            {
                ProceduralFactory.Sphere(_root, "Boulder", p + new Vector3(0f, s * 0.3f, 0f), new Vector3(s * 1.7f, s * 0.9f, s * 1.4f), m, collide: true, isStatic: true);
            }
        }

        // Habitat domes.
        var domeSpots = new[] { new Vector3(-25f, 0f, -19f), new Vector3(27f, 0f, -27f), new Vector3(19f, 0f, 21f) };
        for (int i = 0; i < domeSpots.Length; i++)
        {
            var p = domeSpots[i];
            ProceduralFactory.Sphere(_root, "Dome", p + new Vector3(0f, 0.4f, 0f), new Vector3(11f, 6f, 11f), domeMat, collide: true, isStatic: true);
            ProceduralFactory.Box(_root, "DomeDoor", p + new Vector3(0f, 1.1f, 5.2f), new Vector3(1.8f, 2.2f, 0.8f), glowMat, collide: false, castShadow: false, isStatic: true);
            ProceduralFactory.Cylinder(_root, "DomeBase", p + new Vector3(0f, 0.3f, 0f), new Vector3(12f, 0.7f, 12f), rockMats[1], collide: true, isStatic: true);
        }

        // Sparse dead "trees".
        Material deadMat = ProceduralFactory.Mat(new Color(0.3f, 0.18f, 0.12f));
        for (int i = 0; i < Scaled(8); i++)
        {
            float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
            float r = 18f + (float)rnd.NextDouble() * 55f;
            var p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            ProceduralFactory.Cylinder(_root, "DeadTrunk", p + new Vector3(0f, 1.4f, 0f), new Vector3(0.35f, 2.8f, 0.35f), deadMat,
                new Vector3((float)(rnd.NextDouble() * 16 - 8), 0f, (float)(rnd.NextDouble() * 16 - 8)), collide: false, isStatic: true);
        }

        BuildStormWall(new Vector3(-58f, 7f, -40f), 25f);
    }

    // ------------------------------------------------------------ the vale
    private void BuildVale(WorldDef def, System.Random rnd)
    {
        CommonGround(def);
        Material trunkMat = ProceduralFactory.Mat(new Color(0.35f, 0.24f, 0.16f));
        Material leafMat = ProceduralFactory.Mat(new Color(0.28f, 0.6f, 0.3f));
        Material stoneMat = ProceduralFactory.Mat(new Color(0.55f, 0.57f, 0.6f));
        Material pondMat = ProceduralFactory.MatAlpha(new Color(0.25f, 0.65f, 0.85f), 0.8f);

        // GrassSea: merged blade fields, three patches, three draw calls.
        var patches = new[]
        {
            new Vector3(-24f, 0f, -14f), new Vector3(27f, 0f, 16f), new Vector3(2f, 0f, -44f)
        };
        var patchCols = new[] { new Color(0.3f, 0.68f, 0.32f), new Color(0.38f, 0.72f, 0.3f), new Color(0.24f, 0.6f, 0.34f) };
        for (int i = 0; i < patches.Length; i++)
        {
            var mesh = ProceduralFactory.GrassFieldMesh(Scaled(900), 26f, 6f, patches[i], 3000 + i * 131);
            ProceduralFactory.MeshObject(_root, "GrassSea", Vector3.zero, ProceduralFactory.Mat(patchCols[i]), mesh, collide: false, isStatic: true);
        }

        int trees = Scaled(20);
        for (int i = 0; i < trees; i++)
        {
            float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
            float r = 14f + (float)rnd.NextDouble() * 62f;
            CreateTree(new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r), 1.1f + (float)rnd.NextDouble() * 0.7f, trunkMat, leafMat, rnd);
        }

        // Flowers + pond + a small stone circle (some stones destructible).
        Material[] flowerMats =
        {
            ProceduralFactory.Mat(new Color(1f, 0.55f, 0.75f), false, 0.4f),
            ProceduralFactory.Mat(new Color(1f, 0.9f, 0.35f), false, 0.4f),
            ProceduralFactory.Mat(new Color(0.95f, 0.95f, 1f), false, 0.3f),
        };
        for (int i = 0; i < Scaled(22); i++)
        {
            float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
            float r = 10f + (float)rnd.NextDouble() * 55f;
            var p = new Vector3(Mathf.Cos(a) * r, 0.32f, Mathf.Sin(a) * r);
            ProceduralFactory.Sphere(_root, "Flower", p, new Vector3(0.34f, 0.34f, 0.34f), flowerMats[rnd.Next(3)], collide: false, castShadow: false, isStatic: true);
        }

        ProceduralFactory.Cylinder(_root, "Pond", new Vector3(-21f, 0.05f, 19f), new Vector3(15f, 0.1f, 15f), pondMat, collide: false, castShadow: false, isStatic: true);
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.PI / 3f;
            ProceduralFactory.Sphere(_root, "PondStone", new Vector3(-21f + Mathf.Cos(a) * 7.6f, 0.25f, 19f + Mathf.Sin(a) * 7.6f),
                new Vector3(1.5f, 0.7f, 1.2f), stoneMat, collide: true, isStatic: true);
        }

        for (int i = 0; i < 7; i++)
        {
            float a = i * Mathf.PI * 2f / 7f;
            var p = new Vector3(21f + Mathf.Cos(a) * 6f, 1.1f, -21f + Mathf.Sin(a) * 6f);
            var rot = new Vector3((float)(rnd.NextDouble() * 14 - 7), -a * Mathf.Rad2Deg, (float)(rnd.NextDouble() * 14 - 7));
            if (i < 3) CreateDestructibleBlock(_root, p, new Vector3(1.4f, 2.4f, 0.9f), stoneMat, 60f, rot);
            else ProceduralFactory.Box(_root, "StandingStone", p, new Vector3(1.4f, 2.4f, 0.9f), stoneMat, rot, collide: true, isStatic: true);
        }
    }

    // ------------------------------------------------------------ night stones
    private void BuildNightStones(WorldDef def, System.Random rnd)
    {
        CommonGround(def);
        Material stoneMat = ProceduralFactory.Mat(new Color(0.32f, 0.36f, 0.46f));
        Material stoneDark = ProceduralFactory.Mat(new Color(0.22f, 0.26f, 0.36f));
        Material crystalMat = ProceduralFactory.Mat(new Color(0.45f, 0.85f, 1f), false, 1.5f);
        Material crystal2Mat = ProceduralFactory.Mat(new Color(0.65f, 0.5f, 1f), false, 1.4f);

        // Standing-stone circle behind the plaza.
        for (int i = 0; i < 9; i++)
        {
            float a = i * Mathf.PI * 2f / 9f;
            float h = 4.5f + (float)rnd.NextDouble() * 2.5f;
            var p = new Vector3(Mathf.Cos(a) * 15f, h * 0.5f, -16f + Mathf.Sin(a) * 15f);
            var rot = new Vector3((float)(rnd.NextDouble() * 16 - 8), -a * Mathf.Rad2Deg + 90f, (float)(rnd.NextDouble() * 16 - 8));
            if (i % 3 == 0) CreateDestructibleBlock(_root, p, new Vector3(2.2f, h, 1.2f), stoneMat, 95f, rot);
            else ProceduralFactory.Box(_root, "Menhir", p, new Vector3(2.2f, h, 1.2f), i % 2 == 0 ? stoneMat : stoneDark, rot, collide: true, isStatic: true);
        }

        // Broken columns.
        for (int i = 0; i < Scaled(8); i++)
        {
            float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
            float r = 20f + (float)rnd.NextDouble() * 50f;
            var p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            if (rnd.NextDouble() < 0.4f)
            {
                ProceduralFactory.Cylinder(_root, "FallenColumn", p + new Vector3(0f, 0.55f, 0f), new Vector3(1.1f, 3.4f, 1.1f), stoneDark,
                    new Vector3(90f, (float)(rnd.NextDouble() * 360), 0f), collide: true, isStatic: true);
            }
            else
            {
                float h = 1.5f + (float)rnd.NextDouble() * 2f;
                ProceduralFactory.Cylinder(_root, "BrokenColumn", p + new Vector3(0f, h * 0.5f, 0f), new Vector3(1.1f, h, 1.1f), stoneMat, collide: true, isStatic: true);
            }
        }

        // Glowing crystals (some destructible).
        for (int i = 0; i < Scaled(14); i++)
        {
            float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
            float r = 12f + (float)rnd.NextDouble() * 58f;
            var p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            float s = 0.7f + (float)rnd.NextDouble() * 1.1f;
            Material m = rnd.NextDouble() < 0.6 ? crystalMat : crystal2Mat;
            var rot = new Vector3((float)(rnd.NextDouble() * 36 - 18), (float)(rnd.NextDouble() * 360), (float)(rnd.NextDouble() * 36 - 18));
            if (i < 5)
            {
                var root = new GameObject("CrystalDestructible");
                root.transform.SetParent(_root, false);
                root.transform.localPosition = p + new Vector3(0f, s * 0.55f, 0f);
                root.transform.localEulerAngles = rot;
                var group = root.AddComponent<DestructibleBuilding>();
                Buildings.Add(group);
                var seg = ProceduralFactory.Cone(root.transform, "Crystal", Vector3.zero, new Vector3(s, s * 1.5f, s), m, collide: true);
                var comp = seg.AddComponent<DestructibleSegment>();
                comp.Init(group, 0, 40f);
                group.Register(comp);
            }
            else
            {
                ProceduralFactory.Cone(_root, "Crystal", p + new Vector3(0f, s * 0.55f, 0f), new Vector3(s, s * 1.5f, s), m, rot, collide: false, castShadow: false, isStatic: true);
            }
        }

        BuildStormWall(new Vector3(-56f, 7f, 30f), -15f);

        // The risen moon.
        Material moonMat = ProceduralFactory.Mat(new Color(0.92f, 0.95f, 1f), true);
        ProceduralFactory.Sphere(_root, "Moon", new Vector3(-68f, 56f, -100f), new Vector3(17f, 17f, 17f), moonMat, collide: false, castShadow: false, isStatic: true);
    }

    // ------------------------------------------------------------ aureole
    private void BuildAureole(WorldDef def, System.Random rnd)
    {
        CommonGround(def);
        Material rockMat = ProceduralFactory.Mat(new Color(0.62f, 0.5f, 0.34f));
        Material goldMat = ProceduralFactory.Mat(new Color(1f, 0.8f, 0.3f), false, 1.3f);
        Material leafMat = ProceduralFactory.Mat(new Color(0.85f, 0.68f, 0.3f));
        Material trunkMat = ProceduralFactory.Mat(new Color(0.4f, 0.3f, 0.2f));
        Material pillarMat = ProceduralFactory.MatAlpha(new Color(1f, 0.85f, 0.45f), 0.32f, true);

        // Floating-isle underside.
        ProceduralFactory.Cone(_root, "IsleUnderside", new Vector3(0f, -30f, 0f), new Vector3(150f, 62f, 150f), rockMat,
            new Vector3(180f, 0f, 0f), collide: false, castShadow: false, isStatic: true);

        // The great ring in the golden sky.
        var ring = ProceduralFactory.Torus(_root, "AureoleRing", new Vector3(0f, 54f, -25f), 52f, 1.5f, goldMat, new Vector3(64f, 0f, 0f), isStatic: true);
        _spinners.Add(ring.transform);

        // Drifting islets with trees / crystals.
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.PI / 3f + 0.4f;
            float r = 46f + (i % 3) * 12f;
            var p = new Vector3(Mathf.Cos(a) * r, -6f + (i % 3) * 7f, Mathf.Sin(a) * r - 10f);
            ProceduralFactory.Cone(_root, "IsletUnder", p + new Vector3(0f, -5f, 0f), new Vector3(15f, 10f, 15f), rockMat, new Vector3(180f, 0f, 0f), collide: false, castShadow: false, isStatic: true);
            ProceduralFactory.Cylinder(_root, "IsletTop", p, new Vector3(15f, 1.6f, 15f), ProceduralFactory.Mat(def.Ground), collide: true, isStatic: true);
            if (i % 2 == 0) CreateTree(p + new Vector3(2f, 0.8f, 1f), 0.9f, trunkMat, leafMat, rnd);
            else ProceduralFactory.Cone(_root, "IsletCrystal", p + new Vector3(0f, 2.2f, 0f), new Vector3(1.6f, 3.4f, 1.6f), goldMat, collide: false, castShadow: false, isStatic: true);
        }

        // Golden trees on the main isle.
        for (int i = 0; i < Scaled(9); i++)
        {
            float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
            float r = 16f + (float)rnd.NextDouble() * 52f;
            CreateTree(new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r), 1f + (float)rnd.NextDouble() * 0.5f, trunkMat, leafMat, rnd);
        }

        // Light pillars around the plaza + destructible gold blocks.
        var pillarSpots = new[] { new Vector3(-9f, 0f, -6f), new Vector3(9f, 0f, -6f), new Vector3(-9f, 0f, -24f), new Vector3(9f, 0f, -24f) };
        for (int i = 0; i < pillarSpots.Length; i++)
        {
            ProceduralFactory.Cylinder(_root, "LightPillar", pillarSpots[i] + new Vector3(0f, 9f, 0f), new Vector3(0.5f, 18f, 0.5f), pillarMat, collide: false, castShadow: false, isStatic: true);
            ProceduralFactory.Box(_root, "PillarBase", pillarSpots[i] + new Vector3(0f, 0.5f, 0f), new Vector3(1.6f, 1f, 1.6f), goldMat, collide: true, isStatic: true);
        }
        for (int i = 0; i < Scaled(6); i++)
        {
            float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
            float r = 18f + (float)rnd.NextDouble() * 44f;
            var p = new Vector3(Mathf.Cos(a) * r, 1.1f, Mathf.Sin(a) * r);
            CreateDestructibleBlock(_root, p, new Vector3(2.2f, 2.2f, 2.2f), goldMat, 65f, new Vector3(0f, 45f, 0f));
        }
    }
}

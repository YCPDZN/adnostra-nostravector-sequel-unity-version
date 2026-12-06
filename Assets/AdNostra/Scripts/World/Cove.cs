using UnityEngine;

namespace AdNostra
{
    // Hawthorne's Cove and the Iron Resolve: the loyalists' own way between Antarctica and the African mainland.
    //
    // The Talina lands at Ad-Nostra's Harbour, which is town: the Legends attack a loyalist there on sight. So Terra
    // Imperia keeps a boat of its own, the Iron Resolve, an old patrol launch crewed by Hawthorne's people. In Antarctica
    // she lies along the west side of the Ice Shelf Landing's pier; on the mainland she ties up at an old smugglers'
    // jetty at the west end of the seafront, under the rampart's western bastion: Hawthorne's Cove. The cove is outside
    // town (Game.InTown), so the Legends don't come for anyone there, it has a beacon, and a loyalist who lands there
    // rises there after falling. Only Hawthorne's own may board (Game.Systems.cs: OpenResolve).
    public partial class World
    {
        public const float COVE_X = -314, COVE_LEN = 42;                                  // the jetty: its line, and how far out it runs
        public static readonly Vector3 COVE = new Vector3(COVE_X, 0, SHORE - 14);         // the cove (its zone takes in the jetty and the seafront at its head)
        public static readonly Vector3 RESOLVE_N = new Vector3(COVE_X, 0, SHORE - COVE_LEN + 4);   // the end of the cove's jetty
        public static readonly Vector3 RESOLVE_S = new Vector3(-1.8f, 0, ANT_SHORE + 36);           // on the Landing's pier, at the Resolve's gangway

        void CoveZone() => zones.Add(new Zone { id = "cove", name = "HAWTHORNE'S COVE", sub = "A smugglers' jetty below the west bastion · outside town", c = COVE, r = 30, safe = true });

        void Cove()
        {
            Color wood = new Color(0.3f, 0.22f, 0.15f), iron = new Color(0.2f, 0.2f, 0.22f), crimson = new Color(0.48f, 0.06f, 0.08f), gold = new Color(0.86f, 0.68f, 0.28f);
            var lamp = Mats.Glow(0xff3b2b, 1.5f);
            // the jetty, weathered, out from the promenade over the water
            batch.Add(MeshKit.Box(), new Vector3(COVE_X, -0.12f, SHORE - COVE_LEN / 2 + 1), Quaternion.identity, new Vector3(3.6f, 0.25f, COVE_LEN + 2), painted, wood);
            for (float z = SHORE - 3; z > SHORE - COVE_LEN; z -= 6)
                foreach (float x in new[] { -1.6f, 1.6f }) batch.Add(MeshKit.Cylinder(0.18f, 0.18f, 3, 6), new Vector3(COVE_X + x, -1.5f, z), Quaternion.identity, Vector3.one, painted, wood * 0.75f, false);
            foreach (float x in new[] { -1.55f, 1.55f }) batch.Add(MeshKit.Cylinder(0.2f, 0.24f, 0.7f, 8), new Vector3(COVE_X + x, 0.35f, SHORE - COVE_LEN + 1), Quaternion.identity, Vector3.one, metal, iron);   // bollards
            // at its head: two posts with crimson lanterns, and the cove's name between them, both ways
            foreach (float x in new[] { -2.3f, 2.3f })
            {
                Cyl(new Vector3(COVE_X + x, 1.6f, SHORE + 3), 0.1f, 0.12f, 3.2f, iron, 8, true, metal);
                batch.Add(MeshKit.Sphere(8, 5), new Vector3(COVE_X + x, 3.35f, SHORE + 3), Quaternion.identity, Vector3.one * 0.32f, lamp, null, false);
            }
            batch.Add(MeshKit.Box(), new Vector3(COVE_X, 2.7f, SHORE + 3), Quaternion.identity, new Vector3(4.4f, 0.7f, 0.08f), painted, new Color(0.1f, 0.1f, 0.11f));
            Text3D("HAWTHORNE'S COVE", new Vector3(COVE_X, 2.7f, SHORE + 3.06f), Quaternion.Euler(0, 180, 0), 0.035f, gold);   // read from the seafront
            Text3D("HAWTHORNE'S COVE", new Vector3(COVE_X, 2.7f, SHORE + 2.94f), Quaternion.identity, 0.035f, gold);           // and coming off the boat
            // the Resolve's sign at the jetty's end
            Text3D("IRON RESOLVE · ANTARCTICA", RESOLVE_N + new Vector3(0, 3.2f, 3), Quaternion.Euler(0, 180, 0), 0.045f, new Color(1f, 0.45f, 0.4f));
            batch.Add(MeshKit.Cylinder(0.08f, 0.1f, 3, 6), RESOLVE_N + new Vector3(-1.5f, 1.5f, 3), Quaternion.identity, Vector3.one, metal, iron);
            // crates under tarps, coiled rope, a rack of oars: a smuggler's landing
            foreach (var (x, z, s, c) in new[] { (COVE_X - 15f, SHORE + 7f, 1.3f, wood), (COVE_X - 16.6f, SHORE + 5.2f, 1f, wood * 1.2f), (COVE_X + 13f, SHORE + 7f, 1.2f, wood) })
                Box(new Vector3(x, s / 2, z), Vector3.one * s, c, Random.Range(-10f, 10f));
            batch.Add(MeshKit.Box(), new Vector3(COVE_X - 15.6f, 1.35f, SHORE + 6.2f), Quaternion.Euler(0, 8, 0), new Vector3(3, 0.08f, 3.4f), painted, new Color(0.22f, 0.26f, 0.2f));   // a tarp
            batch.Add(MeshKit.Torus(0.4f, 0.09f, 5, 14), new Vector3(COVE_X + 2.6f, 0.1f, SHORE - 6), Quaternion.Euler(90, 0, 0), Vector3.one, painted, new Color(0.62f, 0.52f, 0.36f), false);
            // the Iron Resolve, alongside the jetty, bow to the sea
            IronResolve("Iron Resolve (at Hawthorne's Cove)", new Vector3(COVE_X - 6.2f, -0.9f, SHORE - 24), 180);
            batch.Add(MeshKit.Box(), new Vector3(COVE_X - 2.6f, 0.45f, SHORE - 24), Quaternion.Euler(0, 0, -20), new Vector3(1.8f, 0.12f, 1.3f), metal, iron);   // the gangway

            // and her southern berth, along the west side of the Ice Shelf Landing's pier (the Talina lies to the east)
            IronResolve("Iron Resolve (at the Ice Shelf Landing)", new Vector3(-11, ANT_SEA_Y + 2, ANT_SHORE + 36), 0);
            float gx0 = -7.8f, gy0 = ANT_SEA_Y + 2 + 2.1f, gx1 = -3.1f, gy1 = 0;   // a steel stair, up the 8 m from her deck to the pier
            float len = Mathf.Sqrt((gx1 - gx0) * (gx1 - gx0) + (gy1 - gy0) * (gy1 - gy0)), ang = Mathf.Atan2(gy1 - gy0, gx1 - gx0) * Mathf.Rad2Deg;
            batch.Add(MeshKit.Box(), new Vector3((gx0 + gx1) / 2, (gy0 + gy1) / 2, ANT_SHORE + 36), Quaternion.Euler(0, 0, ang), new Vector3(len, 0.15f, 1.2f), metal, iron);
            Text3D("IRON RESOLVE · HAWTHORNE'S COVE", RESOLVE_S + new Vector3(1.8f, 3.2f, 3), Quaternion.identity, 0.04f, new Color(1f, 0.45f, 0.4f));
            batch.Add(MeshKit.Cylinder(0.08f, 0.1f, 3, 6), RESOLVE_S + new Vector3(-0.6f, 1.5f, 3), Quaternion.identity, Vector3.one, metal, iron);
            batch.Add(MeshKit.Box(), RESOLVE_S + new Vector3(1.8f, 3.2f, 3.04f), Quaternion.identity, new Vector3(5.2f, 0.6f, 0.06f), painted, new Color(0.1f, 0.1f, 0.11f));
        }

        // Terra Imperia's last patrol launch: a gunmetal hull with a crimson stripe, a wheelhouse, an old deck gun and the
        // Imperia's colours at the mast
        void IronResolve(string name, Vector3 at, float yawDeg)
        {
            var s = new GameObject(name).transform; s.SetParent(root, false);
            s.SetPositionAndRotation(at, Quaternion.Euler(0, yawDeg, 0));
            var hull = Mats.Solid(new Color(0.17f, 0.18f, 0.2f), 0.45f, 0.45f); var crim = Mats.Solid(new Color(0.5f, 0.07f, 0.09f), 0.1f, 0.4f);
            var gold = Mats.Solid(new Color(0.86f, 0.68f, 0.28f), 0.8f, 0.6f); var deck = Mats.Solid(new Color(0.28f, 0.29f, 0.31f), 0.3f, 0.4f);
            MeshKit.Part(s, MeshKit.Box(), hull, Vector3.zero, new Vector3(6.5f, 4, 22));
            MeshKit.Part(s, MeshKit.Box(), hull, new Vector3(0, 0, 11), new Vector3(4.6f, 4, 4.6f), Quaternion.Euler(0, 45, 0));            // the bow
            MeshKit.Part(s, MeshKit.Box(), crim, new Vector3(0, 1.1f, 0), new Vector3(6.6f, 0.5f, 22.1f));
            MeshKit.Part(s, MeshKit.Box(), crim, new Vector3(0, 1.1f, 11), new Vector3(4.7f, 0.5f, 4.7f), Quaternion.Euler(0, 45, 0));
            MeshKit.Part(s, MeshKit.Box(), deck, new Vector3(0, 2.05f, 0), new Vector3(6.2f, 0.1f, 21.6f));
            MeshKit.Part(s, MeshKit.Box(), hull, new Vector3(0, 3.6f, -4), new Vector3(4, 3, 6));                                           // the wheelhouse
            MeshKit.Part(s, MeshKit.Box(), Mats.Glow(0xffb070, 1.1f), new Vector3(0, 4.2f, -0.95f), new Vector3(3.4f, 0.6f, 0.1f), null, false);
            MeshKit.Part(s, MeshKit.Box(), crim, new Vector3(0, 5.15f, -4), new Vector3(4.2f, 0.12f, 6.2f));
            MeshKit.Part(s, MeshKit.Cylinder(0.9f, 1.1f, 0.9f, 10), hull, new Vector3(0, 2.55f, 6.5f), Vector3.one);                          // the deck gun
            MeshKit.Part(s, MeshKit.Box(), hull, new Vector3(0, 2.8f, 8.4f), new Vector3(0.25f, 0.25f, 3.2f));
            MeshKit.Part(s, MeshKit.Sphere(8, 6), Mats.Glow(0xfff0c0, 1.4f), new Vector3(0, 5.5f, -1.3f), Vector3.one * 0.45f, null, false);    // the searchlight
            MeshKit.Part(s, MeshKit.Cylinder(0.08f, 0.12f, 5, 6), deck, new Vector3(0, 7.6f, -5.5f), Vector3.one);                              // the mast and its flag
            MeshKit.Part(s, MeshKit.Box(), crim, new Vector3(0.85f, 9.4f, -5.5f), new Vector3(1.6f, 1, 0.04f));
            MeshKit.Part(s, MeshKit.Octahedron(), gold, new Vector3(0.85f, 9.4f, -5.47f), new Vector3(0.22f, 0.34f, 0.06f));
            MeshKit.Merge(s);
        }
    }
}

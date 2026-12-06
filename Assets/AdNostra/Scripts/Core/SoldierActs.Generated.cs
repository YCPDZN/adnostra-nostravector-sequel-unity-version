// Generated from src/soldier.js (ACT_SRC, COMBOS, HINTS) of the browser version. Do not edit by hand.
using System.Collections.Generic;

namespace AdNostra
{
    public static partial class SoldierActs
    {
        static void Define()
        {
            Add("slashA", 0.52f, new Dictionary<string, float[]> {
                { "uarmR.x", new[] { 0f, -0.3f, 0.3f, -0.6f, 0.55f, -1.45f, 1f, -0.3f } },
                { "uarmR.z", new[] { 0f, -0.2f, 0.3f, -1.25f, 0.55f, 0.45f, 1f, -0.15f } },
                { "farmR.x", new[] { 0f, -0.6f, 0.3f, -1.5f, 0.55f, -0.25f, 1f, -0.6f } },
                { "chest.y", new[] { 0f, 0f, 0.3f, -0.6f, 0.55f, 0.65f, 1f, 0f } },
                { "spine.x", new[] { 0f, 0.1f, 0.3f, 0.05f, 0.55f, 0.3f, 1f, 0.1f } },
                { "uarmL.x", new[] { 0f, -0.5f, 1f, -0.5f } },
                { "farmL.x", new[] { 0f, -1.5f, 1f, -1.5f } },
                { "uarmL.z", new[] { 0f, 0.3f, 1f, 0.3f } },
            });
            Add("slashB", 0.5f, new Dictionary<string, float[]> {
                { "uarmR.x", new[] { 0f, -0.4f, 0.3f, -1.3f, 0.55f, -0.9f, 1f, -0.3f } },
                { "uarmR.z", new[] { 0f, 0.2f, 0.3f, 0.55f, 0.55f, -1.45f, 1f, -0.15f } },
                { "farmR.x", new[] { 0f, -0.6f, 0.3f, -1.7f, 0.55f, -0.2f, 1f, -0.6f } },
                { "chest.y", new[] { 0f, 0f, 0.3f, 0.6f, 0.55f, -0.7f, 1f, 0f } },
                { "spine.x", new[] { 0f, 0.1f, 0.55f, 0.28f, 1f, 0.1f } },
                { "uarmL.x", new[] { 0f, -0.5f, 1f, -0.5f } },
                { "farmL.x", new[] { 0f, -1.5f, 1f, -1.5f } },
                { "uarmL.z", new[] { 0f, 0.3f, 1f, 0.3f } },
            });
            Add("heavy", 0.62f, new Dictionary<string, float[]> {
                { "uarmR.x", new[] { 0f, -0.3f, 0.38f, -2.85f, 0.6f, -0.75f, 1f, -0.3f } },
                { "farmR.x", new[] { 0f, -0.5f, 0.38f, -0.7f, 0.6f, -0.1f, 1f, -0.5f } },
                { "uarmL.x", new[] { 0f, -0.4f, 0.38f, -2.7f, 0.6f, -0.8f, 1f, -0.4f } },
                { "farmL.x", new[] { 0f, -1f, 0.38f, -0.9f, 0.6f, -0.2f, 1f, -1f } },
                { "uarmR.z", new[] { 0f, -0.1f, 0.6f, 0.25f, 1f, -0.1f } },
                { "uarmL.z", new[] { 0f, 0.1f, 0.6f, -0.25f, 1f, 0.1f } },
                { "spine.x", new[] { 0f, 0.05f, 0.38f, -0.3f, 0.6f, 0.5f, 1f, 0.05f } },
                { "chest.x", new[] { 0f, 0f, 0.38f, -0.15f, 0.6f, 0.2f, 1f, 0f } },
                { "hipsY", new[] { 0f, 0f, 0.5f, 0f, 0.62f, -0.16f, 1f, 0f } },
            });
            Add("stabR", 0.36f, new Dictionary<string, float[]> {
                { "uarmR.x", new[] { 0f, -0.4f, 0.3f, 0.35f, 0.55f, -1.5f, 1f, -0.4f } },
                { "farmR.x", new[] { 0f, -1.2f, 0.3f, -2f, 0.55f, -0.15f, 1f, -1.2f } },
                { "uarmR.z", new[] { 0f, -0.2f, 0.55f, 0.2f, 1f, -0.2f } },
                { "chest.y", new[] { 0f, 0f, 0.3f, -0.35f, 0.55f, 0.5f, 1f, 0f } },
                { "spine.x", new[] { 0f, 0.15f, 0.55f, 0.35f, 1f, 0.15f } },
            });
            Add("spin", 0.55f, new Dictionary<string, float[]> {
                { "uarmR.z", new[] { 0f, -0.3f, 0.2f, -1.4f, 0.8f, -1.4f, 1f, -0.3f } },
                { "uarmL.z", new[] { 0f, 0.3f, 0.2f, 1.4f, 0.8f, 1.4f, 1f, 0.3f } },
                { "farmR.x", new[] { 0f, -1f, 0.2f, -0.1f, 0.8f, -0.1f, 1f, -1f } },
                { "farmL.x", new[] { 0f, -1f, 0.2f, -0.1f, 0.8f, -0.1f, 1f, -1f } },
                { "pivY", new[] { 0f, 0f, 0.85f, 6.283185f, 1f, 6.283185f } },
                { "hipsY", new[] { 0f, 0f, 0.3f, -0.14f, 0.8f, -0.14f, 1f, 0f } },
            });
            Add("cast", 0.55f, new Dictionary<string, float[]> {
                { "uarmR.x", new[] { 0f, -0.3f, 0.3f, -1.6f, 0.75f, -1.55f, 1f, -0.3f } },
                { "farmR.x", new[] { 0f, -0.7f, 0.3f, -0.1f, 0.75f, -0.15f, 1f, -0.7f } },
                { "uarmR.z", new[] { 0f, -0.15f, 0.3f, 0.15f, 1f, -0.15f } },
                { "chest.y", new[] { 0f, 0f, 0.3f, -0.4f, 0.75f, -0.35f, 1f, 0f } },
                { "uarmL.x", new[] { 0f, -0.4f, 0.3f, -0.9f, 0.75f, -0.9f, 1f, -0.4f } },
                { "farmL.x", new[] { 0f, -0.8f, 0.3f, -1.5f, 0.75f, -1.5f, 1f, -0.8f } },
                { "uarmL.z", new[] { 0f, 0.2f, 0.3f, 0.45f, 1f, 0.2f } },
                { "spine.x", new[] { 0f, 0.05f, 0.3f, 0.2f, 1f, 0.05f } },
                { "handR.x", new[] { 0f, 0f, 0.3f, 1.5f, 0.75f, 1.5f, 1f, 0f } },
            });
            Add("lance", 0.8f, new Dictionary<string, float[]> {
                { "uarmR.x", new[] { 0f, -0.3f, 0.45f, 0.3f, 0.62f, -1.6f, 0.85f, -1.6f, 1f, -0.3f } },
                { "farmR.x", new[] { 0f, -0.7f, 0.45f, -1.9f, 0.62f, -0.05f, 1f, -0.7f } },
                { "uarmL.x", new[] { 0f, -0.3f, 0.45f, 0.3f, 0.62f, -1.6f, 0.85f, -1.6f, 1f, -0.3f } },
                { "farmL.x", new[] { 0f, -0.7f, 0.45f, -1.9f, 0.62f, -0.05f, 1f, -0.7f } },
                { "uarmR.z", new[] { 0f, -0.1f, 0.62f, 0.3f, 1f, -0.1f } },
                { "uarmL.z", new[] { 0f, 0.1f, 0.62f, -0.3f, 1f, 0.1f } },
                { "chest.y", new[] { 0f, 0f, 0.45f, -0.5f, 0.62f, 0.1f, 1f, 0f } },
                { "spine.x", new[] { 0f, 0.05f, 0.45f, -0.1f, 0.62f, 0.3f, 1f, 0.05f } },
                { "hipsY", new[] { 0f, 0f, 0.45f, -0.12f, 0.62f, -0.05f, 1f, 0f } },
            });
            Add("slam", 0.75f, new Dictionary<string, float[]> {
                { "pivDY", new[] { 0f, 0f, 0.3f, 0.55f, 0.5f, -0.45f, 0.8f, -0.45f, 1f, 0f } },
                { "pivX", new[] { 0f, 0f, 0.3f, -0.2f, 0.5f, 0.35f, 0.8f, 0.35f, 1f, 0f } },
                { "uarmR.x", new[] { 0f, -0.3f, 0.3f, -2.9f, 0.5f, -0.9f, 0.8f, -0.9f, 1f, -0.3f } },
                { "uarmL.x", new[] { 0f, -0.3f, 0.3f, -2.9f, 0.5f, -0.9f, 0.8f, -0.9f, 1f, -0.3f } },
                { "farmR.x", new[] { 0f, -0.5f, 0.3f, -0.4f, 0.5f, -0.1f, 1f, -0.5f } },
                { "farmL.x", new[] { 0f, -0.5f, 0.3f, -0.4f, 0.5f, -0.1f, 1f, -0.5f } },
                { "thighL.x", new[] { 0f, 0f, 0.3f, -1.2f, 0.5f, -1.4f, 0.8f, -1.4f, 1f, 0f } },
                { "shinL.x", new[] { 0f, 0f, 0.3f, 1.8f, 0.5f, 1.7f, 0.8f, 1.7f, 1f, 0f } },
                { "thighR.x", new[] { 0f, 0f, 0.3f, -0.6f, 0.5f, 0.2f, 0.8f, 0.2f, 1f, 0f } },
                { "shinR.x", new[] { 0f, 0f, 0.3f, 1.4f, 0.5f, 1.3f, 0.8f, 1.3f, 1f, 0f } },
                { "spine.x", new[] { 0f, 0f, 0.3f, -0.3f, 0.5f, 0.4f, 0.8f, 0.4f, 1f, 0f } },
            });
            Add("guard", 0.7f, new Dictionary<string, float[]> {
                { "uarmR.x", new[] { 0f, -0.3f, 0.25f, -1.35f, 0.8f, -1.35f, 1f, -0.3f } },
                { "uarmL.x", new[] { 0f, -0.3f, 0.25f, -1.35f, 0.8f, -1.35f, 1f, -0.3f } },
                { "uarmR.z", new[] { 0f, -0.1f, 0.25f, 0.35f, 0.8f, 0.35f, 1f, -0.1f } },
                { "uarmL.z", new[] { 0f, 0.1f, 0.25f, -0.35f, 0.8f, -0.35f, 1f, 0.1f } },
                { "farmR.x", new[] { 0f, -0.5f, 0.25f, -1.9f, 0.8f, -1.9f, 1f, -0.5f } },
                { "farmL.x", new[] { 0f, -0.5f, 0.25f, -1.9f, 0.8f, -1.9f, 1f, -0.5f } },
                { "hipsY", new[] { 0f, 0f, 0.25f, -0.15f, 0.8f, -0.15f, 1f, 0f } },
                { "spine.x", new[] { 0f, 0f, 0.25f, 0.2f, 0.8f, 0.2f, 1f, 0f } },
            });
            Add("heal", 0.9f, new Dictionary<string, float[]> {
                { "uarmR.z", new[] { 0f, -0.1f, 0.3f, -1.9f, 0.8f, -1.9f, 1f, -0.1f } },
                { "uarmL.z", new[] { 0f, 0.1f, 0.3f, 1.9f, 0.8f, 1.9f, 1f, 0.1f } },
                { "uarmR.x", new[] { 0f, -0.2f, 0.3f, -0.4f, 1f, -0.2f } },
                { "uarmL.x", new[] { 0f, -0.2f, 0.3f, -0.4f, 1f, -0.2f } },
                { "farmR.x", new[] { 0f, -0.5f, 0.3f, -0.2f, 1f, -0.5f } },
                { "farmL.x", new[] { 0f, -0.5f, 0.3f, -0.2f, 1f, -0.5f } },
                { "spine.x", new[] { 0f, 0f, 0.3f, -0.2f, 0.8f, -0.2f, 1f, 0f } },
                { "neck.x", new[] { 0f, 0f, 0.3f, -0.4f, 0.8f, -0.4f, 1f, 0f } },
            });
            Add("reapA", 0.72f, new Dictionary<string, float[]> {
                { "chest.y", new[] { 0f, 0.3f, 0.3f, 0.7f, 0.46f, 0.1f, 0.6f, -0.7f, 0.78f, -0.75f, 1f, 0.3f } },
                { "hips.y", new[] { 0f, 0.1f, 0.3f, 0.3f, 0.6f, -0.25f, 1f, 0.1f } },
                { "spine.x", new[] { 0f, 0.15f, 0.3f, 0.05f, 0.6f, 0.3f, 1f, 0.15f } },
                { "uarmR.x", new[] { 0f, -0.4f, 0.3f, -0.6f, 0.46f, -1.1f, 0.6f, -1f, 0.78f, -0.6f, 1f, -0.4f } },
                { "uarmR.z", new[] { 0f, -0.15f, 0.3f, -0.3f, 0.46f, 0.15f, 0.6f, 0.4f, 0.78f, 0.2f, 1f, -0.15f } },
                { "farmR.x", new[] { 0f, -0.35f, 0.3f, -0.6f, 0.46f, -0.3f, 0.6f, -0.2f, 0.78f, -0.3f, 1f, -0.35f } },
                { "handR.x", new[] { 0f, 0.35f, 0.3f, 0.3f, 0.46f, 0.7f, 0.6f, 0.9f, 0.78f, 0.4f, 1f, 0.35f } },
                { "handR.z", new[] { 0f, 0f, 0.3f, 0.6f, 0.46f, -0.3f, 0.6f, -1.2f, 0.78f, -1.6f, 1f, 0f } },
                { "hipsY", new[] { 0f, -0.1f, 0.3f, -0.08f, 0.62f, -0.18f, 1f, -0.1f } },
            });
            Add("reapB", 0.68f, new Dictionary<string, float[]> {
                { "chest.y", new[] { 0f, 0.3f, 0.28f, -0.75f, 0.5f, 0.2f, 0.68f, 0.75f, 1f, 0.3f } },
                { "hips.y", new[] { 0f, 0.1f, 0.28f, -0.25f, 0.68f, 0.3f, 1f, 0.1f } },
                { "spine.x", new[] { 0f, 0.15f, 0.28f, 0.3f, 0.68f, 0.05f, 1f, 0.15f } },
                { "uarmR.x", new[] { 0f, -0.4f, 0.28f, -0.6f, 0.5f, -1.2f, 0.68f, -0.8f, 1f, -0.4f } },
                { "uarmR.z", new[] { 0f, -0.15f, 0.28f, 0.2f, 0.5f, -0.1f, 0.68f, -0.3f, 1f, -0.15f } },
                { "farmR.x", new[] { 0f, -0.35f, 0.28f, -0.3f, 0.5f, -0.4f, 0.68f, -0.6f, 1f, -0.35f } },
                { "handR.x", new[] { 0f, 0.35f, 0.28f, 0.4f, 0.5f, 0.5f, 0.68f, 0.3f, 1f, 0.35f } },
                { "handR.z", new[] { 0f, 0f, 0.28f, -1.6f, 0.5f, 0.4f, 0.68f, 0.6f, 1f, 0f } },
                { "hipsY", new[] { 0f, -0.1f, 0.28f, -0.16f, 1f, -0.1f } },
            });
            Add("shoot", 0.32f, new Dictionary<string, float[]> {
                { "uarmR.x", new[] { 0f, -1.3f, 0.12f, -1.48f, 0.45f, -1.32f, 1f, -1.3f } },
                { "farmR.x", new[] { 0f, -0.3f, 0.12f, -0.42f, 1f, -0.3f } },
                { "handR.x", new[] { 0f, 0f, 0.12f, -0.1f, 1f, 0f } },
                { "chest.x", new[] { 0f, 0f, 0.12f, -0.07f, 1f, 0f } },
                { "neck.x", new[] { 0f, 0f, 0.12f, 0.05f, 1f, 0f } },
            });
            Add("harvest", 0.88f, new Dictionary<string, float[]> {
                { "chest.y", new[] { 0f, 0.3f, 0.4f, 0.25f, 0.62f, 0f, 1f, 0.3f } },
                { "chest.x", new[] { 0f, 0f, 0.4f, -0.15f, 0.62f, 0.2f, 0.8f, 0.2f, 1f, 0f } },
                { "spine.x", new[] { 0f, 0.15f, 0.4f, -0.2f, 0.62f, 0.5f, 0.8f, 0.5f, 1f, 0.15f } },
                { "uarmR.x", new[] { 0f, -0.4f, 0.4f, -2f, 0.62f, -0.9f, 0.8f, -0.7f, 1f, -0.4f } },
                { "uarmR.z", new[] { 0f, -0.15f, 0.4f, 0.25f, 0.62f, 0.3f, 1f, -0.15f } },
                { "farmR.x", new[] { 0f, -0.35f, 0.4f, -0.4f, 0.62f, -0.2f, 0.8f, -0.3f, 1f, -0.35f } },
                { "handR.x", new[] { 0f, 0.35f, 0.4f, 1.3f, 0.62f, 1.2f, 0.8f, 1.6f, 1f, 0.35f } },
                { "handR.z", new[] { 0f, 0f, 0.4f, 0.1f, 0.62f, -0.4f, 0.8f, -0.3f, 1f, 0f } },
                { "hipsY", new[] { 0f, -0.1f, 0.45f, -0.04f, 0.64f, -0.24f, 0.8f, -0.24f, 1f, -0.1f } },
            });
            Add("wave", 1.2f, new Dictionary<string, float[]> {
                { "uarmR.z", new[] { 0f, -0.1f, 0.2f, -2.5f, 0.85f, -2.5f, 1f, -0.1f } },
                { "farmR.z", new[] { 0f, 0f, 0.2f, -0.5f, 0.35f, 0.2f, 0.5f, -0.5f, 0.65f, 0.2f, 0.85f, -0.3f, 1f, 0f } },
                { "farmR.x", new[] { 0f, -0.3f, 0.2f, -0.4f, 1f, -0.3f } },
                { "neck.y", new[] { 0f, 0f, 0.2f, -0.2f, 1f, 0f } },
            });
            Add("salute", 1.3f, new Dictionary<string, float[]> {
                { "uarmR.x", new[] { 0f, -0.2f, 0.25f, -0.9f, 0.8f, -0.9f, 1f, -0.2f } },
                { "uarmR.z", new[] { 0f, -0.1f, 0.25f, 0.25f, 0.8f, 0.25f, 1f, -0.1f } },
                { "farmR.x", new[] { 0f, -0.4f, 0.25f, -2.2f, 0.8f, -2.2f, 1f, -0.4f } },
                { "farmR.y", new[] { 0f, 0f, 0.25f, 0.6f, 0.8f, 0.6f, 1f, 0f } },
                { "neck.x", new[] { 0f, 0f, 0.3f, 0.35f, 0.75f, 0.35f, 1f, 0f } },
                { "spine.x", new[] { 0f, 0f, 0.3f, 0.1f, 0.75f, 0.1f, 1f, 0f } },
            });
        }

        public static readonly Dictionary<string, string[]> Combos = new Dictionary<string, string[]> {
            { "blade", new[] { "slashA", "slashB", "heavy" } },
            { "greatsword", new[] { "slashA", "heavy", "slashB", "heavy" } },
            { "daggers", new[] { "stabR", "stabL", "stabR", "spin" } },
            { "twinblades", new[] { "slashA", "stabL", "slashB", "stabL", "spin" } },
            { "staff", new[] { "cast" } },
            { "scythe", new[] { "reapA", "reapB", "reapA", "harvest" } },
            { "gun", new[] { "shoot" } },
            { "rifle", new[] { "shootRifle" } },
            { "none", new[] { "slashA", "slashB" } },
        };

        public static readonly Dictionary<string, string> Hints = new Dictionary<string, string> {
            { "lightA", "slashA" },
            { "lightB", "slashB" },
            { "stabA", "stabR" },
            { "stabB", "stabL" },
            { "heavyH", "heavy" },
            { "spinH", "spin" },
            { "riposte", "heavy" },
            { "slam", "slam" },
            { "guard", "guard" },
            { "shootRifle", "shootRifle" },
            { "restore", "heal" },
            { "bolt", "cast" },
            { "chain", "cast" },
            { "lance", "lance" },
            { "judge", "heavy" },
            { "wave", "wave" },
            { "salute", "salute" },
            { "cast", "cast" },
            { "blink", "spin" },
        };
    }
}

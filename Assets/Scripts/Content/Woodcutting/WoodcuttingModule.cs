using Epacenur.Core;

namespace Epacenur.Content
{
    /// Woodcutting: trees from normal to yew, their logs, and a hatchet of each metal. Better trees grow
    /// deeper in the wilderness (each tree's Spawns), and each has a biome it likes.
    public sealed class WoodcuttingModule : IContentModule
    {
        public const string Skill = "woodcutting", Logs = "logs", OakLogs = "oak_logs", WillowLogs = "willow_logs",
            MapleLogs = "maple_logs", YewLogs = "yew_logs", BronzeHatchet = "bronze_hatchet",
            Tree = "tree", Birch = "birch_tree", Pine = "pine_tree", DeadTree = "dead_tree", Blossom = "blossom_tree", Oak = "oak_tree", Willow = "willow_tree", Maple = "maple_tree", Yew = "yew_tree";

        /// A small axe pointing forward (+z) from the grip.
        public static Model Axe(Rgb head) => new Model()
            .Cube(0f, 0f, 0.25f, 0.05f, 0.05f, 0.6f, Looks.Handle)
            .Cube(0f, 0.08f, 0.5f, 0.03f, 0.2f, 0.14f, head);

        public void Register(ContentDb db)
        {
            db.Skill(Skill, "Woodcutting", new Rgb(0.35f, 0.75f, 0.3f), new Icon(22f)  // a hatchet
                .Turned(9.75f, 1f, 2.5f, 20f, Rgb.Wood, -40f).Turned(9.75f, 1f, 8f, 6f, Rgb.Steel, -40f));

            var end = new Rgb(0.85f, 0.7f, 0.45f);
            LogItem(db, Logs, "Logs", "A number of wooden logs.", 4, new Rgb(0.55f, 0.36f, 0.18f), end);
            LogItem(db, OakLogs, "Oak logs", "Logs cut from an oak tree.", 20, new Rgb(0.6f, 0.45f, 0.25f), new Rgb(0.88f, 0.76f, 0.52f));
            LogItem(db, WillowLogs, "Willow logs", "Logs cut from a willow tree.", 16, new Rgb(0.5f, 0.42f, 0.28f), new Rgb(0.85f, 0.8f, 0.6f));
            LogItem(db, MapleLogs, "Maple logs", "Logs cut from a maple tree.", 45, new Rgb(0.62f, 0.32f, 0.16f), new Rgb(0.9f, 0.68f, 0.45f));
            LogItem(db, YewLogs, "Yew logs", "Logs cut from a yew tree.", 160, new Rgb(0.4f, 0.24f, 0.14f), new Rgb(0.78f, 0.55f, 0.38f));

            // A hatchet of each metal: better ones chop faster (OSRS levels to use them).
            foreach (var m in Metals.All)
            {
                var hatchet = db.Item(m.ItemId("hatchet"), m.Name + " hatchet", "A woodcutter's hatchet.", m.Value(16), m.Colour);
                hatchet.ToolType = "hatchet";
                hatchet.ToolTier = m.Tier;
                if (m.ToolLevel > 1)
                    hatchet.Requires.Add(new SkillReq(Skill, m.ToolLevel));
                hatchet.Icon = new Icon()
                    .Turned(18.5f, 7f, 3f, 27f, Rgb.Wood, -35f).Turned(18.5f, 6f, 11f, 4f, m.Colour, -35f)
                    .Turned(18.5f, 10f, 11f, 4f, m.Colour, -35f).Turned(27f, 5f, 3f, 10f, m.Colour * 1.25f, -35f);
                hatchet.HeldModel = Axe(m == Metals.Bronze ? new Rgb(0.6f, 0.62f, 0.66f) : m.Colour);
                hatchet.GroundModel = Looks.OnGround(hatchet.HeldModel);
            }

            // Trees (OSRS levels, xp, and chances with a bronze hatchet), and where they grow: the wilderness level
            // from which they grow anywhere, and a biome where they're commoner (from a lower level).
            var trunk = new Rgb(0.42f, 0.28f, 0.15f);
            TreeNode(db, Tree, "Tree", "One of the most common trees in the land.", Logs, "logs", 1, 25, 64, 200, 3, 6, 12f,
                trunk, new Rgb(0.22f, 0.55f, 0.2f), 1f, 0, 6, Biome.Meadow, 0);
            Kin(db, Birch, "Birch", "A slender tree with pale bark.", new Rgb(0.86f, 0.84f, 0.78f), new Rgb(0.48f, 0.7f, 0.3f), 0.9f,
                new SpawnRule { Weight = 4, Biome = Biome.Meadow }, new SpawnRule { Weight = 3.5, Biome = Biome.Woodland });
            Kin(db, Pine, "Pine tree", "A tall pine, smelling of resin.", new Rgb(0.42f, 0.25f, 0.15f), new Rgb(0.14f, 0.36f, 0.2f), 1.15f,
                new SpawnRule { Weight = 12, Biome = Biome.Highlands }, new SpawnRule { Weight = 1.5, Biome = Biome.Woodland });
            Kin(db, Blossom, "Blossom tree", "Covered in pink blossom.", new Rgb(0.38f, 0.26f, 0.2f), new Rgb(0.95f, 0.62f, 0.75f), 0.95f,
                new SpawnRule { Weight = 2.5, Biome = Biome.Meadow });
            Kin(db, DeadTree, "Dead tree", "This tree has long since died.", new Rgb(0.36f, 0.31f, 0.26f), new Rgb(0.36f, 0.31f, 0.26f), 1f,
                new SpawnRule { Weight = 5, Biome = Biome.Wasteland }, new SpawnRule { Weight = 0.6, Biome = Biome.Highlands });
            TreeNode(db, Oak, "Oak", "A beautiful old oak.", OakLogs, "oak logs", 15, 37.5, 32, 100, 3, 8, 14f,
                new Rgb(0.4f, 0.3f, 0.18f), new Rgb(0.27f, 0.5f, 0.18f), 1.25f, 0, 2.5, Biome.Woodland, 0);
            TreeNode(db, Willow, "Willow", "A droopy tree.", WillowLogs, "willow logs", 30, 67.5, 16, 50, 3, 10, 14f,
                new Rgb(0.45f, 0.38f, 0.25f), new Rgb(0.45f, 0.62f, 0.3f), 1.1f, 3, 2, Biome.Marsh, 0);
            TreeNode(db, Maple, "Maple tree", "It's a maple tree.", MapleLogs, "maple logs", 45, 100, 8, 25, 3, 10, 35f,
                new Rgb(0.4f, 0.24f, 0.13f), new Rgb(0.82f, 0.38f, 0.12f), 1.2f, 10, 1.5, Biome.Woodland, 6);
            TreeNode(db, Yew, "Yew", "A tough-looking yew tree.", YewLogs, "yew logs", 60, 175, 4, 12, 4, 12, 60f,
                new Rgb(0.32f, 0.2f, 0.12f), new Rgb(0.12f, 0.32f, 0.14f), 1.4f, 20, 0.8, Biome.Wasteland, 18);
        }

        static void LogItem(ContentDb db, string id, string name, string examine, int value, Rgb bark, Rgb end)
        {
            var logs = db.Item(id, name, examine, value, bark);
            logs.Icon = Looks.LogIcon(bark, end);
            logs.GroundModel = Looks.LogModel(bark, end);
        }

        /// A tree: a trunk flaring into roots, with a leafy crown (which shakes when chopped), then a stump for a while.
        static NodeDef TreeNode(ContentDb db, string id, string name, string examine, string logs, string logName, int level, double xp,
            int low, int high, int minLives, int maxLives, float respawn, Rgb trunk, Rgb leaf, float size, int minDanger, double weight,
            Biome likes, int likesFrom)
        {
            var crown = id == Oak ? OakCrown(leaf) : id == Willow ? WillowCrown(leaf) : id == Maple ? MapleCrown(leaf)
                : id == Yew ? YewCrown(leaf) : id == Birch ? BirchCrown(leaf) : id == Pine ? PineCrown(leaf) : id == Blossom ? BlossomCrown(leaf)
                : id == DeadTree ? DeadCrown(leaf) : RoundCrown(leaf);
            float h = 2.5f * size;
            var node = new NodeDef
            {
                Id = id, Name = name, Action = "Chop down", Examine = examine,
                EmptyName = "Tree stump", EmptyExamine = "This tree has been cut down.",
                Skill = Skill, ToolType = "hatchet",
                Yields = new[] { new NodeYield { ItemId = logs, Level = level, Xp = xp, LowChance = low, HighChance = high, Message = "You get some " + logName + "." } },
                AttemptTicks = 4, FirstPersonTicks = 2, MinLives = minLives, MaxLives = maxLives, RespawnSeconds = respawn, Look = NodeLook.Tree,
                Model = Trunk(trunk, size, h, id == Oak, id != Pine).Child(crown, 0f, h, 0f, scale: size, name: "crown"),
                EmptyModel = new Model()
                    .Include(Roots(trunk, size))
                    .Cylinder(0f, 0.18f, 0f, 0.42f * size, 0.18f, 0.42f * size, trunk).Of(Finish.Bark)
                    .Cylinder(0f, 0.365f, 0f, 0.36f * size, 0.01f, 0.36f * size, new Rgb(0.78f, 0.64f, 0.42f))
                    .Cylinder(0f, 0.367f, 0f, 0.2f * size, 0.01f, 0.2f * size, new Rgb(0.68f, 0.54f, 0.34f)),  // a growth ring
                StartMessage = "You swing your axe at the tree.",
                NeedToolMessage = "You need a hatchet you can use to chop down this tree.",
                FullMessage = "Your inventory is too full to hold any more logs.",
                LevelMessage = "You need a Woodcutting level of {0} to chop down this tree.",
            };
            node.Spawns.Add(new SpawnRule { On = Terrain.Tree, MinDanger = minDanger, Weight = weight });
            node.Spawns.Add(new SpawnRule { On = Terrain.Tree, MinDanger = likesFrom, Weight = weight * 1.5, Biome = likes });
            db.Add(node);
            return node;
        }

        /// The everyday trees' kin, for logs like a plain tree's: birches in the meadows and woods, pines up in
        /// the highlands, blossom trees in the meadows, and dead trees in the wasteland. Each grows only where it
        /// belongs.
        static void Kin(ContentDb db, string id, string name, string examine, Rgb trunk, Rgb leaf, float size, params SpawnRule[] where)
        {
            var node = TreeNode(db, id, name, examine, Logs, "logs", 1, 25, 64, 200, 3, 6, 12f, trunk, leaf, size, 0, 0, Biome.Meadow, 0);
            node.Spawns.Clear();
            foreach (var w in where)
            {
                w.On = Terrain.Tree;
                node.Spawns.Add(w);
            }
        }

        /// Four roots spreading out from the foot of the trunk.
        static Model Roots(Rgb bark, float size)
        {
            var m = new Model();
            for (int i = 0; i < 5; i++)
            {
                // Each leans in from the ground outside the trunk to the trunk's side.
                float a = i * 72f + 20f, r = 0.24f * size, rad = a * (float)System.Math.PI / 180f;
                m.Cone((float)System.Math.Sin(rad) * r, 0.16f * size, (float)System.Math.Cos(rad) * r, 0.24f * size, 0.62f * size, 0.2f * size, bark * 0.9f)
                 .Turn(-24f - i % 2 * 8f, a, 0f).Of(Finish.Bark);
            }
            return m;
        }

        /// A trunk narrowing as it rises, on up into the crown, with a branch or two reaching out.
        static Model Trunk(Rgb bark, float size, float h, bool branchy, bool forks)
        {
            float r = 0.36f * size;  // the trunk's width
            var m = new Model().Include(Roots(bark, size))
                .Cylinder(0f, h * 0.45f, 0f, r * 0.9f, h * 0.48f, r * 0.9f, bark)
                .Cone(0f, h * 0.42f, 0f, r * 1.5f, h * 0.95f, r * 1.5f, bark)  // the foot, spreading out of the cylinder
                .Cylinder(0f, h * 1.05f, r * 0.05f, r * 0.62f, h * 0.17f, r * 0.62f, bark).Turn(2f, 0f, 2f);
            if (forks)
                m.Cylinder(r * 1.2f, h * 0.88f, 0f, 0.12f * size, 0.5f * size, 0.12f * size, bark).Turn(0f, 0f, -48f)
                .Cylinder(-r, h * 0.95f, r * 0.6f, 0.11f * size, 0.45f * size, 0.11f * size, bark).Turn(30f, 0f, 42f);
            if (branchy)
                m.Cylinder(0f, h * 0.8f, -r * 1.3f, 0.14f * size, 0.6f * size, 0.14f * size, bark).Turn(-52f, 0f, 0f);
            return m.AllOf(Finish.Bark);
        }

        /// A mass of leaves, `wide` by `high` round a point: clumps all over it, darker underneath and in its heart and
        /// lighter on top, so the crown has some depth.
        static Model Canopy(Model m, Rgb leaf, float y, float wide, float high, int count, float clump, int seed, Finish kind = Finish.Leaf)
        {
            m.Leaves(0f, y, 0f, wide * 1.1f, high * 1.1f, wide * 1.1f, leaf * 0.5f, kind).Turn(0f, seed * 50f, 0f);
            for (int i = 0; i < count; i++)
            {
                float up = 1f - 2f * (i + 0.5f) / count, r = (float)System.Math.Sqrt(1f - up * up), a = i * 2.4f + seed;
                float jitter = ((i * 7 + seed * 3) % 5) / 4f - 0.5f, s = clump * (0.92f + jitter * 0.3f);
                m.Leaves((float)System.Math.Cos(a) * r * wide * 0.5f, y + up * high * 0.5f, (float)System.Math.Sin(a) * r * wide * 0.5f, s, s * 0.88f, s,
                    leaf * (0.86f + up * 0.16f + jitter * 0.14f), kind).Turn(jitter * 40f, a * 57.3f, 0f);
            }
            return m;
        }

        /// A plain tree's crown: a round mass of leaves.
        static Model RoundCrown(Rgb leaf) => Canopy(Canopy(new Model(), leaf, 0.35f, 1.35f, 1.1f, 11, 1.15f, 1), leaf * 1.08f, 1.05f, 0.6f, 0.4f, 4, 0.95f, 3);

        /// An oak's: broad and lumpy, wider than it is tall.
        static Model OakCrown(Rgb leaf) => Canopy(Canopy(new Model(), leaf, 0.3f, 2.1f, 1f, 16, 1.2f, 3), leaf * 1.07f, 0.95f, 1.15f, 0.5f, 6, 1.05f, 5);

        /// A willow's: a dome with long strands hanging all round it, nearly to the ground.
        static Model WillowCrown(Rgb leaf) =>
            Canopy(new Model(), leaf, 0.55f, 1.5f, 0.8f, 10, 1.1f, 2)
                .Fronds(0f, -0.35f, 0f, 2.3f, 2.2f, 2.3f, leaf)
                .Fronds(0f, -0.15f, 0f, 1.7f, 2f, 1.7f, leaf * 0.82f).Turn(0f, 17f, 0f)
                .Fronds(0f, 0.1f, 0f, 2f, 1.5f, 2f, leaf * 1.1f).Turn(0f, 9f, 0f);

        /// A maple's: a tall crown in autumn reds, oranges and golds.
        static Model MapleCrown(Rgb leaf)
        {
            var red = new Rgb(0.72f, 0.2f, 0.1f);
            var gold = new Rgb(0.92f, 0.62f, 0.15f);
            var m = Canopy(new Model(), leaf, 0.45f, 1.4f, 1.3f, 9, 1.1f, 2);
            Canopy(m, red, 0.55f, 1.3f, 1.2f, 5, 0.95f, 5);
            return Canopy(m, gold, 1.2f, 0.7f, 0.6f, 5, 0.8f, 4);
        }

        /// A birch's: light and airy, small clumps of leaves spread high and loose.
        static Model BirchCrown(Rgb leaf) => Canopy(Canopy(new Model(), leaf, 0.5f, 1.05f, 1.3f, 10, 0.78f, 6), leaf * 1.1f, 1.45f, 0.45f, 0.6f, 4, 0.6f, 2);

        /// A pine's: tiers of drooping boughs, each narrower than the one below, to a sharp top.
        static Model PineCrown(Rgb leaf)
        {
            var m = new Model().Cylinder(0f, 0.9f, 0f, 0.16f, 1.5f, 0.16f, new Rgb(0.33f, 0.25f, 0.18f)).Of(Finish.Bark);
            for (int k = 0; k < 8; k++)
            {
                float w = 2.5f - k * 0.29f;
                m.Boughs(0f, -0.75f + k * 0.47f, 0f, w, 0.75f, w, leaf * (0.85f + k * 0.05f)).Turn(0f, k * 23f, 0f);
            }
            return m.Boughs(0f, 2.95f, 0f, 0.42f, 0.9f, 0.42f, leaf * 1.2f);
        }

        /// A blossom tree's: a round crown thick with pink flowers, a few green leaves showing through.
        static Model BlossomCrown(Rgb blossom)
        {
            var m = Canopy(new Model(), new Rgb(0.4f, 0.55f, 0.28f), 0.3f, 1.2f, 0.9f, 4, 0.95f, 4);
            Canopy(m, blossom, 0.4f, 1.5f, 1.05f, 13, 1.05f, 2, Finish.Petal);
            return Canopy(m, blossom * 1.08f, 1.05f, 0.6f, 0.4f, 4, 0.85f, 7, Finish.Petal);
        }

        /// A dead tree's: bare, crooked branches.
        static Model DeadCrown(Rgb bark)
        {
            var m = new Model();
            for (int i = 0; i < 7; i++)
            {
                float a = i * 51.4f + (i % 2) * 17f, rad = a * (float)System.Math.PI / 180f, sin = (float)System.Math.Sin(rad), cos = (float)System.Math.Cos(rad);
                float len = 0.6f + (i % 3) * 0.2f, lean = 38f + (i % 3) * 12f, up = -0.3f + (i % 3) * 0.3f;
                m.Cylinder(sin * 0.35f, up, cos * 0.35f, 0.1f, len, 0.1f, bark * (0.9f + (i % 2) * 0.1f)).Turn(lean * cos, 0f, -lean * sin);
                m.Cylinder(sin * 0.9f, up + 0.65f, cos * 0.9f, 0.055f, 0.36f, 0.055f, bark * 0.9f).Turn(-20f * cos, 0f, 20f * sin);
                m.Cylinder(sin * 0.75f + cos * 0.16f, up + 0.5f, cos * 0.75f - sin * 0.16f, 0.04f, 0.3f, 0.04f, bark * 0.85f).Turn(20f * cos + 50f * sin, 0f, -20f * sin + 50f * cos);
            }
            return m.Cylinder(0f, 0.3f, 0f, 0.14f, 0.75f, 0.14f, bark).AllOf(Finish.Bark);
        }

        /// A yew's: dark and dense, in shaggy tiers narrowing to a point.
        static Model YewCrown(Rgb leaf)
        {
            var m = new Model();
            for (int k = 0; k < 4; k++)
                Canopy(m, leaf * (0.9f + k * 0.07f), -0.25f + k * 0.62f, 1.6f - k * 0.38f, 0.4f, 9 - k * 2, 0.95f - k * 0.08f, k + 1, Finish.Needle);
            return m.Leaves(0f, 2.25f, 0f, 0.6f, 0.9f, 0.6f, leaf * 1.2f, Finish.Needle);
        }
    }
}

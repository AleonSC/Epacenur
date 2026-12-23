using UnityEngine;

namespace Epacenur.Runtime
{
    /// Day and night: the sun crosses the sky, which goes gold and rose at dawn and dusk and dark blue at night, and a
    /// dim blue moon lights the world until morning. A whole day takes CycleMinutes of play. It sets the light and
    /// what the shaders need to know of the sky, the air and the clouds (Resources/Epacenur/EpacenurWorld.cginc).
    public sealed class DayNight
    {
        public const float CycleMinutes = 24f;  // one in-game hour a real minute
        const float SunriseAt = 0.25f;          // 06:00

        /// 0 at midnight, 0.25 at sunrise, 0.5 at noon, 0.75 at sunset.
        public float Time;
        /// Days since the world began.
        public int Day;

        readonly Light sun;
        readonly Camera cam;

        // The sky overhead and at the horizon (which far things fade into), and the glow round the sun.
        static readonly Color DayTop = new Color(0.2f, 0.43f, 0.78f), DayLow = new Color(0.64f, 0.81f, 0.97f), DayGlow = new Color(0.55f, 0.5f, 0.38f);
        static readonly Color DuskTop = new Color(0.27f, 0.32f, 0.55f), DuskLow = new Color(0.86f, 0.62f, 0.53f), DuskGlow = new Color(1f, 0.62f, 0.3f);
        static readonly Color NightTop = new Color(0.03f, 0.05f, 0.13f), NightLow = new Color(0.1f, 0.14f, 0.25f);
        // The light from the whole sky, from the horizon, and back up off the ground.
        static readonly Color DayAbove = new Color(0.52f, 0.61f, 0.75f), DayAround = new Color(0.5f, 0.52f, 0.54f), DayBelow = new Color(0.36f, 0.34f, 0.28f);
        static readonly Color DuskAbove = new Color(0.44f, 0.45f, 0.6f), DuskAround = new Color(0.5f, 0.42f, 0.42f), DuskBelow = new Color(0.32f, 0.26f, 0.23f);
        static readonly Color NightAbove = new Color(0.3f, 0.37f, 0.56f), NightAround = new Color(0.23f, 0.28f, 0.43f), NightBelow = new Color(0.13f, 0.16f, 0.24f);
        static readonly Color SunColour = new Color(1f, 0.95f, 0.84f), LowSunColour = new Color(1f, 0.6f, 0.32f), MoonColour = new Color(0.55f, 0.68f, 1f);
        static readonly Color LampLight = new Color(1f, 0.66f, 0.27f);

        public DayNight(Light sun, Camera cam, float time, int day)
        {
            this.sun = sun;
            this.cam = cam;
            Time = time;
            Day = day;
            Apply();
        }

        public void Update(float dt)
        {
            Time += dt / (CycleMinutes * 60f);
            if (Time >= 1f)
            {
                Time -= 1f;
                Day++;
            }
            Apply();
        }

        /// "14:05".
        public string Clock
        {
            get
            {
                int minutes = (int)(Time * 24f * 60f);
                return (minutes / 60).ToString("00") + ":" + (minutes % 60).ToString("00");
            }
        }

        public bool IsNight => Height < -0.05f;
        /// Lamps go on a little before sunset and off a little after sunrise.
        public bool LampsLit => Height < 0.12f;

        /// How high the sun is: 1 overhead at noon, 0 on the horizon, -1 at midnight.
        float Height => Mathf.Sin((Time - SunriseAt) * Mathf.PI * 2f);

        static readonly Color CaveDark = new Color(0.02f, 0.02f, 0.026f), CaveAmbient = new Color(0.27f, 0.25f, 0.28f);

        /// Underground (in a dungeon): no sun or sky, only the torches, your own light and a little ambient glow.
        public bool Underground;

        /// The weather (WeatherFx sets these, 0..1): how overcast (a greyer, duller sky, softer shadows), how
        /// misty or thick with rain (the fog closes in), and a lightning flash.
        public float Overcast, Mist, Flash;
        static readonly Color CloudSky = new Color(0.56f, 0.6f, 0.65f), MistColour = new Color(0.74f, 0.76f, 0.78f);

        /// How far you can see on a clear day: past the last hills.
        public const float WorldEdge = 850f;
        float lamps;      // how brightly windows are lit
        Vector2 drift;    // how far the clouds have blown

        void Apply()
        {
            if (Underground)
            {
                cam.backgroundColor = CaveDark;
                AllRound(CaveAmbient, CaveAmbient, CaveAmbient * 0.7f);
                Sky(CaveDark, CaveDark, Color.black, Vector3.up, 0f, 0f);
                Air(CaveDark, 5f, 0.085f, 0f);
                Shader.SetGlobalVector("_EpCloud", new Vector4(2f, 0f, 0f, 0f));
                Shader.SetGlobalVector("_EpLamps", Vector4.zero);
                sun.intensity = 0f;
                return;
            }
            float h = Height;
            float day = Smooth(-0.14f, 0.3f, h);            // 0 at night, 1 in full day
            float dusk = Smooth(0.34f, 0.03f, Mathf.Abs(h + 0.01f)) * (1f - Overcast * 0.75f);  // near the horizon
            float light = 0.12f + 0.88f * day;

            // The sky's colours; clouds grey it over, and mist whitens it (by day).
            Color top = Color.Lerp(Color.Lerp(NightTop, DayTop, day), DuskTop, dusk * 0.7f);
            Color low = Color.Lerp(Color.Lerp(NightLow, DayLow, day), DuskLow, dusk * 0.8f);
            top = Color.Lerp(top, CloudSky * light * 0.8f, Overcast * 0.85f);
            low = Color.Lerp(low, CloudSky * light, Overcast * 0.8f);
            top = Color.Lerp(top, MistColour * light, Mist * 0.7f);
            low = Color.Lerp(low, MistColour * light, Mist * 0.6f);
            var flash = new Color(0.9f, 0.92f, 1f);
            top = Color.Lerp(top, flash, Flash * 0.6f);
            low = Color.Lerp(low, flash, Flash * 0.7f);
            var glow = Color.Lerp(DayGlow, DuskGlow, dusk) * (Smooth(-0.16f, 0.04f, h) * (1f - Overcast * 0.9f) * (1f - Mist * 0.7f));

            // Where the sun really is (it goes on below the horizon), and the moon across from it.
            float yaw = Time * 360f - 90f, up = h * 65f, moonUp = Mathf.Max(12f, -h * 50f);
            var toSun = -(Quaternion.Euler(up, yaw, 0f) * Vector3.forward);
            var toMoon = -(Quaternion.Euler(moonUp, yaw + 180f, 0f) * Vector3.forward);
            Sky(top, low, glow, toSun, Smooth(-0.06f, 0.02f, h) * (1f - Overcast), 1f);
            float stars = Smooth(-0.02f, -0.22f, h);
            Shader.SetGlobalVector("_EpMoonDir", new Vector4(toMoon.x, toMoon.y, toMoon.z, stars * (1f - Overcast * 0.9f)));
            Shader.SetGlobalVector("_EpStars", new Vector4(stars * (1f - Overcast), Time * Mathf.PI * 2f, 0f, 0f));

            // The air: far hills go pale, and mist and rain close in.
            Air(low, Mathf.Lerp(18f, 1f, Mist), Mathf.Lerp(0.00155f, 0.05f, Mathf.Pow(Mist, 1.7f)) * (1f + Overcast * 0.6f), WorldEdge);

            // The clouds: scattered ones on a fair day, all of it when it's overcast.
            drift += new Vector2(0.0011f, 0.0006f) * UnityEngine.Time.deltaTime;
            Shader.SetGlobalVector("_EpCloud", new Vector4(Mathf.Lerp(0.53f, 0.22f, Overcast), 0.42f * (1f - Overcast * 0.7f) * Smooth(0.02f, 0.3f, h), Mathf.Repeat(drift.x, 1f), Mathf.Repeat(drift.y, 1f)));
            var sunny = Color.Lerp(Color.Lerp(new Color(0.16f, 0.2f, 0.32f), new Color(1f, 0.98f, 0.95f), day), new Color(1f, 0.72f, 0.55f), dusk * 0.8f);
            var shady = Color.Lerp(Color.Lerp(new Color(0.07f, 0.09f, 0.17f), new Color(0.63f, 0.7f, 0.8f), day), new Color(0.5f, 0.4f, 0.5f), dusk * 0.7f);
            Set("_EpCloudLit", Color.Lerp(sunny, CloudSky * light * 1.12f, Overcast * 0.85f), Mathf.Lerp(0.88f, 0.96f, Overcast));
            Set("_EpCloudDark", Color.Lerp(shady, CloudSky * light * 0.72f, Overcast * 0.85f), 1f);

            // Light from all round.
            float grey = 1f - Overcast * 0.15f;
            var white = Color.white * (Flash * 0.6f);
            AllRound(Color.Lerp(Color.Lerp(NightAbove, DayAbove, day), DuskAbove, dusk * 0.6f) * grey + white,
                Color.Lerp(Color.Lerp(NightAround, DayAround, day), DuskAround, dusk * 0.6f) * grey + white,
                Color.Lerp(Color.Lerp(NightBelow, DayBelow, day), DuskBelow, dusk * 0.6f) * grey + white);

            // Windows are lit from dusk till dawn.
            lamps = Mathf.MoveTowards(lamps, LampsLit ? 1f : 0f, UnityEngine.Time.deltaTime / 4f);
            Set("_EpLamps", LampLight, 0f, lamps * 1.3f);

            // The sun swings from east to west; after dark the moon takes over, low in the south.
            sun.shadowStrength = 1f - Overcast * 0.7f;
            if (h > -0.05f)
            {
                sun.transform.rotation = Quaternion.Euler(Mathf.Max(5f, up), yaw, 0f);
                sun.color = Color.Lerp(LowSunColour, SunColour, Smooth(0f, 0.45f, h));
                sun.intensity = Mathf.Lerp(1.1f, 1.38f, Smooth(0f, 0.4f, h)) * Smooth(-0.05f, 0.1f, h) * (1f - Overcast * 0.68f);
            }
            else
            {
                sun.transform.rotation = Quaternion.Euler(moonUp, yaw + 180f, 0f);
                sun.color = MoonColour;
                sun.intensity = 0.62f * Smooth(-0.05f, -0.25f, h) * (1f - Overcast * 0.6f);
            }
        }

        /// Sets a colour every shader can see, in the space they work in.
        static void Set(string name, Color c, float a, float by = 1f)
        {
            c = Visuals.Working(c);
            Shader.SetGlobalVector(name, new Vector4(c.r * by, c.g * by, c.b * by, a));
        }

        void Sky(Color top, Color low, Color glow, Vector3 toSun, float disc, float shown)
        {
            cam.backgroundColor = low;
            Set("_EpSkyTop", top, 1f);
            Set("_EpSkyLow", low, 1f);
            Set("_EpSkyGlow", glow, 1f, 0.75f);
            Set("_EpSunDisc", Color.Lerp(LowSunColour, SunColour, Smooth(0f, 0.3f, toSun.y)), 1f, disc * 14f);
            Shader.SetGlobalVector("_EpSunDir", new Vector4(toSun.x, toSun.y, toSun.z, shown));
        }

        /// How far you can see: clear for `from` tiles, then `thick`er with every tile. (Unity's own fog is kept the
        /// same, for anything without the game's shaders.)
        static void Air(Color colour, float from, float thick, float edge)
        {
            Shader.SetGlobalVector("_EpAir", new Vector4(from, thick, edge, 0f));
            RenderSettings.fogColor = colour;
            RenderSettings.fogDensity = thick;
        }

        static void AllRound(Color above, Color around, Color below)
        {
            RenderSettings.ambientSkyColor = above;
            RenderSettings.ambientEquatorColor = around;
            RenderSettings.ambientGroundColor = below;
        }

        static float Smooth(float from, float to, float x)
        {
            float t = Mathf.Clamp01((x - from) / (to - from));
            return t * t * (3f - 2f * t);
        }
    }
}

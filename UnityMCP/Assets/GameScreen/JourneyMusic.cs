using UnityEngine;
using HiddenVillage;

// One 2D source survives scene loads. Film audio and the game's sound effects keep their own sources.
public sealed class JourneyMusic : MonoBehaviour
{
    const float FadeOut = 2f, Silence = 1.5f, FadeIn = 1.2f, Settle = 2.5f;

    sealed class Song
    {
        public readonly string path;
        public readonly float gain, lead, tail;
        public Song(string path, float gain, float lead, float tail)
        {
            this.path = path;
            this.gain = gain;
            this.lead = lead;
            this.tail = tail;
        }
    }

    // Match integrated loudness near -25 LUFS. Account for quiet padding at each end in seconds.
    static readonly Song Still = new("Journey/Music/Calm Minimal Version", 0.279f, 0.0f, 0.7f);
    static readonly Song Altar = new("Journey/Music/Ethereal 遠古石壇", 0.367f, 0.0f, 1.6f);
    static readonly Song Whisper = new("Journey/Music/仙境輕吟", 0.343f, 0.0f, 1.8f);
    static readonly Song FieldWalk = new("Journey/Music/原野漫步", 0.343f, 0.0f, 2.6f);
    static readonly Song Bell = new("Journey/Music/古剎晨鐘", 0.331f, 0.1f, 2.2f);
    static readonly Song Tea = new("Journey/Music/古鎮午茶", 0.331f, 0.0f, 1.5f);
    static readonly Song Gathering = new("Journey/Music/古韻雅集", 0.275f, 0.0f, 1.1f);
    static readonly Song Panorama = new("Journey/Music/山河繪卷", 0.324f, 0.0f, 2.6f);
    static readonly Song Storm = new("Journey/Music/山雨欲來", 0.313f, 0.8f, 2.4f);
    static readonly Song MarketDawn = new("Journey/Music/市集晨曦", 0.285f, 0.9f, 2.5f);
    static readonly Song Stars = new("Journey/Music/星夜微風", 0.327f, 0.0f, 1.0f);
    static readonly Song Piano = new("Journey/Music/春櫻鋼琴曲", 0.343f, 0.5f, 1.6f);
    static readonly Song SpringRain = new("Journey/Music/春雨落櫻", 0.316f, 1.0f, 2.4f);
    static readonly Song Pines = new("Journey/Music/松風高嶺", 0.309f, 0.0f, 1.5f);
    static readonly Song Woods = new("Journey/Music/林深靜謐", 0.343f, 0.0f, 2.5f);
    static readonly Song Peach = new("Journey/Music/桃源幽境", 0.355f, 0.0f, 1.9f);
    static readonly Song Pavilion = new("Journey/Music/水榭星辰", 0.389f, 0.0f, 2.1f);
    static readonly Song Veil = new("Journey/Music/水簾秘境", 0.302f, 0.3f, 2.2f);
    static readonly Song Pagoda = new("Journey/Music/湖心亭台", 0.347f, 0.0f, 2.6f);
    static readonly Song Moon = new("Journey/Music/湖心月影", 0.316f, 0.3f, 2.5f);
    static readonly Song Mist = new("Journey/Music/煙雨湖畔", 0.327f, 0.0f, 1.7f);
    static readonly Song Hollow = new("Journey/Music/空山聽風", 0.560f, 0.0f, 0.9f);
    static readonly Song Bamboo = new("Journey/Music/竹林清風", 0.385f, 0.0f, 2.2f);
    static readonly Song Harp = new("Journey/Music/箜篌仙境", 0.316f, 0.0f, 1.7f);
    static readonly Song RedRock = new("Journey/Music/紅岩峽谷", 0.295f, 0.8f, 2.6f);
    static readonly Song Flowers = new("Journey/Music/花間流水", 0.272f, 1.3f, 0.8f);
    static readonly Song Blossom = new("Journey/Music/落櫻春風", 0.313f, 0.0f, 2.1f);
    static readonly Song Pasture = new("Journey/Music/邊境牧歌", 0.347f, 1.8f, 1.8f);
    static readonly Song Path = new("Journey/Music/鄉間小徑", 0.302f, 0.6f, 2.2f);
    static readonly Song RainBamboo = new("Journey/Music/雨打竹林", 0.442f, 0.0f, 2.6f);
    static readonly Song RainTown = new("Journey/Music/雨落古鎮", 0.367f, 0.0f, 2.2f);
    static readonly Song Clouds = new("Journey/Music/雲深不知處", 0.316f, 0.0f, 2.5f);
    static readonly Song Wind = new("Journey/Music/風過山脊", 0.327f, 0.0f, 1.7f);
    static readonly Song Wheel = new("WindOverWaterwheel", 0.372f, 0.2f, 1.3f);

    static readonly Song[] Title = { Wheel, Panorama, Peach, Gathering };
    static readonly Song[] Lake = { Pagoda, Moon, Pavilion, Mist, Flowers };
    static readonly Song[] Island = { Bell, Harp, Pavilion, Moon };
    static readonly Song[] Town = { Tea, MarketDawn, Gathering, Path };
    static readonly Song[] Market = { MarketDawn, Tea, Gathering };
    static readonly Song[] Mill = { Wheel, Flowers, Still, Path };
    static readonly Song[] Avenue = { Blossom, Piano, Flowers };
    static readonly Song[] Thicket = { Bamboo, Hollow, Woods };
    static readonly Song[] Forest = { Woods, Peach, Bamboo, Still };
    static readonly Song[] Sanctuary = { Altar, Bell, Harp, Whisper };
    static readonly Song[] Falls = { Veil, Whisper, Clouds, Flowers };
    static readonly Song[] Pools = { Flowers, Veil, Peach, Harp };
    static readonly Song[] Gorge = { RedRock, Wind, Panorama };
    static readonly Song[] Ridge = { Pines, Wind, Hollow, Stars };
    static readonly Song[] Meadow = { FieldWalk, Pasture, Path, Still };
    static readonly Song[] Flight = { Clouds, Panorama, Whisper, Stars };
    static readonly Song[] WetTown = { RainTown, Tea, Gathering };
    static readonly Song[] WetLake = { Mist, Moon, Pavilion };
    static readonly Song[] WetTrees = { RainBamboo, Bamboo, Woods };
    static readonly Song[] WetBlossoms = { SpringRain, Piano, Blossom };
    static readonly Song[] WetHills = { Storm, Hollow, Clouds };

    // Unity metres. Resolve small landmarks before their surrounding valleys and lake.
    static Song[] At(Vector3 point, bool wet)
    {
        float x = point.x, z = point.z;
        bool Near(float cx, float cz, float radius) =>
            (x - cx) * (x - cx) + (z - cz) * (z - cz) <= radius * radius;

        if (point.y > 100) return wet ? WetHills : Flight;
        if (Near(-503, 662, 40)) return Island;
        if (Near(-449, -41, 48)) return wet ? WetTown : Market;
        if (Near(-591, -207, 62) || Near(-148, -456, 76)) return wet ? WetTown : Mill;
        if (Near(-820, -115, 83) || Near(4, -337, 55) || Near(-660, -498, 73)) return Sanctuary;
        if (Near(778, -32, 116) || Near(-817, 92, 56)) return wet ? WetLake : Falls;
        if (x >= 83 && x <= 689 && z >= -54 && z <= 48) return wet ? WetBlossoms : Avenue;
        if (Near(-180, -600, 116) || point.y < -25 || (z < -480 && x > -320))
            return wet ? WetHills : Gorge;
        if (Near(-32, -192, 106) || Near(-124, -330, 75)) return wet ? WetLake : Pools;
        if (z < -535 || point.y > 46) return wet ? WetHills : Ridge;
        if (x >= -676 && x <= -199 && z >= 451 && z <= 782) return wet ? WetLake : Lake;
        if (Near(-181, 199, 65) || Near(-304, -188, 68) || Near(-509, -199, 58) ||
            Near(-530, 116, 53) || Near(-671, 178, 95)) return wet ? WetTrees : Thicket;
        if (x <= -706 || Near(-623, 424, 108) || Near(362, 724, 83)) return wet ? WetTrees : Forest;
        if ((x >= -560 && x <= 83 && z >= -143 && z <= 138) || Near(568, 529, 78))
            return wet ? WetTown : Town;
        return wet ? WetHills : Meadow;
    }

    static JourneyMusic instance;
    readonly System.Random random = new();
    AdventurePlayer player;
    AudioSource source;
    Song[] wanted, candidate;
    Song last, next;
    ResourceRequest request;
    AudioClip prepared;
    double nextCheck, confirmAt, requestedAt, started, fadeAt, readyAt;
    float fadeFrom;
    bool fading;

    static JourneyMusic Get()
    {
        if (instance) return instance;
        var root = new GameObject("Journey Music");
        DontDestroyOnLoad(root);
        instance = root.AddComponent<JourneyMusic>();
        instance.source = root.AddComponent<AudioSource>();
        instance.source.playOnAwake = false;
        instance.source.spatialBlend = 0;
        return instance;
    }

    public static void PlayTitle() => Get().Bind(null, Title);
    public static void Explore(AdventurePlayer motor) => Get().Bind(motor, Area(motor));

    public static void Quiet()
    {
        if (instance) instance.Bind(null, null);
    }

    public static bool Fading => instance && instance.fading;

    static Song[] Area(AdventurePlayer motor)
    {
        var sky = HVAtmosphere.Active;
        return At(motor.ControlledPosition, sky && sky.rain >= .1f);
    }

    void Bind(AdventurePlayer motor, Song[] list)
    {
        player = motor;
        candidate = list;
        if (wanted == list) return;
        wanted = list;
        Change(Time.unscaledTimeAsDouble);
    }

    Song Pick(Song[] list)
    {
        int skip = System.Array.IndexOf(list, last);
        int i = random.Next(list.Length - (skip >= 0 ? 1 : 0));
        return list[skip >= 0 && i >= skip ? i + 1 : i];
    }

    void Change(double now)
    {
        if (source.clip && !fading)
        {
            fading = true;
            fadeAt = now;
            fadeFrom = source.volume;
        }
        next = wanted == null ? null : Pick(wanted);
        prepared = null;
        request = next == null ? null : Resources.LoadAsync<AudioClip>(next.path);
    }

    void Update()
    {
        double now = Time.unscaledTimeAsDouble;
        if (player && now >= nextCheck)
        {
            nextCheck = now + .25;
            var area = Area(player);
            if (area != candidate)
            {
                candidate = area;
                confirmAt = now + Settle;
            }
            else if (area != wanted && now >= confirmAt) Bind(player, area);
        }

        // Start streaming the next song during the fade. The sole source still owns the current one.
        if (request != null && request.isDone)
        {
            prepared = request.asset as AudioClip;
            request = null;
            if (prepared && prepared.loadState == AudioDataLoadState.Unloaded) prepared.LoadAudioData();
        }
        if (source.clip)
        {
            if (!fading && !source.isPlaying && source.clip.loadState == AudioDataLoadState.Loading)
            {
                source.volume = 0;
                started = now;
                if (now - requestedAt < 5 || AudioListener.pause) return;
                Change(now);
            }
            float age = (float)(now - started);
            if (!fading && (source.timeSamples >= (source.clip.length - last.tail - FadeOut) * source.clip.frequency ||
                (!source.isPlaying && age > .5f && !AudioListener.pause)))
                Change(now);
            if (!fading)
            {
                source.volume = Mathf.SmoothStep(0, last.gain, age / FadeIn);
                return;
            }

            float elapsed = (float)(now - fadeAt);
            source.volume = Mathf.SmoothStep(fadeFrom, 0, elapsed / FadeOut);
            if (elapsed < FadeOut && source.isPlaying) return;
            source.Stop();
            source.clip = null;
            fading = false;
            readyAt = now + Silence;
        }

        // Only the latest request can start. Never crossfade into an old region after rapid travel.
        if (next == null || request != null || now < readyAt) return;
        var clip = prepared;
        if (!clip || clip.loadState == AudioDataLoadState.Failed)
        {
            Debug.LogWarning("Soundtrack unavailable: " + next.path);
            Change(now);
            readyAt = now + Silence;
            return;
        }
        last = next;
        next = null;
        source.clip = clip;
        source.volume = 0;
        source.Play();
        if (last.lead > 0) source.timeSamples = Mathf.RoundToInt(clip.frequency * last.lead);
        started = requestedAt = now;
    }
}

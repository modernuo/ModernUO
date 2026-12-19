using Server.Accounting;
using Server.Maps;
using Server.Network;

namespace Server.Engines.CharacterCreation;

public static partial class CharacterCreation
{
    // First archived build without the template city skip is 7.0.1.1; 7.0.0.4 still has it.
    private static readonly ClientVersion _clientSkipsAllCitySelection = new(7, 0, 1, 1);

    /// <summary>
    /// Clients older than 7.0.16.0 send 3 skills, so the server applies the era's template for a
    /// preset profession. Off: the client's prof.txt, then Data/Professions.
    /// </summary>
    public static bool EraProfessionSkills { get; private set; }

    /// <summary>
    /// The server places characters whose client skipped city selection, following the era
    /// chosen by <c>maps.enablePre6000MapData</c> (Old Haven before Publish 44, New Haven after).
    /// Off: the city the client sent.
    /// </summary>
    public static bool EraStartLocations { get; private set; }

    public static void Configure()
    {
        EraProfessionSkills = ServerConfiguration.GetOrUpdateSetting("characterCreation.eraProfessionSkills", true);
        EraStartLocations = ServerConfiguration.GetOrUpdateSetting("characterCreation.eraStartLocations", true);
    }

    // Pre-Publish 44. The 3 skills (100 points) the client sends are replaced by these.
    // Source: RunUO 1.0 CharacterCreation.SetSkills; Warrior, Mage, and Blacksmith match the
    // OSI Mugen shard manual (160 points each, the client's prof.txt stats).
    private static readonly (SkillName, byte)[][] _pre44Templates =
    [
        // Advanced: the player's own skills
        null,
        // Warrior
        [(SkillName.Anatomy, 30), (SkillName.Healing, 45), (SkillName.Swords, 35), (SkillName.Tactics, 50)],
        // Mage
        [(SkillName.EvalInt, 30), (SkillName.Wrestling, 30), (SkillName.Magery, 50), (SkillName.Meditation, 50)],
        // Blacksmith
        [(SkillName.Mining, 30), (SkillName.ArmsLore, 30), (SkillName.Blacksmith, 50), (SkillName.Tinkering, 50)],
        // Necromancer
        [
            (SkillName.Necromancy, 50), (SkillName.Focus, 30), (SkillName.SpiritSpeak, 30),
            (SkillName.Swords, 30), (SkillName.Tactics, 20)
        ],
        // Paladin
        [(SkillName.Chivalry, 51), (SkillName.Swords, 49), (SkillName.Focus, 30), (SkillName.Tactics, 30)],
        // Samurai
        [(SkillName.Bushido, 50), (SkillName.Swords, 50), (SkillName.Anatomy, 30), (SkillName.Healing, 30)],
        // Ninja
        [(SkillName.Ninjitsu, 50), (SkillName.Hiding, 50), (SkillName.Fencing, 30), (SkillName.Stealth, 30)]
    ];

    // Publish 44: "All starting profession templates will have 4 skills that start at 30 skill points."
    private static readonly (SkillName, byte)[][] _publish44Templates =
    [
        // Advanced: the player's own skills
        null,
        // Warrior
        [(SkillName.Tactics, 30), (SkillName.Healing, 30), (SkillName.Swords, 30), (SkillName.Anatomy, 30)],
        // Mage
        [(SkillName.Magery, 30), (SkillName.Meditation, 30), (SkillName.EvalInt, 30), (SkillName.Wrestling, 30)],
        // Blacksmith
        [(SkillName.Blacksmith, 30), (SkillName.Tinkering, 30), (SkillName.Mining, 30), (SkillName.Tailoring, 30)],
        // Necromancer
        [(SkillName.Necromancy, 30), (SkillName.SpiritSpeak, 30), (SkillName.Swords, 30), (SkillName.Meditation, 30)],
        // Paladin
        [(SkillName.Chivalry, 30), (SkillName.Tactics, 30), (SkillName.Focus, 30), (SkillName.Swords, 30)],
        // Samurai
        [(SkillName.Bushido, 30), (SkillName.Swords, 30), (SkillName.Focus, 30), (SkillName.Parry, 30)],
        // Ninja
        [(SkillName.Ninjitsu, 30), (SkillName.Hiding, 30), (SkillName.Fencing, 30), (SkillName.Stealth, 30)]
    ];

    private static (SkillName, byte)[] GetStartingSkills(
        CharacterCreatedEventArgs args, ProfessionInfo profession, out bool isEraTemplate
    )
    {
        isEraTemplate = false;

        if (profession == null)
        {
            return args.Skills;
        }

        // A 3-skill create packet (0x00) means a client older than 7.0.16.0.
        if (EraProfessionSkills && args.Skills.Length == 3)
        {
            var templates = TileMatrix.Pre6000ClientSupport ? _pre44Templates : _publish44Templates;
            var id = profession.ID;

            if (id > 0 && id < templates.Length)
            {
                isEraTemplate = true;
                return templates[id];
            }
        }

        return profession.Skills;
    }

    /// <summary>
    /// Whether the client let the player pick the city it sent.
    /// Up to 7.0.0.4 a preset profession skips the city gump and the client sends a random entry,
    /// 7.0.1.1 through 7.0.12.x always send entry 0, and 7.0.13.0+ always show the city gump.
    /// </summary>
    internal static bool ClientChoseCity(ClientVersion version, int profession) =>
        version >= ClientVersion.Version70130 || version < _clientSkipsAllCitySelection && profession == 0;

    private static CityInfo GetEraStartLocation(CharacterCreatedEventArgs args)
    {
        var cities = GetStartingCities();
        // Older clients send their version only after character creation.
        var version = args.State?.Version ?? UOClient.ServerClientVersion;
        var chosen = ClientChoseCity(version, args.Profession) ? args.City : null;

        if (chosen == null && args.Race == Race.Gargoyle &&
            ExpansionInfo.CoreExpansion.MapSelectionFlags.Includes(MapSelectionFlags.TerMur))
        {
            return StartingCitiesSA[0];
        }

        // Publish 44: "All new players, regardless of what they select, will now start in New Haven"
        // The start era follows the map data (see ConstructAvailableStartingCities), not the client's
        // capability flags, so an old-map shard keeps the old-Haven start regardless of client version.
        if (!TileMatrix.Pre6000MapData)
        {
            return chosen ?? cities[0];
        }

        var professionStart = GetProfessionStartLocation(args);
        if (professionStart != null)
        {
            return professionStart;
        }

        if (chosen != null)
        {
            return chosen;
        }

        // OSI invited Young players to Haven; template characters got a random Trammel city.
        return args.Account is Account { Young: true } ? cities[0] : cities.RandomElement();
    }

    // Pre-Publish 44 profession quest starts. Null when the profession has none.
    private static CityInfo GetProfessionStartLocation(CharacterCreatedEventArgs args)
    {
        if (!ProfessionInfo.GetProfession(args.Profession, out var profession))
        {
            return null;
        }

        var availableMaps = ExpansionInfo.CoreExpansion.MapSelectionFlags;
        var flags = args.State?.Flags ?? ClientFlags.None;
        var m = args.Mobile;

        switch (profession.Name.ToLowerInvariant())
        {
            case "necromancer":
                {
                    if ((flags & ClientFlags.Malas) != 0 && availableMaps.Includes(MapSelectionFlags.Malas))
                    {
                        return new CityInfo("Umbra", "Mardoth's Tower", 2114, 1301, -50, Map.Malas);
                    }

                    /*
                     * Unfortunately you are playing on a *NON-Age-Of-Shadows* game
                     * installation and cannot be transported to Malas.
                     * You will not be able to take your new player quest in Malas
                     * without an AOS client.  You are now being taken to the city of
                     * Haven on the Trammel facet.
                     */
                    Timer.StartTimer(BadStartMessageDelay, () => m.SendLocalizedMessage(1062205));
                    return GetStartingCities()[0];
                }
            case "paladin":
                {
                    return new CityInfo("Haven", "Uzeraan's Mansion", 3578, 2589, 0, Map.Trammel);
                }
            case "samurai":
            case "ninja":
                {
                    const ClientFlags malasAndTokuno = ClientFlags.Malas | ClientFlags.Tokuno;
                    var tokunoAccessible = (flags & malasAndTokuno) == malasAndTokuno &&
                                           availableMaps.Includes(MapSelectionFlags.Malas | MapSelectionFlags.Tokuno);

                    if (tokunoAccessible)
                    {
                        return profession.Name.InsensitiveEquals("samurai")
                            ? new CityInfo("Samurai DE", "Haoti's Grounds", 368, 780, -1, Map.Malas)
                            : new CityInfo("Ninja DE", "Enimo's Residence", 414, 823, -1, Map.Malas);
                    }

                    /*
                     * Unfortunately you are playing on a *NON-Samurai-Empire* game
                     * installation and cannot be transported to Tokuno.
                     * You will not be able to take your new player quest in Tokuno
                     * without an SE client. You are now being taken to the city of
                     * Haven on the Trammel facet.
                     */
                    Timer.StartTimer(BadStartMessageDelay, () => m.SendLocalizedMessage(1063487));
                    return GetStartingCities()[0];
                }
            default:
                {
                    return null;
                }
        }
    }
}

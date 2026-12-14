namespace Server.Engines.BuffIcons;

public enum BuffIcon : short
{
    DismountPrevention = 0x3E9,
    NoRearm = 0x3EA,
    //Currently, no 0x3EB or 0x3EC
    NightSight = 0x3ED,	//*
    DeathStrike,
    EvilOmen,
    HonoredDebuff,
    AchievePerfection,
    DivineFury,         //*
    EnemyOfOne,         //*
    HidingAndOrStealth, //*
    ActiveMeditation,   //*
    BloodOathCaster,    //*
    BloodOathCurse,     //*
    CorpseSkin,         //*
    Mindrot,            //*
    PainSpike,          //*
    Strangle,
    GiftOfRenewal,     //*
    AttuneWeapon,      //*
    Thunderstorm,      //*
    EssenceOfWind,     //*
    EtherealVoyage,    //*
    GiftOfLife,        //*
    ArcaneEmpowerment, //*
    MortalStrike,
    ReactiveArmor, //*
    Protection,    //*
    ArchProtection,
    MagicReflection, //*
    Incognito,       //*
    Disguised,
    AnimalForm,
    Polymorph,
    Invisibility, //*
    Paralyze,     //*
    Poison,
    Bleed,
    Clumsy,     //*
    FeebleMind, //*
    Weaken,     //*
    Curse,      //*
    MassCurse,
    Agility,  //*
    Cunning,  //*
    Strength, //*
    Bless,    //*
    Sleep,
    StoneForm,
    SpellPlague,
    Berserk,
    MassSleep, // No classic client draws it: its slot in the client's icon table is never set
    Fly,
    Inspire,
    Invigorate,
    Resilience,
    Perseverance,
    TribulationTarget,
    DespairTarget,
    Unknown425, // Same art as ArcaneEmpowerment
    FishPie = 0x426,
    HitLowerAttack,
    HitLowerDefense,
    DualWield,
    Block,
    DefenseMastery,
    DespairCaster,
    Healing,
    SpellFocusingBuff,
    SpellFocusingDebuff,
    RageFocusingDebuff,
    RageFocusingBuff,
    Warding,
    TribulationCaster,
    ForceArrow,
    Disarm,
    Surge,
    Feint,
    TalonStrike,
    PsychicAttack,
    ConsecrateWeapon,
    GrapesOfWrath,
    EnemyOfOneDebuff,
    HorrificBeast,
    LichForm,
    VampiricEmbrace,
    CurseWeapon,
    ReaperForm,
    ImmolatingWeapon,
    Enchant,
    HonorableExecution,
    Confidence,
    Evasion,
    CounterAttack,
    LightningStrike,
    MomentumStrike,
    OrangePetals,
    RoseOfTrinsic,
    PoisonImmunity,
    Veterinary,
    Perfection,
    Honored,
    ManaPhase,
    FanDancerFanFire,
    Rage,
    Webbing,
    MedusaStone,
    TrueFear,
    AuraOfNausea,
    HowlOfCacophony,
    GazeDespair,
    HiryuPhysicalResistance,
    RuneBeetleCorruption,
    BloodwormAnemia,
    RotwormBloodDisease,
    SkillUseDelay,
    FactionStatLoss,
    HeatOfBattleStatus,
    CriminalStatus,
    ArmorPierce,
    SplinteringEffect,
    SwingSpeedDebuff,
    WraithForm,
    Unknown465, // Same art as HonorableExecution
    CityTradeDeal = 0x466,
    HumilityDebuff = 0x467,
    Spirituality,
    Humility,
    // Skill Masteries
    Rampage,
    Stagger, // Debuff
    Toughness,
    Thrust,
    Pierce,   // Debuff
    PlayingTheOdds,
    FocusedEye,
    Onslaught, // Debuff
    ElementalFury,
    ElementalFuryDebuff, // Debuff
    CalledShot,
    Knockout,
    SavingThrow,
    Conduit,
    EtherealBurst,
    MysticWeapon,
    ManaShield,
    AnticipateHit,
    Warcry,
    Shadow,
    WhiteTigerForm,
    Bodyguard,
    HeightenedSenses,
    Tolerance,
    DeathRay,
    DeathRayDebuff,
    Intuition,
    EnchantedSummoning,
    ShieldBash,
    Whispering,
    CombatTraining,
    InjectedStrikeDebuff,
    InjectedStrike,
    UnknownTomato,
    PlayingTheOddsDebuff,
    DragonTurtleDebuff,
    Boarding,
    Potency,
    ThrustDebuff,
    FistsOfFury, // 1169
    BarrabHemolymphConcentrate,
    JukariBurnPoiltice,
    KurakAmbushersEssence,
    BarakoDraftOfMight,
    UraliTranceTonic,
    SakkhraProphylaxis, // 1175
    Sparks,
    Swarm,
    BoneBreaker,
    Unknown2,
    SwarmImmune,
    BoneBreakerImmune,
    UnknownGoblin,
    UnknownRedDrop,
    UnknownStar,
    FeintDebuff,
    CaddelliteInfused,
    PotionGloriousFortune,
    MysticalPolymorphTotem,
    UnknownDebuff,
    ChaliceOfPilfering,
    BattleLust,
    StaminaProtection, // 1159733 / 1159734 "~1_VAL~% Armor Stamina Protection"
    Unknown4A9, // Same art as Webbing
    NerveStrike, // Debuff, Publish 116
    Unknown4AB, // Same art as SkillUseDelay
    Unknown4AC, // Same art as PotionGloriousFortune
    ParalyzeImmune,
    HonorableExecutionDebuff,
    LuckStatue,
    LuckAccessory,
    Unknown4B1, // Same art as Intuition
}

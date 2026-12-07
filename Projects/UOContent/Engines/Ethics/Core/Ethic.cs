using System.Collections.Generic;
using ModernUO.Serialization;
using Server.Ethics.Evil;
using Server.Ethics.Hero;
using Server.Items;
using Server.Mobiles;
using Server.Targeting;

namespace Server.Ethics;

[SerializationGenerator(1)]
public abstract partial class Ethic : EthicsEntity
{
    private static readonly Ethic[] _ethics = new Ethic[2];

    public static Ethic Hero => _ethics[0];
    public static Ethic Evil => _ethics[1];

    public static bool RegisterEthic(Ethic ethic)
    {
        if (ethic is HeroEthic && Hero == null)
        {
            _ethics[0] = ethic;
            return true;
        }

        if (ethic is EvilEthic && Evil == null)
        {
            _ethics[1] = ethic;
            return true;
        }

        return false;
    }

    protected Ethic()
    {
    }

    public static bool Enabled { get; private set; }

    public abstract EthicDefinition Definition { get; }

    // Not serialized: rebuilt by Player.Attach as players load.
    public List<Player> Players { get; } = [];

    public static Ethic Find(Item item)
    {
        if (!Enabled)
        {
            return null;
        }

        if ((item.SavedFlags & 0x100) != 0)
        {
            if (Hero == null)
            {
                return null;
            }

            if (item.Hue == Hero.Definition.PrimaryHue)
            {
                return Hero;
            }

            item.SavedFlags &= ~0x100;
        }

        if ((item.SavedFlags & 0x200) != 0)
        {
            if (Evil == null)
            {
                return null;
            }

            if (item.Hue == Evil.Definition.PrimaryHue)
            {
                return Evil;
            }

            item.SavedFlags &= ~0x200;
        }

        return null;
    }

    public static bool CheckTrade(Mobile from, Mobile to, Mobile newOwner, Item item)
    {
        var itemEthic = Find(item);

        if (itemEthic == null || Find(newOwner) == itemEthic)
        {
            return true;
        }

        if (itemEthic == Hero)
        {
            (from == newOwner ? to : from).SendMessage("Only heroes may receive this item.");
        }
        else if (itemEthic == Evil)
        {
            (from == newOwner ? to : from).SendMessage("Only the evil may receive this item.");
        }

        return false;
    }

    public static bool CheckEquip(Mobile from, Item item)
    {
        var itemEthic = Find(item);

        if (itemEthic == null || Find(from) == itemEthic)
        {
            return true;
        }

        if (itemEthic == Hero)
        {
            from.SendMessage("Only heroes may wear this item.");
        }
        else if (itemEthic == Evil)
        {
            from.SendMessage("Only the evil may wear this item.");
        }

        return false;
    }

    public static bool IsImbued(Item item) => IsImbued(item, false);

    public static bool IsImbued(Item item, bool recurse)
    {
        if (Find(item) != null)
        {
            return true;
        }

        if (recurse)
        {
            foreach (var child in item.Items)
            {
                if (IsImbued(child, true))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public static void Configure()
    {
        Enabled = ServerConfiguration.GetOrUpdateSetting("ethics.enable", false);
        CommandSystem.Register("GenerateEthics", AccessLevel.Developer, GenerateEthics_OnCommand);
        CommandSystem.Register("DisableEthics", AccessLevel.Developer, DisableEthics_OnCommand);
        CommandSystem.Register("RemoveFromEthic", AccessLevel.Administrator, RemoveFromEthic_OnCommand);
    }

    public static void Initialize()
    {
        if (Enabled)
        {
            EventSink.Speech += EventSink_Speech;
            EnsureEthics();
        }
    }

    [Usage("GenerateEthics")]
    [Aliases("EthicsGen", "GenEthics")]
    [Description("Enables the ethics system and creates the hero and evil ethics.")]
    public static void GenerateEthics_OnCommand(CommandEventArgs e)
    {
        Enable();
        e.Mobile.SendMessage("Ethics are enabled.");
    }

    [Usage("DisableEthics")]
    [Description("Disables the ethics system. Members, imbued items and powers are kept for when it is enabled again.")]
    public static void DisableEthics_OnCommand(CommandEventArgs e)
    {
        Disable();
        e.Mobile.SendMessage("Ethics are disabled.");
    }

    [Usage("RemoveFromEthic")]
    [Description("Removes the targeted player from their ethic.")]
    public static void RemoveFromEthic_OnCommand(CommandEventArgs e)
    {
        e.Mobile.SendMessage("Target the player to remove from their ethic.");
        e.Mobile.BeginTarget(-1, false, TargetFlags.None, RemoveFromEthic_OnTarget);
    }

    private static void RemoveFromEthic_OnTarget(Mobile from, object targeted)
    {
        if (targeted is not Mobile mob || Player.FindMembership(mob) is not { } pl)
        {
            from.SendMessage("That is not a member of an ethic.");
            return;
        }

        pl.Remove();
        from.SendMessage($"{mob.Name} has been removed from their ethic.");
    }

    public static void Enable()
    {
        if (!Enabled)
        {
            Enabled = true;
            ServerConfiguration.SetSetting("ethics.enable", true);
            EventSink.Speech += EventSink_Speech;
        }

        EnsureEthics();

        foreach (var entity in EthicsSystem.Entities)
        {
            (entity as Player)?.CheckAttach();
        }
    }

    public static void Disable()
    {
        if (!Enabled)
        {
            return;
        }

        Enabled = false;
        ServerConfiguration.SetSetting("ethics.enable", false);
        EventSink.Speech -= EventSink_Speech;

        for (var i = 0; i < _ethics.Length; i++)
        {
            var players = _ethics[i]?.Players;
            for (var j = players?.Count - 1 ?? -1; j >= 0; j--)
            {
                players[j].Detach();
            }
        }
    }

    // The ethics are persisted entities, so only a fresh shard (or one that never enabled ethics) lacks them.
    public static void EnsureEthics()
    {
        if (Hero == null)
        {
            new HeroEthic();
        }

        if (Evil == null)
        {
            new EvilEthic();
        }
    }

    public static void EventSink_Speech(SpeechEventArgs e)
    {
        if (e.Blocked || e.Handled)
        {
            return;
        }

        var pl = Player.Find(e.Mobile);

        if (pl == null)
        {
            for (var i = 0; i < _ethics.Length; ++i)
            {
                var ethic = _ethics[i];

                if (ethic?.IsEligible(e.Mobile) != true)
                {
                    continue;
                }

                if (!ethic.Definition.JoinPhrase.String.InsensitiveEquals(e.Speech))
                {
                    continue;
                }

                var found = false;

                foreach (var item in e.Mobile.GetItemsInRange(2))
                {
                    if (item is AnkhNorth or AnkhWest)
                    {
                        found = true;
                        break;
                    }
                }

                if (!found)
                {
                    continue;
                }

                pl = new Player(ethic, e.Mobile);

                pl.Attach();

                e.Mobile.FixedEffect(0x373A, 10, 30);
                e.Mobile.PlaySound(0x209);

                e.Handled = true;
                break;
            }
        }
        else
        {
            if (e.Mobile is PlayerMobile mobile && mobile.DuelContext != null)
            {
                return;
            }

            var ethic = pl.Ethic;

            for (var i = 0; i < ethic.Definition.Powers.Length; ++i)
            {
                var power = ethic.Definition.Powers[i];

                if (!power.Definition.Phrase.String.InsensitiveEquals(e.Speech))
                {
                    continue;
                }

                if (!power.CheckInvoke(pl))
                {
                    continue;
                }

                power.BeginInvoke(pl);
                e.Handled = true;

                break;
            }
        }
    }

    public static Ethic Find(Mobile mob, bool inherit = false, bool allegiance = false)
    {
        var pl = Player.Find(mob);

        if (pl != null)
        {
            return pl.Ethic;
        }

        if (inherit && mob is BaseCreature bc)
        {
            var master = bc.GetMaster();
            if (master != null)
            {
                return Find(master);
            }

            if (allegiance)
            {
                return bc.EthicAllegiance;
            }
        }

        return null;
    }

    public abstract bool IsEligible(Mobile mob);

    // Pre-codegen layout, reached only through the legacy EthicsPersistence item:
    // [encoded version][encoded player count][players...]
    internal void DeserializeLegacy(IGenericReader reader)
    {
        Deserialize(reader, reader.ReadEncodedInt());
    }

    private void Deserialize(IGenericReader reader, int version)
    {
        var playerCount = reader.ReadEncodedInt();

        for (var i = 0; i < playerCount; ++i)
        {
            var pl = new Player(this, null);
            pl.DeserializeLegacy(reader);

            if (pl.Mobile != null)
            {
                Timer.StartTimer(pl.CheckAttach);
            }
        }
    }
}

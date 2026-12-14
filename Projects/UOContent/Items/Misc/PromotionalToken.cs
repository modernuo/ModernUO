using ModernUO.Serialization;
using Server.Gumps;
using Server.Network;

namespace Server.Items;

[SerializationGenerator(0, false)]
public abstract partial class PromotionalToken : Item
{
    public PromotionalToken() : base(0x2AAA)
    {
        LootType = LootType.Blessed;
        Light = LightType.Circle300;
    }

    public override double DefaultWeight => 5.0;

    public abstract TextDefinition ItemName { get; }

    public override int LabelNumber => 1070997; // A promotional token

    public override void GetProperties(IPropertyList list)
    {
        base.GetProperties(list);

        if (ItemName != null)
        {
            if (ItemName.Number > 0)
            {
                list.Add(1070998, ItemName.Number); // Use this to redeem<br>your ~1_PROMO~
            }
            else
            {
                list.Add(1070998, ItemName.String); // Use this to redeem<br>your ~1_PROMO~
            }
        }
    }

    public override void OnDoubleClick(Mobile from)
    {
        if (!IsChildOf(from.Backpack))
        {
            from.SendLocalizedMessage(1062334); // This item must be in your backpack to be used.
        }
        else
        {
            OnRedeem(from);
        }
    }

    public override void OnRemoved(IEntity parent)
    {
        Mobile m = null;

        if (parent is Item item)
        {
            m = item.RootParent as Mobile;
        }
        else if (parent is Mobile mobile)
        {
            m = mobile;
        }

        if (m != null)
        {
            CloseRedeemGump(m);
        }
    }

    /// <summary>
    /// Starts redeeming the token. Called on double-click while the token is in the backpack.
    /// </summary>
    protected abstract void OnRedeem(Mobile from);

    /// <summary>
    /// Closes the gump <see cref="OnRedeem"/> opened, once the token leaves the backpack.
    /// </summary>
    protected abstract void CloseRedeemGump(Mobile from);
}

/// <summary>
/// A <see cref="PromotionalToken"/> that is redeemed for an item placed in the bank box.
/// </summary>
public interface IPromotionalItemToken
{
    TextDefinition ItemGumpName { get; }
    TextDefinition ItemReceiveMessage { get; }
    Item CreateItemFor(Mobile from);
}

public class PromotionalItemTokenGump : DynamicGump
{
    private readonly PromotionalToken _token;
    private readonly IPromotionalItemToken _itemToken;

    public override bool Singleton => true;

    private PromotionalItemTokenGump(PromotionalToken token, IPromotionalItemToken itemToken) : base(10, 10)
    {
        _token = token;
        _itemToken = itemToken;
    }

    public static void DisplayTo<T>(Mobile from, T token) where T : PromotionalToken, IPromotionalItemToken
    {
        if (from?.NetState == null || token?.Deleted != false)
        {
            return;
        }

        from.SendGump(new PromotionalItemTokenGump(token, token));
    }

    protected override void BuildLayout(ref DynamicGumpBuilder builder)
    {
        builder.AddPage();

        builder.AddBackground(0, 0, 240, 135, 0x2422);
        // Click "OKAY" to redeem the following promotional item:
        builder.AddHtmlLocalized(15, 15, 210, 75, 1070972, 0x0, true);
        _itemToken.ItemGumpName.AddHtmlText(ref builder, 15, 60, 210, 75);

        builder.AddButton(160, 95, 0xF7, 0xF8, 1); // Okay
        builder.AddButton(90, 95, 0xF2, 0xF1, 0);  // Cancel
    }

    public override void OnResponse(NetState sender, in RelayInfo info)
    {
        if (info.ButtonID != 1)
        {
            return;
        }

        var from = sender.Mobile;

        if (!_token.IsChildOf(from.Backpack))
        {
            from.SendLocalizedMessage(1062334); // This item must be in your backpack to be used.
        }
        else
        {
            var i = _itemToken.CreateItemFor(from);

            if (i != null)
            {
                from.BankBox.AddItem(i);
                _itemToken.ItemReceiveMessage.SendMessageTo(from);
                _token.Delete();
            }
        }
    }
}

[SerializationGenerator(0, false)]
public partial class SoulstoneFragmentToken : PromotionalToken, IPromotionalItemToken
{
    [Constructible]
    public SoulstoneFragmentToken()
    {
    }

    public TextDefinition ItemGumpName { get; } = 1070999;      // <center>Soulstone Fragment</center>
    public override TextDefinition ItemName { get; } = 1071000; // soulstone fragment

    // A soulstone fragment has been created in your bank box.
    public TextDefinition ItemReceiveMessage { get; } = 1070976;

    public Item CreateItemFor(Mobile from) =>
        from?.Account != null ? new SoulstoneFragment(from.Account.ToString()) : null;

    protected override void OnRedeem(Mobile from) => PromotionalItemTokenGump.DisplayTo(from, this);

    protected override void CloseRedeemGump(Mobile from) => from.CloseGump<PromotionalItemTokenGump>();
}

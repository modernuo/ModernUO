using System;
using ModernUO.Serialization;
using Server.Mobiles;

namespace Server.Ethics;

[PropertyObject]
[SerializationGenerator(2)]
public partial class Player : EthicsEntity
{
    private void MigrateFrom(V1Content content)
    {
        _mobile = content.Mobile;
        _power = content.Power;
        _history = content.History;
        _steed = content.Steed;
        _familiar = content.Familiar;
        _shield = content.Shield;
        _ethic = content.Ethic;
    }

    [SerializableField(0, setter: "private")]
    private Mobile _mobile;

    [SerializableField(1)]
    [SerializedCommandProperty(AccessLevel.GameMaster, AccessLevel.Administrator)]
    private int _power;

    [SerializableField(2)]
    [SerializedCommandProperty(AccessLevel.GameMaster, AccessLevel.Administrator)]
    private int _history;

    [SerializableField(3)]
    [SerializedCommandProperty(AccessLevel.GameMaster, AccessLevel.Administrator)]
    private Mobile _steed;

    [SerializableField(4)]
    [SerializedCommandProperty(AccessLevel.GameMaster, AccessLevel.Administrator)]
    private Mobile _familiar;

    [AnchoredDateTime]
    [SerializableField(5, setter: "private")]
    private DateTime _shield;

    [SerializableField(6, setter: "private")]
    private Ethic _ethic;

    public Player(Ethic ethic, Mobile mobile)
    {
        _ethic = ethic;
        _mobile = mobile;

        _power = 5;
        _history = 5;
    }

    // Pre-codegen layout: [encoded version][fields], with no EthicsEntity header.
    internal void DeserializeLegacy(IGenericReader reader)
    {
        Deserialize(reader, reader.ReadEncodedInt());
    }

    private void Deserialize(IGenericReader reader, int version)
    {
        _mobile = reader.ReadEntity<Mobile>();

        _power = reader.ReadEncodedInt();
        _history = reader.ReadEncodedInt();

        _steed = reader.ReadEntity<Mobile>();
        _familiar = reader.ReadEntity<Mobile>();

        _shield = reader.ReadDeltaTime();
    }

    [CommandProperty(AccessLevel.GameMaster)]
    public bool IsShielded => _shield != DateTime.MinValue && Core.Now < _shield + TimeSpan.FromHours(1.0);

    // PlayerMobile.EthicPlayer and Ethic.Players are not serialized. Deferred because eligibility
    // reads faction state, which loads after the ethics.
    [AfterDeserialization]
    private void AfterDeserialization() => Timer.StartTimer(CheckAttach);

    public static Player Find(Mobile mob) => Find(mob, false);

    public static Player Find(Mobile mob, bool inherit)
    {
        if (!Ethic.Enabled)
        {
            return null;
        }

        if ((inherit ? (mob as BaseCreature)?.GetMaster() ?? mob : mob) is not PlayerMobile pm)
        {
            return null;
        }

        var pl = pm.EthicPlayer;

        if (pl?.Ethic.IsEligible(pl.Mobile) == false)
        {
            pm.EthicPlayer = pl = null;
        }

        return pl;
    }

    public void BeginShield() => _shield = Core.Now;

    public void FinishShield() => _shield = DateTime.MinValue;

    public void CheckAttach()
    {
        if (Ethic.Enabled && !Deleted && Mobile?.Deleted == false && Ethic?.Deleted == false && Ethic.IsEligible(Mobile))
        {
            Attach();
        }
    }

    /// <summary>
    /// The mobile's membership whether or not it is attached: detached while ethics are disabled
    /// or while the mobile is ineligible.
    /// </summary>
    public static Player FindMembership(Mobile mob)
    {
        if (mob is PlayerMobile { EthicPlayer: { } attached })
        {
            return attached;
        }

        foreach (var entity in EthicsSystem.Entities)
        {
            if (entity is Player pl && pl.Mobile == mob)
            {
                return pl;
            }
        }

        return null;
    }

    public void Remove()
    {
        Detach();
        Delete();
    }

    public void Attach()
    {
        if (Mobile is PlayerMobile mobile)
        {
            if (mobile.EthicPlayer == this)
            {
                return;
            }

            mobile.EthicPlayer = this;
        }

        Ethic.Players.Add(this);
    }

    public void Detach()
    {
        if (Mobile is PlayerMobile mobile && mobile.EthicPlayer == this)
        {
            mobile.EthicPlayer = null;
        }

        Ethic?.Players.Remove(this);
    }
}

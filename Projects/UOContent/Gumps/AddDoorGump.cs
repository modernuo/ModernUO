using System;
using Server.Items;
using Server.Network;

namespace Server.Gumps;

public class AddDoorGump : DynamicGump
{
    public static void Configure()
    {
        CommandSystem.Register("AddDoor", AccessLevel.GameMaster, AddDoor_OnCommand);
    }

    [Usage("AddDoor"), Description("Displays a menu from which you can interactively add doors.")]
    public static void AddDoor_OnCommand(CommandEventArgs e)
    {
        e.Mobile.SendGump(new AddDoorGump());
    }

    internal static readonly Type[][] Pages =
    [
        // Standard
        [
            typeof(MetalDoor),
            typeof(RattanDoor),
            typeof(DarkWoodDoor),
            typeof(LightWoodDoor),
            typeof(StrongWoodDoor),
            typeof(BarredMetalDoor2)
        ],
        // Tall
        [
            typeof(BarredMetalDoor),
            typeof(MediumWoodDoor),
            typeof(MetalDoor2)
        ],
        // Short
        [
            typeof(IronGate),
            typeof(IronGateShort),
            typeof(LightWoodGate),
            typeof(DarkWoodGate)
        ],
        // Secret
        [
            typeof(SecretStoneDoor1),
            typeof(SecretDungeonDoor),
            typeof(SecretStoneDoor2),
            typeof(SecretWoodenDoor),
            typeof(SecretLightWoodDoor),
            typeof(SecretStoneDoor3)
        ],
        // Japanese and sliding
        [
            typeof(JapaneseDoor),
            typeof(PaperSlidingDoor),
            typeof(ClothSlidingDoor),
            typeof(WoodenSlidingDoor)
        ],
        // Elven
        [
            typeof(ElvenWoodDoor),
            typeof(ElvenWhiteWoodDoor),
            typeof(ElvenOrnateDoor),
            typeof(ElvenKiaWoodDoor),
            typeof(ElvenMoonDoor)
        ],
        // Gargish
        [
            typeof(GargishSetDoor),
            typeof(GargishSetDoor2),
            typeof(GargishRedDoor),
            typeof(GargishRedDoor2),
            typeof(GargishBlueDoor),
            typeof(GargishPrisonDoor)
        ],
        // More gargish
        [
            typeof(GargishCarvedGreenDoor),
            typeof(GargishBrownDoor),
            typeof(GargishGreyDoor),
            typeof(SunDoor),
            typeof(RuinedDoor)
        ],
        // Crystal, shadow and Time of Legends
        [
            typeof(CrystalDoor),
            typeof(ShadowDoor),
            typeof(JungleDoor),
            typeof(ShadowguardDoor)
        ]
    ];

    private const int TypeButton = 10;
    private const int FacingButton = 10;
    private const int LinkButton = 30;

    private Type _type;
    private int _page;

    public AddDoorGump() : base(50, 40)
    {
    }

    public override bool Singleton => true;

    protected override void BuildLayout(ref DynamicGumpBuilder builder)
    {
        builder.AddPage();

        if (_type != null)
        {
            AddBlueBack(ref builder, 155, 174);

            // Each side of the doorway, with the facings that hang a door there, preferred first
            AddDoor(ref builder, 25, 24, 26, 37, 0x5782, DoorFacing.WestCW, DoorFacing.WestCCW, DoorFacing.SouthSE);
            AddDoor(ref builder, 47, 45, 43, 57, 0x5783, DoorFacing.EastCCW, DoorFacing.EastCW, DoorFacing.SouthSW);
            AddDoor(ref builder, 87, 22, 116, 35, 0x5785, DoorFacing.NorthCCW, DoorFacing.NorthCW, DoorFacing.WestSS);
            AddDoor(ref builder, 65, 45, 96, 55, 0x5784, DoorFacing.SouthCW, DoorFacing.SouthCCW, DoorFacing.WestSN);

            builder.AddButton(73, 36, 0x2716, 0x2716, LinkButton);
        }
        else
        {
            var types = Pages[_page];

            AddBlueBack(ref builder, 20 + (types.Length + 1) * 50, 165);

            builder.AddHtmlLocalized(30, 45, 60, 20, 1043353, 0x7FFF); // Next
            builder.AddHtmlLocalized(30, 85, 60, 20, 1011393, 0x7FFF); // Back

            builder.AddButton(30, 60, 0xFA5, 0xFA7, 1);
            builder.AddButton(30, 100, 0xFAE, 0xFB0, 2);

            for (var i = 0; i < types.Length; i++)
            {
                var x = (i + 1) * 50;

                builder.AddButton(30 + x, 20, 0x2624, 0x2625, TypeButton + i);
                builder.AddItem(15 + x, 30, DoorGraphics.GetAll(types[i])[0].ClosedId);
            }
        }
    }

    private void AddDoor(
        ref DynamicGumpBuilder builder, int x, int y, int buttonX, int buttonY, int buttonId,
        params ReadOnlySpan<DoorFacing> facings
    )
    {
        for (var i = 0; i < facings.Length; i++)
        {
            if (DoorGraphics.TryGet(_type, facings[i], out var graphic))
            {
                builder.AddItem(x, y, graphic.ClosedId);
                builder.AddButton(buttonX, buttonY, buttonId, buttonId, FacingButton + (int)facings[i]);
                return;
            }
        }
    }

    private static void AddBlueBack(ref DynamicGumpBuilder builder, int width, int height)
    {
        builder.AddBackground(0, 0, width - 00, height - 00, 0xE10);
        builder.AddBackground(8, 5, width - 16, height - 11, 0x053);
        builder.AddImageTiled(15, 14, width - 29, height - 29, 0xE14);
        builder.AddAlphaRegion(15, 14, width - 29, height - 29);
    }

    public override void OnResponse(NetState sender, in RelayInfo info)
    {
        var from = sender.Mobile;
        var button = info.ButtonID;

        if (button == 0)
        {
            if (_type != null)
            {
                _type = null;
            }
            else
            {
                return;
            }
        }
        else if (button == 1) // Next
        {
            _page++;
            if (_page >= Pages.Length)
            {
                _page = 0;
            }
        }
        else if (button == 2) // Prev
        {
            _page--;
            if (_page < 0)
            {
                _page = Pages.Length - 1;
            }
        }
        else if (_type == null)
        {
            var types = Pages[_page];
            var index = button - TypeButton;

            if (index < 0 || index >= types.Length)
            {
                return;
            }

            _type = types[index];
        }
        else if (button == LinkButton)
        {
            CommandSystem.Handle(from, $"{CommandSystem.Prefix}Link");
        }
        else
        {
            var facing = (DoorFacing)(button - FacingButton);

            if (DoorGraphics.TryGet(_type, facing, out _))
            {
                CommandSystem.Handle(from, $"{CommandSystem.Prefix}Add {_type.Name} {facing}");
            }
        }

        from.SendGump(this);
    }
}

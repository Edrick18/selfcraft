using Godot;
using Selfcraft.Core.Help;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Teil des Inventarfensters: das Brett mit dem eingebrannten Titel oben und an Stationen der Knopf „?“, der die passende Seite im Lexikon
/// aufschlägt. Erklärungen stehen nur dort, nicht im Fenster.
/// </summary>
public partial class InventoryScreen
{
    private TextureRect _titleIcon = null!;
    private Label _title = null!, _titleNote = null!;
    private Button _helpButton = null!;
    private PanelContainer _viewPanel = null!;
    private ushort _helpItem; // Gegenstand der offenen Station, 0: kein Knopf „?“

    private void BuildTitleBar(Control parent)
    {
        var plate = new PanelContainer();
        plate.AddThemeStyleboxOverride("panel", UiTheme.Board(8));
        parent.AddChild(plate);
        LetMainMove(plate); // InventoryScreen.Side.cs
        var row = new HBoxContainer { CustomMinimumSize = new Vector2(0, 30) };
        row.AddThemeConstantOverride("separation", 10);
        plate.AddChild(row);
        row.AddChild(new Control { CustomMinimumSize = new Vector2(12, 0) }); // Platz neben den Eisenbändern
        _titleIcon = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            CustomMinimumSize = new Vector2(30, 30),
        };
        row.AddChild(_titleIcon);
        _title = new Label { VerticalAlignment = VerticalAlignment.Center };
        UiTheme.Burn(_title, 23);
        row.AddChild(_title);
        _titleNote = new Label { VerticalAlignment = VerticalAlignment.Center, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, ClipText = true };
        UiTheme.Burn(_titleNote, 15);
        _titleNote.AddThemeFontOverride("font", UiFont.Text);
        row.AddChild(_titleNote);
        BuildModes(row); // Denkendes Lager: Vorrätig / Herstellbar
        _helpButton = new Button
        {
            Text = "?", TooltipText = "Lexikon", FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(36, 30), Visible = false,
        };
        _helpButton.Pressed += () => { if (_helpItem != 0) OpenLexicon?.Invoke(Lexicon.HelpFor(_helpItem)); };
        row.AddChild(_helpButton);
        row.AddChild(new Control { CustomMinimumSize = new Vector2(12, 0) });
    }

    /// <summary>Zu welchem Gegenstand der Knopf „?“ führt; 0 blendet ihn aus.</summary>
    private void SetHelpItem(ushort item)
    {
        _helpItem = item;
        _helpButton.Visible = item != 0;
    }

    /// <summary>Titel, Bild des Blocks und die Kurzangabe daneben.</summary>
    private void SetTitle(string title, ushort block, string note)
    {
        _title.Text = title;
        _titleNote.Text = note;
        var icon = block == 0 ? null : BlockMaterials.Icon(block);
        _titleIcon.ShowIcon(icon);
        _titleIcon.Visible = icon is not null;
    }

    private static ushort TitleBlock(ContainerKind kind) => kind switch
    {
        ContainerKind.Campfire => BlockIds.Campfire,
        ContainerKind.Smelter => BlockIds.Smelter,
        ContainerKind.Forge => BlockIds.Forge,
        ContainerKind.Cementation => BlockIds.CementationFurnace,
        ContainerKind.Coffin => Selfcraft.Core.Content.OreIds.StoneCoffin,
        ContainerKind.CokeOven => BlockIds.CokeOvenDoor,
        ContainerKind.BlastFurnace => BlockIds.BlastHearth,
        ContainerKind.Finery => BlockIds.FineryForge,
        ContainerKind.SteamEngine => BlockIds.SteamEngine,
        ContainerKind.SteamBoiler => BlockIds.SteamBoiler,
        ContainerKind.Mill => BlockIds.Millstone,
        ContainerKind.Sawmill => BlockIds.Sawmill,
        ContainerKind.WireDrawer => BlockIds.WireDrawer,
        ContainerKind.SteamHammer => BlockIds.SteamHammer,
        ContainerKind.Anvil => BlockIds.Anvil,
        ContainerKind.Barrel => BlockIds.Barrel,
        ContainerKind.Vessel => BlockIds.Vessel,
        ContainerKind.ReedBasket => BlockIds.ReedBasket,
        ContainerKind.Chest => BlockIds.Chest,
        ContainerKind.LargeChest => Stowage.LargeChest, // Paket Chests
        ContainerKind.TreasureChest => Core.Content.FurnishIds.Treasure, // Paket Furnish
        ContainerKind.Crate => Stowage.Crate,
        ContainerKind.Amphora => Core.Content.VariantIds.Amphora, // Content/Variants
        ContainerKind.BoundChest => Core.Content.VariantIds.BoundChest,
        ContainerKind.DrawerCabinet => Core.Content.VariantIds.DrawerCabinet,
        ContainerKind.Locker => Core.Content.VariantIds.Locker,
        Core.Content.GardenIds.MailboxKind => Core.Content.GardenIds.Mailbox, // Paket Garden
        ContainerKind.Cupboard => Shelves.Cupboard,
        ContainerKind.BedChest => Sleeping.ByKey("chest_bed").First,
        ContainerKind.Desk => Furniture.Desk,
        ContainerKind.HouseCabinet => Core.Content.HouseIds.Make(Core.Content.HousePart.Drawers), // Paket House
        ContainerKind.HouseSmallCabinet => Core.Content.HouseIds.Make(Core.Content.HousePart.WallCabinet),
        ContainerKind.WashingMachine => Core.Content.HouseIds.Make(Core.Content.HousePart.Washer),
        ContainerKind.InputChest => BlockIds.InputChest,
        ContainerKind.OutputChest => BlockIds.OutputChest,
        ContainerKind.Hopper => BlockIds.Hopper,
        ContainerKind.Pump => BlockIds.Pump,
        ContainerKind.StoragePort => BlockIds.StoragePort,
        ContainerKind.StorageAlarm => BlockIds.StorageAlarm,
        ContainerKind.ArmorStand => BlockIds.ArmorStand,
        ContainerKind.Battery => BlockIds.Battery,
        ContainerKind.Motor => BlockIds.ElectricMotor,
        ContainerKind.ElectricFurnace => BlockIds.ElectricFurnace,
        ContainerKind.Fridge => BlockIds.Fridge,
        ContainerKind.Freezer => BlockIds.Freezer,
        ContainerKind.IceChest => BlockIds.IceChest,
        ContainerKind.IceCabinet => BlockIds.IceCabinet,
        ContainerKind.Charger => BlockIds.Charger,
        ContainerKind.ControlBox => BlockIds.ControlBox,
        ContainerKind.CellDrive => Cells.Drive,
        ContainerKind.Crafter => Cells.Crafter,
        ContainerKind.SolderRobot => BlockIds.SolderRobot,
        ContainerKind.Lathe => BlockIds.Lathe,
        ContainerKind.CasePress => BlockIds.CasePress,
        ContainerKind.MillingMachine => BlockIds.MillingMachine,
        ContainerKind.MachiningCenter => BlockIds.MachiningCenter,
        ContainerKind.SolarPanel => BlockIds.SolarPanel,
        ContainerKind.Gantry => BlockIds.FieldGantry,
        ContainerKind.Climate => BlockIds.ClimateUnit,
        Core.Content.PipeIds.SenderBox => Core.Content.PipeIds.Sender, // Paket Pipeline
        Core.Content.PipeIds.ReceiverBox => Core.Content.PipeIds.Receiver,
        _ => 0, // Dynamo und Dampfgenerator teilen sich ein Fenster: RefreshHeader fragt den Block
    };
}

using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

/// <summary>
/// Zustand von Lehmbackofen und Rennofen, die kein Fenster haben, und der Esse. Er reist als letzter der gezeigten Stapel mit (<see cref="Net.DisplayMsg"/>), wie der Stand
/// der Eistruhe; daraus macht das Infofeld seine Zeilen und <c>Models.HandFed.cs</c> das Bild.
/// <paramref name="Lit"/>: Feuer brennt. <paramref name="Hot"/>: Backofen in der Nachhitze.
/// <paramref name="Degrees"/> auf zehn Grad genau, <paramref name="Tenths"/> Zehntel Spielstunden, die es noch dauert, <paramref name="Blooms"/> Luppen im Brand.
/// <paramref name="Stamp"/> ändert sich mit Hitze und Farbe des Metalls in Backofen und Esse, damit der Server es dann neu meldet.
/// </summary>
public readonly record struct HearthView(bool Lit, bool Hot, int Degrees, int Tenths, int Blooms, int Stamp)
{
    /// <summary>Gezeigte Stapel des Backofens: die Backplätze, das Holz, der Zustand.</summary>
    public const int OvenWood = Baking.Slots, OvenState = Baking.Slots + 1;

    /// <summary>Gezeigte Stapel des Rennofens: Kohle, Erz (alle Sorten zusammen), Luppen, der Zustand.</summary>
    public const int Coal = 0, Ore = 1, Bloom = 2, BloomeryState = 3;

    /// <summary>
    /// Gezeigte Stapel der Esse: das Stück in der Glut (nur das ist zu sehen), Holzkohle, Fertiges, der Tiegel, was in ihm liegt, der Zustand.
    /// </summary>
    public const int ForgePiece = 0, ForgeFuel = 1, ForgeDone = 2, ForgeCrucible = 3, ForgeContent = 4, ForgeState = ForgeContent + Casting.ContentSlots;

    /// <summary>So viel Erz und Holzkohle nimmt der Rennofen aus der Hand: genau einen vollen Brand.</summary>
    public const int FullOre = Smithing.MaxBlooms * Smithing.OrePerBloom, FullCoal = Smithing.MaxBlooms;

    /// <summary>Ein voller Brand Meteoreisen (Paket Erze). Brennt er, steht am Rennofen <see cref="Hot"/>.</summary>
    public const int FullMeteor = Smithing.MaxBlooms * Content.OreMetals.MeteorPerIngot;

    /// <summary>Ein voller Brand Metallbruch (<see cref="MetalItems.BloomeryScrap"/>).</summary>
    public const int FullScrap = Smithing.MaxBlooms * MetalItems.BitsPerIngot;

    /// <summary>Ein voller Brand Quarz, Amethyst oder Olivin, daraus wird Glas.</summary>
    public static int FullMelt(ushort input) => Smithing.MaxBlooms * Content.GlazeIds.PerMelt(input);

    public int Pack() => (Lit ? 1 : 0) | (Hot ? 2 : 0) | System.Math.Clamp((int)System.Math.Round(Degrees / 10.0), 0, 255) << 2
                         | System.Math.Clamp(Tenths, 0, 511) << 10 | System.Math.Clamp(Blooms, 0, 15) << 19 | (Stamp & 255) << 23;

    public static HearthView Unpack(int v) => new((v & 1) != 0, (v & 2) != 0, (v >> 2 & 255) * 10, v >> 10 & 511, v >> 19 & 15, v >> 23 & 255);

    public ItemStack Marker(ushort block) => new(block, 1, 0, Pack());

    /// <summary>Der Zustand an dieser Stelle der gezeigten Stapel; ohne Meldung ist der Ofen kalt und leer.</summary>
    public static HearthView In(IReadOnlyList<ItemStack>? shown, int at) => shown is not null && at < shown.Count ? Unpack(shown[at].Extra) : default;

    // ---------------- Infofeld ----------------

    private string Hours => $"noch {Tenths / 10.0:0.0} Spielstunden";

    /// <summary>„Die Nachhitze backt: 210 °C, noch 1,5 Spielstunden“, „Fertig: 2 Brotlaib“, „Backt: Teig 40 %“, „Feuerholz: 3 von 6“.</summary>
    public static string OvenText(IReadOnlyList<ItemStack>? shown)
    {
        var v = In(shown, OvenState);
        var spots = shown is null ? [] : shown.Take(Baking.Slots).Where(s => !s.IsEmpty).ToList();
        var lines = new List<string>();
        if (v.Lit) lines.Add($"Das Feuer heizt: {v.Degrees} °C, {v.Hours}");
        else if (v.Hot) lines.Add($"Die Nachhitze backt: {v.Degrees} °C, {v.Hours}");
        else if (v.Degrees > Heat.Ambient + 10) lines.Add($"Kühlt aus: {v.Degrees} °C");
        Add("Fertig: ", spots.Where(s => !Baking.Bakes(s.Id) && !Hardening.HoldsHeat(s.Id)));
        Add(v.Hot ? "Backt: " : "Roh: ", spots.Where(s => Baking.Bakes(s.Id)));
        lines.AddRange(spots.Where(s => Hardening.HoldsHeat(s.Id)).Select(Hardening.Status)); // was darin anlässt
        if (shown is not null && shown.Count > OvenWood && shown[OvenWood] is { IsEmpty: false } wood) lines.Add($"Feuerholz: {wood.Count} von {Baking.MaxWood}");
        return lines.Count > 0 ? string.Join("\n", lines) : "Leer";

        void Add(string head, IEnumerable<ItemStack> stacks)
        {
            // gleiche Stücke zusammen; angebackenes nennt, wie weit es ist
            var parts = stacks.GroupBy(s => (s.Id, Percent: Baking.Bakes(s.Id) ? Baking.Percent(s) : 0))
                .Select(g => (g.Sum(s => s.Count) is var n and > 1 ? $"{n} " : "") + ItemRegistry.Get(g.Key.Id).Name + (g.Key.Percent > 0 ? $" {g.Key.Percent} %" : "")).ToList();
            if (parts.Count > 0) lines.Add(head + string.Join(", ", parts));
        }
    }

    /// <summary>„Brennt: 2 Luppen, noch 5,8 Spielstunden.“, „Fertig: 2 Luppen, glühend“, „Eisenerz: 40 von 120 · Holzkohle: 2 von 6“.</summary>
    public static string BloomeryText(IReadOnlyList<ItemStack>? shown)
    {
        ItemStack At(int i) => shown is not null && i < shown.Count ? shown[i] : ItemStack.Empty;
        static string Blooms(int n) => n == 1 ? "1 Luppe" : $"{n} Luppen";
        static string Of(int n, int full) => n > full ? $"{n}" : $"{n} von {full}"; // alte Spielstände hatten mehr darin
        static string Ingots(int n) => $"{n} {ItemRegistry.Get(Metals.Ingot(Metal.MeteoricIron)).Name}";
        static string Pieces(int n, ushort id) => $"{n} × {ItemRegistry.Get(id).Name}";
        var v = In(shown, BloomeryState);
        var lines = new List<string>();
        bool glass = v.Stamp >= Content.GlazeIds.FirstGlassSetting; // beim Rennofen steht dort, was brennt (GameServer.BloomeryDisplay)
        if (v.Lit) lines.Add($"Brennt: {(glass ? Pieces(v.Blooms * Content.GlazeIds.GlassPerMelt, Content.GlazeIds.GlassOf(v.Stamp)) : v.Hot ? Ingots(v.Blooms) : Blooms(v.Blooms))}, {v.Hours}.");
        if (At(Bloom) is { IsEmpty: false } done)
            lines.Add($"Fertig: {(done.Id == ItemIds.Bloom ? Blooms(done.Count) : done.Id == Metals.Ingot(Metal.MeteoricIron) ? Ingots(done.Count) : Pieces(done.Count, done.Id))}"
                      + (Heat.GlowStep(Heat.Of(done)) > 0 ? ", glühend" : ""));
        int ore = At(Ore).Count, coal = At(Coal).Count;
        string fuel = ItemRegistry.Get(At(Coal) is { IsEmpty: false } used ? used.Id : ItemIds.Charcoal).Name; // Holzkohle, Koks oder Kohle
        if (At(Ore).Id == Content.OreIds.MeteorChunk) lines.Add($"Meteoreisen: {Of(ore, FullMeteor)} · {fuel}: {Of(coal, FullCoal)}");
        else if (MetalItems.IsBits(At(Ore).Id)) lines.Add($"{ItemRegistry.Get(At(Ore).Id).Name}: {Of(ore, FullScrap)} · {fuel}: {Of(coal, FullCoal)}");
        else if (Content.GlazeIds.GlassFrom(At(Ore).Id) != 0) lines.Add($"{ItemRegistry.Get(At(Ore).Id).Name}: {Of(ore, FullMelt(At(Ore).Id))} · {fuel}: {Of(coal, FullCoal)}");
        else if (ore + coal > 0) lines.Add($"Eisenerz: {Of(ore, FullOre)} · {fuel}: {Of(coal, FullCoal)}");
        return lines.Count > 0 ? string.Join("\n", lines) : "Leer";
    }

    /// <summary>
    /// Wie in Vintage Story stehen Inhalt und Temperatur beim Anschauen da: „Das Feuer brennt: 1210 °C, noch 3,3 Spielstunden“, „2 Eisenbarren: 860 °C, glüht
    /// orange“, „Im Tiegel: 40 Hämatitbrocken“, „Holzkohle: 12“.
    /// </summary>
    public static string ForgeText(IReadOnlyList<ItemStack>? shown)
    {
        ItemStack At(int i) => shown is not null && i < shown.Count ? shown[i] : ItemStack.Empty;
        static string Some(ItemStack s) => (s.Count > 1 ? $"{s.Count} " : "") + ItemRegistry.Get(s.Id).Name;
        var v = In(shown, ForgeState);
        var lines = new List<string>();
        if (v.Lit) lines.Add($"Das Feuer brennt: {v.Degrees} °C, {v.Hours}");
        else if (v.Degrees > Heat.Ambient + 10) lines.Add($"Kühlt aus: {v.Degrees} °C");
        if (At(ForgePiece) is { IsEmpty: false } piece) lines.Add(Hardening.HoldsHeat(piece.Id) ? Hardening.Status(piece) : $"{Some(piece)}: {Heat.Text(Heat.Of(piece))}");
        var melting = Enumerable.Range(ForgeContent, Casting.ContentSlots).Select(At).Where(s => !s.IsEmpty).GroupBy(s => s.Id).Select(g => Some(new ItemStack(g.Key, g.Sum(s => s.Count)))).ToList();
        var crucible = At(ForgeCrucible);
        if (crucible.Id == ItemIds.CrucibleMolten) lines.Add(Casting.Describe(crucible));
        if (melting.Count > 0) lines.Add((crucible.IsEmpty ? "Ohne Tiegel: " : "Im Tiegel: ") + string.Join(", ", melting));
        else if (crucible.Id == ItemIds.Crucible) lines.Add("Tiegel leer");
        if (At(ForgeDone) is { IsEmpty: false } done) lines.Add("Fertig: " + Some(done));
        if (At(ForgeFuel) is { IsEmpty: false } fuel) lines.Add($"{ItemRegistry.Get(fuel.Id).Name}: {fuel.Count}");
        return lines.Count > 0 ? string.Join("\n", lines) : "Leer";
    }
}

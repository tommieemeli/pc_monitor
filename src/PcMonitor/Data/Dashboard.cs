using System.Text.RegularExpressions;
using LibreHardwareMonitor.Hardware;
using PcMonitor.UI;

namespace PcMonitor.Data;

/// <summary>
/// Muuntaa raa'at anturit näkymän korteiksi: CPU, GPU, jäähdytys, RAM, emolevy, levyt.
/// </summary>
public static partial class Dashboard
{
    // Raja-arvot värikoodaukselle (°C)
    const float CpuWarn = 75, CpuHot = 90;
    const float GpuWarn = 75, GpuHot = 85;
    const float DiskWarn = 50, DiskHot = 60;
    const float LiquidWarn = 36, LiquidHot = 42;
    const float BoardWarn = 70, BoardHot = 90;

    [GeneratedRegex(@"vcore|cpu core|cpu vdd|vddcr|soc|vccsa|vccio|vcc ?gt|vid", RegexOptions.IgnoreCase)]
    private static partial Regex CpuVoltageName();

    [GeneratedRegex(@"dram|dimm|vddq|memory|vdd mem", RegexOptions.IgnoreCase)]
    private static partial Regex RamVoltageName();

    [GeneratedRegex(@"water|liquid|coolant|t_sensor|pump", RegexOptions.IgnoreCase)]
    private static partial Regex LiquidName();

    public static List<CardModel> Build(SensorService svc, Labels labels)
    {
        var all = svc.AllHardware();
        var superIo = all.Where(h => h.HardwareType == HardwareType.SuperIO).ToList();
        var gpus = all.Where(IsGpu).ToList();
        // Jos koneessa on erillinen näytönohjain, piilotetaan Intelin integroitu
        if (gpus.Any(g => g.HardwareType != HardwareType.GpuIntel))
            gpus = gpus.Where(g => g.HardwareType != HardwareType.GpuIntel).ToList();

        var cards = new List<CardModel>();
        int i = 0;
        foreach (var cpu in all.Where(h => h.HardwareType == HardwareType.Cpu))
            cards.Add(Cpu(cpu, superIo, i++, labels));
        i = 0;
        foreach (var gpu in gpus)
            cards.Add(Gpu(gpu, i++));
        cards.Add(Cooling(all, superIo, gpus, labels));
        cards.Add(Memory(all, superIo, labels));
        var board = Motherboard(all, superIo, labels);
        if (board != null) cards.Add(board);
        var disks = Storage(all);
        if (disks != null) cards.Add(disks);
        return cards.Select(c => c.Compact()).ToList();
    }

    static bool IsGpu(IHardware h) => h.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel;

    // ───────────────────────────── CPU ─────────────────────────────

    static CardModel Cpu(IHardware cpu, List<IHardware> superIo, int index, Labels labels)
    {
        var card = new CardModel { Key = "cpu" + index, Title = "Prosessori", Subtitle = cpu.Name };

        var temp = Find(cpu, SensorType.Temperature, "CPU Package", "Core (Tctl/Tdie)", "Tctl/Tdie", "Tdie", "Tctl", "Core Max", "Core Average")
                   ?? Of(cpu, SensorType.Temperature).FirstOrDefault(s => !s.Name.Contains("Distance"));
        var load = Find(cpu, SensorType.Load, "CPU Total");
        var power = Find(cpu, SensorType.Power, "CPU Package", "Package") ?? Of(cpu, SensorType.Power).FirstOrDefault();
        var coreClocks = Of(cpu, SensorType.Clock).Where(s => s.Name.Contains("Core") && s.Value > 0).Select(s => s.Value!.Value).ToList();
        if (temp != null && !Valid(temp)) temp = null; // ilman ajuria arvo on 0
        if (power is { Value: <= 0 }) power = null;

        card.Heroes.Add(TempHero("Lämpötila", temp, CpuWarn, CpuHot));
        card.Heroes.Add(LoadHero("Kuorma", load));
        card.Heroes.Add(new Hero("Teho", power != null ? $"{power.Value:0} W" : "–", null, Theme.Accent));
        card.Heroes.Add(new Hero("Kello (keskim.)",
            coreClocks.Count > 0 ? $"{coreClocks.Average() / 1000:0.00} GHz" : "–", null, Theme.Accent));

        // Jännitteet: emolevyn SuperIO-piirin Vcore yms. + prosessorin omat
        card.Rows.Add(Row.Header("Jännitteet"));
        foreach (var s in superIo.SelectMany(h => Of(h, SensorType.Voltage)).Where(s => CpuVoltageName().IsMatch(s.Name)))
            card.Rows.Add(SensorRow(s, labels, withMinMax: true));
        foreach (var s in Of(cpu, SensorType.Voltage).Where(s => !s.Name.Contains('#')))
            card.Rows.Add(SensorRow(s, labels, withMinMax: true));
        var vids = Of(cpu, SensorType.Voltage).Where(s => s.Name.Contains('#')).Select(s => s.Value!.Value).ToList();
        // VID on vain pyydetty jännite (Zen 4:llä usein epäluotettava) → näytetään vain jos Vcorea ei saada emolevyltä
        bool hasVcore = card.Rows.Count > 1;
        if (vids.Count > 0 && !hasVcore)
            card.Rows.Add(new Row(RowKind.Item, "Ytimien VID (keskim.)", $"{vids.Average():0.000} V", $"max {vids.Max():0.000} V"));

        card.Rows.Add(Row.Header("Lämpötilat"));
        foreach (var s in Of(cpu, SensorType.Temperature).Where(s => !s.Name.Contains('#') && !s.Name.Contains("Distance") && Valid(s)))
            card.Rows.Add(TempRow(s, labels, CpuWarn, CpuHot));
        var coreTemps = Of(cpu, SensorType.Temperature).Where(s => s.Name.Contains('#') && !s.Name.Contains("Distance")).ToList();
        if (coreTemps.Count > 0 && !Of(cpu, SensorType.Temperature).Any(s => s.Name == "Core Max"))
        {
            var hottest = coreTemps.MaxBy(s => s.Value!.Value)!;
            card.Rows.Add(new Row(RowKind.Item, $"Kuumin ydin ({hottest.Name})", Fmt(hottest),
                "", null, Theme.Severity(hottest.Value!.Value, CpuWarn, CpuHot)));
        }

        card.Rows.Add(Row.Header("Teho ja kellot"));
        foreach (var s in Of(cpu, SensorType.Power).Where(s => !s.Name.Contains('#') && s.Value > 0))
            card.Rows.Add(SensorRow(s, labels, withMinMax: true));
        if (coreClocks.Count > 0)
            card.Rows.Add(new Row(RowKind.Item, "Ydinkellot", $"{coreClocks.Average():0} MHz", $"max {coreClocks.Max():0} MHz"));
        var bus = Find(cpu, SensorType.Clock, "Bus Speed");
        if (bus is { Value: > 0 }) card.Rows.Add(SensorRow(bus, labels));
        return card;
    }

    // ───────────────────────────── GPU ─────────────────────────────

    static CardModel Gpu(IHardware gpu, int index)
    {
        var card = new CardModel { Key = "gpu" + index, Title = "Näytönohjain", Subtitle = gpu.Name };

        var temp = Find(gpu, SensorType.Temperature, "GPU Core", "GPU Temperature") ?? Of(gpu, SensorType.Temperature).FirstOrDefault();
        var load = Find(gpu, SensorType.Load, "GPU Core", "D3D 3D") ?? Of(gpu, SensorType.Load).FirstOrDefault();
        var power = Find(gpu, SensorType.Power, "GPU Package", "GPU Power", "GPU Board Power", "GPU Core") ?? Of(gpu, SensorType.Power).FirstOrDefault();
        var memUsed = Find(gpu, SensorType.SmallData, "GPU Memory Used", "D3D Dedicated Memory Used");
        var memTotal = Find(gpu, SensorType.SmallData, "GPU Memory Total", "D3D Dedicated Memory Total");

        card.Heroes.Add(TempHero("Lämpötila", temp, GpuWarn, GpuHot));
        card.Heroes.Add(LoadHero("Kuorma", load));
        card.Heroes.Add(new Hero("Teho", power != null ? $"{power.Value:0} W" : "–", null, Theme.Accent));
        if (memUsed != null)
        {
            float? frac = memTotal?.Value > 0 ? memUsed.Value / memTotal.Value : null;
            card.Heroes.Add(new Hero(memTotal != null ? $"VRAM / {memTotal.Value / 1024:0} GB" : "VRAM",
                $"{memUsed.Value / 1024:0.0} GB", frac, Theme.Accent));
        }

        card.Rows.Add(Row.Header("Lämpötilat"));
        foreach (var s in Of(gpu, SensorType.Temperature))
            card.Rows.Add(TempRow(s, null, GpuWarn, GpuHot));

        card.Rows.Add(Row.Header("Kellot"));
        foreach (var s in Of(gpu, SensorType.Clock))
            card.Rows.Add(SensorRow(s, null, withMinMax: true));

        card.Rows.Add(Row.Header("Jännite ja teho"));
        foreach (var s in Of(gpu, SensorType.Voltage))
            card.Rows.Add(SensorRow(s, null, withMinMax: true));
        foreach (var s in Of(gpu, SensorType.Power))
            card.Rows.Add(SensorRow(s, null, withMinMax: true));

        card.Rows.Add(Row.Header("Kuorma"));
        foreach (var s in Of(gpu, SensorType.Load).Where(s => s != load && s.Name.StartsWith("GPU") && s.Name != "GPU Board Power"))
            card.Rows.Add(new Row(RowKind.Item, s.Name, Fmt(s), "", s.Value / 100f));
        return card;
    }

    // ───────────────────────────── Jäähdytys ─────────────────────────────

    sealed record FanInfo(IHardware Hw, ISensor Fan, ISensor? Control, string Label, bool IsPump);

    static CardModel Cooling(List<IHardware> all, List<IHardware> superIo, List<IHardware> gpus, Labels labels)
    {
        var card = new CardModel
        {
            Key = "cooling",
            Title = "Jäähdytys",
            Subtitle = "Tuplaklikkaa nimeä nimetäksesi (esim. Fan #2 → Pumppu)",
        };

        var coolers = all.Where(h => h.HardwareType == HardwareType.Cooler).ToList();
        var sources = superIo.Concat(all.Where(h => h.HardwareType == HardwareType.EmbeddedController)).Concat(coolers).ToList();

        var fans = new List<FanInfo>();
        var hiddenHeaders = new List<string>();
        foreach (var h in sources.Concat(gpus))
        {
            foreach (var f in Of(h, SensorType.Fan))
            {
                var custom = labels.Get(f.Identifier.ToString());
                string label = custom ?? (IsGpu(h) && !f.Name.Contains("GPU") ? "GPU " + f.Name
                                        : h.HardwareType == HardwareType.Cooler ? $"{Short(h.Name)} {f.Name}"
                                        : f.Name);
                // Emolevyn liittimet, joissa ei ole koskaan pyörinyt mitään, piilotetaan
                if (h.HardwareType == HardwareType.SuperIO && custom == null && (f.Max ?? 0) < 1)
                {
                    hiddenHeaders.Add(f.Name.Replace("Fan ", ""));
                    continue;
                }
                bool pump = label.Contains("pump", StringComparison.OrdinalIgnoreCase)
                         || label.Contains("pumppu", StringComparison.OrdinalIgnoreCase)
                         || f.Name.Contains("pump", StringComparison.OrdinalIgnoreCase);
                fans.Add(new FanInfo(h, f, MatchControl(h, f), label, pump));
            }
        }

        var liquidTemps = coolers.SelectMany(h => Of(h, SensorType.Temperature))
            .Concat(superIo.SelectMany(h => Of(h, SensorType.Temperature))
                .Where(s => LiquidName().IsMatch(labels.Get(s.Identifier.ToString()) ?? s.Name) && Valid(s)))
            .ToList();
        var flows = all.SelectMany(h => Of(h, SensorType.Flow)).ToList();

        var pumps = fans.Where(f => f.IsPump).ToList();
        var others = fans.Where(f => !f.IsPump).ToList();
        var gpuFans = others.Where(f => IsGpu(f.Hw)).ToList();
        var caseFans = others.Except(gpuFans).ToList();

        // Isot luvut
        if (pumps.Count > 0)
            card.Heroes.Add(new Hero("Pumppu", $"{pumps[0].Fan.Value:0} rpm", ControlFraction(pumps[0]), Theme.Cool));
        if (liquidTemps.Count > 0)
            card.Heroes.Add(TempHero("Neste", liquidTemps[0], LiquidWarn, LiquidHot));
        var spinning = caseFans.Where(f => f.Fan.Value > 0).ToList();
        if (caseFans.Count > 0)
            card.Heroes.Add(new Hero($"Tuulettimet ({spinning.Count}/{caseFans.Count} pyörii)",
            spinning.Count > 0 ? $"{spinning.Average(f => f.Fan.Value!.Value):0} rpm" : "–", null, Theme.Accent));
        if (card.Heroes.Count < 3 && gpuFans.Count > 0)
            card.Heroes.Add(new Hero("GPU-tuulettimet", $"{gpuFans.Average(f => f.Fan.Value!.Value):0} rpm",
                ControlFraction(gpuFans[0]), Theme.Accent));

        card.Rows.Add(Row.Header("Vesijäähdytys"));
        foreach (var f in pumps) card.Rows.Add(FanRow(f));
        foreach (var s in liquidTemps) card.Rows.Add(TempRow(s, labels, LiquidWarn, LiquidHot));
        foreach (var s in flows) card.Rows.Add(SensorRow(s, labels));
        foreach (var h in coolers)
            foreach (var s in h.Sensors.Where(s => s.Value.HasValue && s.SensorType is SensorType.Voltage or SensorType.Power or SensorType.Level))
                card.Rows.Add(SensorRow(s, labels));

        card.Rows.Add(Row.Header("Tuulettimet"));
        foreach (var f in caseFans) card.Rows.Add(FanRow(f));

        card.Rows.Add(Row.Header("Näytönohjain"));
        foreach (var f in gpuFans) card.Rows.Add(FanRow(f));

        if (fans.Count == 0)
            card.Rows.Add(Row.Note("Tuulettimia ei löytynyt – katso ilmoitus ikkunan yläosassa."));
        if (hiddenHeaders.Count > 0)
            card.Rows.Add(Row.Note($"Ei rpm-signaalia: Fan {string.Join(", ", hiddenHeaders)} (tyhjä tai jakajan takana)"));
        card.Rows.Add(Row.Note(fans.Any(f => f.Control?.Control?.ControlMode is ControlMode.Default or ControlMode.Software)
            ? "Palkki = ohjausarvo (PWM/DC %). Tila: auto = BIOS/laitteen oma käyrä."
            : "Palkki ja % = ohjausarvo (PWM/DC), jonka BIOSin tuuletinkäyrä asettaa."));
        return card;
    }

    static ISensor? MatchControl(IHardware h, ISensor fan)
    {
        var controls = Of(h, SensorType.Control).ToList();
        return controls.FirstOrDefault(c => c.Name == fan.Name)
            ?? controls.FirstOrDefault(c => c.Index == fan.Index)
            ?? (controls.Count == 1 && Of(h, SensorType.Fan).Count() == 1 ? controls[0] : null);
    }

    static float? ControlFraction(FanInfo f) => f.Control?.Value / 100f;

    static Row FanRow(FanInfo f)
    {
        string extra = "";
        if (f.Control != null)
        {
            string mode = f.Control.Control?.ControlMode switch
            {
                ControlMode.Software => "manuaali",
                ControlMode.Default => "auto",
                _ => "",
            };
            extra = mode.Length > 0 ? $"{f.Control.Value:0} % · {mode}" : $"{f.Control.Value:0} %";
        }
        var value = f.Fan.Value!.Value;
        string text = value < 1 ? "pysähtynyt" : $"{value:0} rpm";
        var color = value < 1 ? Theme.Muted : f.IsPump ? Theme.Cool : Theme.Text;
        return new Row(RowKind.Item, f.Label, text, extra, ControlFraction(f), color, f.Fan.Identifier.ToString(),
            f.IsPump ? Theme.Cool : Theme.Accent);
    }

    // ───────────────────────────── RAM ─────────────────────────────

    static CardModel Memory(List<IHardware> all, List<IHardware> superIo, Labels labels)
    {
        var card = new CardModel { Key = "ram", Title = "Muisti (RAM)" };
        var mem = all.Where(h => h.HardwareType == HardwareType.Memory).ToList();
        // Fyysinen muisti (/ram) ja virtuaalimuisti (/vram) käyttävät samoja anturinimiä
        // ("Memory Used" jne.), joten ne erotetaan laitteen tunnisteen perusteella.
        // Vanhemmissa kirjastoversioissa virtuaalimuistin anturit ovat nimellä "Virtual Memory …".
        var ram = mem.Where(h => h.Identifier.ToString() == "/ram").SelectMany(h => h.Sensors).Where(s => s.Value.HasValue).ToList();
        var vram = mem.Where(h => h.Identifier.ToString() == "/vram").SelectMany(h => h.Sensors).Where(s => s.Value.HasValue).ToList();
        var anyMem = mem.SelectMany(h => h.Sensors).Where(s => s.Value.HasValue).ToList();

        static ISensor? ByName(List<ISensor> list, SensorType t, params string[] names) =>
            names.Select(n => list.FirstOrDefault(s => s.SensorType == t && s.Name == n)).FirstOrDefault(s => s != null);
        var used = ByName(ram, SensorType.Data, "Memory Used");
        var avail = ByName(ram, SensorType.Data, "Memory Available");
        var load = ByName(ram, SensorType.Load, "Memory");
        var vUsed = ByName(vram, SensorType.Data, "Memory Used") ?? ByName(anyMem, SensorType.Data, "Virtual Memory Used");
        var vAvail = ByName(vram, SensorType.Data, "Memory Available") ?? ByName(anyMem, SensorType.Data, "Virtual Memory Available");
        var vLoad = ByName(vram, SensorType.Load, "Memory") ?? ByName(anyMem, SensorType.Load, "Virtual Memory");

        float? total = used != null && avail != null ? used.Value + avail.Value : null;
        card.Heroes.Add(new Hero(total != null ? $"Käytössä / {total:0} GB" : "Käytössä",
            used != null ? $"{used.Value:0.0} GB" : "–", load?.Value / 100f,
            load != null ? Theme.Severity(load.Value!.Value, 75, 90) : Theme.Accent));
        card.Heroes.Add(LoadHero("Kuorma", load));
        if (avail != null)
            card.Heroes.Add(new Hero("Vapaana", $"{avail.Value:0.0} GB", null, Theme.Accent));

        card.Rows.Add(Row.Header("Virtuaalimuisti"));
        if (vUsed != null && vAvail != null)
            card.Rows.Add(new Row(RowKind.Item, "Käytössä", $"{vUsed.Value:0.0} GB",
                $"/ {vUsed.Value + vAvail.Value:0} GB", vLoad?.Value / 100f));

        // Muistikampojen omat lämpöanturit (DDR5 ja osa DDR4:stä)
        card.Rows.Add(Row.Header("Muistikammat"));
        foreach (var h in mem)
            foreach (var s in Of(h, SensorType.Temperature).Where(s => s.Name.StartsWith("DIMM") && Valid(s)))
                card.Rows.Add(TempRow(s, labels, 60, 75)); // anturin nimi "DIMM #n" (SPD-nimi voi lukeutua sotkuisena)

        card.Rows.Add(Row.Header("Jännitteet"));
        foreach (var s in superIo.SelectMany(h => Of(h, SensorType.Voltage)).Where(s => RamVoltageName().IsMatch(s.Name)))
            card.Rows.Add(SensorRow(s, labels, withMinMax: true));
        foreach (var h in mem)
            foreach (var s in Of(h, SensorType.Voltage))
                card.Rows.Add(SensorRow(s, labels, withMinMax: true));
        return card;
    }

    // ───────────────────────────── Emolevy ─────────────────────────────

    static CardModel? Motherboard(List<IHardware> all, List<IHardware> superIo, Labels labels)
    {
        var mb = all.FirstOrDefault(h => h.HardwareType == HardwareType.Motherboard);
        if (mb == null) return null;
        var card = new CardModel
        {
            Key = "board",
            Title = "Emolevy",
            Subtitle = mb.Name + (superIo.Count > 0 ? "  ·  " + string.Join(", ", superIo.Select(s => s.Name)) : ""),
        };

        card.Rows.Add(Row.Header("Lämpötilat"));
        foreach (var s in superIo.SelectMany(h => Of(h, SensorType.Temperature)).Where(Valid))
            card.Rows.Add(TempRow(s, labels, BoardWarn, BoardHot));

        card.Rows.Add(Row.Header("Jännitteet"));
        foreach (var s in superIo.SelectMany(h => Of(h, SensorType.Voltage)).Where(s => s.Value > 0.05f))
            card.Rows.Add(SensorRow(s, labels, withMinMax: true));

        if (superIo.Count == 0)
            card.Rows.Add(Row.Note("Emolevyn anturipiiriä ei löytynyt (vaatii PawnIO-ajurin ja ylläpito-oikeudet)."));
        return card;
    }

    // ───────────────────────────── Levyt ─────────────────────────────

    static CardModel? Storage(List<IHardware> all)
    {
        var disks = all.Where(h => h.HardwareType == HardwareType.Storage).ToList();
        if (disks.Count == 0) return null;
        var card = new CardModel { Key = "storage", Title = "Levyt" };
        foreach (var d in disks)
        {
            var t = Find(d, SensorType.Temperature, "Temperature", "Composite Temperature") ?? Of(d, SensorType.Temperature).FirstOrDefault();
            var used = Find(d, SensorType.Load, "Used Space");
            card.Rows.Add(new Row(RowKind.Item, d.Name,
                t != null ? Fmt(t) : "–",
                used != null ? $"{used.Value:0} % käytetty" : "",
                used?.Value / 100f,
                t != null ? Theme.Severity(t.Value!.Value, DiskWarn, DiskHot) : Theme.Muted));
        }
        return card;
    }

    // ───────────────────────────── Apurit ─────────────────────────────

    static IEnumerable<ISensor> Of(IHardware h, SensorType t) =>
        h.Sensors.Where(s => s.SensorType == t && s.Value.HasValue && !float.IsNaN(s.Value.Value));

    static ISensor? Find(IHardware h, SensorType t, params string[] names)
    {
        foreach (var n in names)
        {
            var s = Of(h, t).FirstOrDefault(x => x.Name.Equals(n, StringComparison.OrdinalIgnoreCase));
            if (s != null) return s;
        }
        return null;
    }

    /// <summary>Kytkemättömät lämpöanturit näyttävät usein -55, 0 tai 127 °C.</summary>
    static bool Valid(ISensor s) => s.Value is > 1 and < 115;

    static string Short(string name) => name.Length > 18 ? name[..18] : name;

    static Hero TempHero(string label, ISensor? s, float warn, float hot) =>
        s == null
            ? new Hero(label, "–", null, Theme.Muted)
            : new Hero(label, $"{s.Value:0} °C", s.Value / 100f, Theme.Severity(s.Value!.Value, warn, hot));

    static Hero LoadHero(string label, ISensor? s) =>
        s == null
            ? new Hero(label, "–", null, Theme.Muted)
            : new Hero(label, $"{s.Value:0} %", s.Value / 100f, Theme.Severity(s.Value!.Value, 80, 95));

    static Row TempRow(ISensor s, Labels? labels, float warn, float hot, string? labelOverride = null) =>
        new(RowKind.Item,
            labels?.Get(s.Identifier.ToString()) ?? labelOverride ?? s.Name,
            Fmt(s),
            s.Max.HasValue ? $"max {s.Max:0} °C" : "",
            null,
            Theme.Severity(s.Value!.Value, warn, hot),
            labels != null ? s.Identifier.ToString() : null);

    static Row SensorRow(ISensor s, Labels? labels, bool withMinMax = false)
    {
        string extra = "";
        if (withMinMax && s.Min.HasValue && s.Max.HasValue)
            extra = s.SensorType == SensorType.Voltage
                ? $"{s.Min:0.000} – {s.Max:0.000}"
                : $"max {Fmt(s.SensorType, s.Max.Value)}";
        return new Row(RowKind.Item,
            labels?.Get(s.Identifier.ToString()) ?? s.Name,
            Fmt(s), extra, null, null,
            labels != null ? s.Identifier.ToString() : null);
    }

    static string Fmt(ISensor s) => Fmt(s.SensorType, s.Value ?? 0);

    static string Fmt(SensorType t, float v) => t switch
    {
        SensorType.Temperature => $"{v:0.0} °C",
        SensorType.Voltage => $"{v:0.000} V",
        SensorType.Current => $"{v:0.00} A",
        SensorType.Power => $"{v:0.0} W",
        SensorType.Clock => $"{v:0} MHz",
        SensorType.Frequency => $"{v:0} Hz",
        SensorType.Load or SensorType.Control or SensorType.Level => $"{v:0} %",
        SensorType.Fan => $"{v:0} rpm",
        SensorType.Flow => $"{v:0} L/h",
        SensorType.Data => $"{v:0.0} GB",
        SensorType.SmallData => $"{v:0} MB",
        SensorType.Throughput => $"{v / 1024 / 1024:0.0} MB/s",
        _ => $"{v:0.##}",
    };
}

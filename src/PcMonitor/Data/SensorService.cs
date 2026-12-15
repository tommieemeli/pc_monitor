using LibreHardwareMonitor.Hardware;

namespace PcMonitor.Data;

/// <summary>Ohut kääre LibreHardwareMonitorin ympärille.</summary>
public sealed class SensorService : IDisposable
{
    readonly Computer _pc;

    public SensorService()
    {
        _pc = new Computer
        {
            IsCpuEnabled = true,
            IsGpuEnabled = true,
            IsMemoryEnabled = true,
            IsMotherboardEnabled = true, // sisältää SuperIO-piirin: tuulettimet, jännitteet
            IsControllerEnabled = true,  // USB-ohjaimet ja AIO-vesijäähdyttimet
            IsStorageEnabled = true,
            // Verkko, akku ja virtalähde pois → vähemmän kyselyitä
        };
        _pc.Open();
    }

    public static bool PawnIoInstalled
    {
        get
        {
            try { return LibreHardwareMonitor.PawnIo.PawnIo.IsInstalled; }
            catch { return false; }
        }
    }

    /// <summary>Lukee kaikki anturit. Kutsutaan taustasäikeessä.</summary>
    public void Update()
    {
        foreach (var h in _pc.Hardware) Update(h);
    }

    static void Update(IHardware h)
    {
        h.Update();
        foreach (var sub in h.SubHardware) Update(sub);
    }

    /// <summary>Kaikki laitteet litistettynä (myös alilaitteet, kuten SuperIO).</summary>
    public List<IHardware> AllHardware()
    {
        var list = new List<IHardware>();
        void Add(IHardware h)
        {
            list.Add(h);
            foreach (var s in h.SubHardware) Add(s);
        }
        foreach (var h in _pc.Hardware) Add(h);
        return list;
    }

    public void Dispose() => _pc.Close();

    /// <summary>Kirjoittaa koko laite- ja anturipuun tekstitiedostoon vianetsintää varten.</summary>
    public static void Dump(string path, bool isAdmin)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Admin: {isAdmin}");
        try { sb.AppendLine($"PawnIO installed: {PawnIoInstalled}, version: {LibreHardwareMonitor.PawnIo.PawnIo.Version}"); }
        catch (Exception ex) { sb.AppendLine("PawnIO: " + ex.Message); }

        using var svc = new SensorService();
        svc.Update();
        Thread.Sleep(1000);
        svc.Update();

        void Write(IHardware h, int depth)
        {
            string ind = new(' ', depth * 2);
            sb.AppendLine($"{ind}[{h.HardwareType}] {h.Name}  ({h.Identifier})");
            foreach (var s in h.Sensors.OrderBy(s => s.SensorType).ThenBy(s => s.Index))
            {
                string ctrl = s.Control != null ? $"  mode={s.Control.ControlMode}" : "";
                sb.AppendLine($"{ind}  {s.SensorType,-12} #{s.Index,-2} {s.Name,-32} = {s.Value?.ToString("0.###") ?? "null"}  (min {s.Min?.ToString("0.###")}, max {s.Max?.ToString("0.###")}){ctrl}  {s.Identifier}");
            }
            foreach (var sub in h.SubHardware) Write(sub, depth + 1);
        }
        foreach (var h in svc._pc.Hardware) Write(h, 0);

        try
        {
            // LibreHardwareMonitorin oma raportti sisältää mm. SuperIO-piirin tunnistuksen
            sb.AppendLine().AppendLine("===== LibreHardwareMonitor report =====");
            sb.AppendLine(svc._pc.GetReport());
        }
        catch (Exception ex) { sb.AppendLine("Report failed: " + ex.Message); }

        File.WriteAllText(path, sb.ToString());
    }
}

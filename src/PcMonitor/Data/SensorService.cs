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
}

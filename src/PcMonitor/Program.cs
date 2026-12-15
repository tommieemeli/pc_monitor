using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;
using PcMonitor.UI;

namespace PcMonitor;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        // --snapshot <tiedosto.png>: ottaa yhden kuvan ikkunasta ja sulkeutuu (testausta varten)
        string? snapshot = null;
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "--snapshot") snapshot = args[i + 1];

        bool admin = IsAdministrator();

        // --dump <tiedosto.txt>: kirjoittaa kaikki laitteet ja anturit tekstitiedostoon (vianetsintä)
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "--dump")
            {
                Data.SensorService.Dump(args[i + 1], admin);
                return;
            }

        // Useimmat anturit (CPU-lämmöt, emolevyn tuulettimet ja jännitteet) vaativat
        // järjestelmänvalvojan oikeudet. Pyydetään korotus; jos käyttäjä kieltäytyy,
        // jatketaan rajoitetussa tilassa.
        if (!admin && snapshot == null && !args.Contains("--no-elevate"))
        {
            try
            {
                Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--no-elevate")
                {
                    UseShellExecute = true,
                    Verb = "runas",
                });
                return;
            }
            catch (Win32Exception)
            {
                // UAC-kehote peruttiin
            }
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm(admin, snapshot));
    }

    static bool IsAdministrator()
    {
        using var id = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
    }
}

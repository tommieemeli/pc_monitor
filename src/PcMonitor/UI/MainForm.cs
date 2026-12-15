using System.Diagnostics;
using PcMonitor.Data;

namespace PcMonitor.UI;

public sealed class MainForm : Form
{
    const int IntervalMs = 1000;

    readonly SensorService _sensors;
    readonly Labels _labels = Labels.Load();
    readonly string? _snapshotPath;
    readonly Panel _host;
    readonly Dictionary<string, Card> _cards = new();
    List<string> _order = new();
    bool _closing;

    public MainForm(bool isAdmin, string? snapshotPath)
    {
        _snapshotPath = snapshotPath;
        Text = "PC Monitor";
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        Font = Theme.Body;
        ClientSize = new Size(1320, 860);
        MinimumSize = new Size(480, 400);
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;

        // ── Yläpalkki ──
        var header = new Panel { Dock = DockStyle.Top, Height = 48, BackColor = Theme.Bg, Padding = new Padding(16, 0, 16, 0) };
        var title = new Label
        {
            Text = "PC Monitor",
            Font = Theme.AppTitle,
            ForeColor = Theme.Text,
            AutoSize = true,
            Location = new Point(16, 12),
        };
        header.Controls.Add(title);

        // ── Varoitukset (vain jos jotain puuttuu) ──
        var warnings = new List<Control>();
        if (!isAdmin)
            warnings.Add(Warning("Ei järjestelmänvalvojan oikeuksia – CPU-lämmöt, tuulettimet ja jännitteet voivat puuttua. Käynnistä sovellus uudelleen ja hyväksy UAC-kehote.", null));
        if (!SensorService.PawnIoInstalled)
            warnings.Add(Warning("PawnIO-ajuri puuttuu – sitä tarvitaan CPU-lämpöihin sekä emolevyn tuulettimiin ja jännitteisiin. Asenna: https://pawnio.eu  (tai: winget install namazso.PawnIO) ja käynnistä sovellus uudelleen.",
                "https://pawnio.eu"));

        _host = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Bg };
        _host.Resize += (_, _) => LayoutCards();

        Controls.Add(_host);
        foreach (var w in warnings) Controls.Add(w);
        Controls.Add(header);

        _sensors = new SensorService();
    }

    Control Warning(string text, string? url)
    {
        var link = new LinkLabel
        {
            Text = "⚠  " + text,
            Dock = DockStyle.Top,
            Height = 30,
            Padding = new Padding(16, 0, 16, 0),
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = Color.FromArgb(58, 44, 18),
            ForeColor = Theme.Warn,
            LinkColor = Theme.Accent,
            ActiveLinkColor = Theme.Accent,
            LinkBehavior = LinkBehavior.HoverUnderline,
            AutoEllipsis = true,
        };
        if (url != null)
        {
            int i = link.Text.IndexOf(url, StringComparison.Ordinal);
            link.LinkArea = new LinkArea(i, url.Length);
            link.LinkClicked += (_, _) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        else link.LinkArea = new LinkArea(0, 0);
        return link;
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        while (!_closing)
        {
            // Pienennettynä ei lueta antureita lainkaan → ei turhaa kuormaa
            if (WindowState != FormWindowState.Minimized)
            {
                string title = "PC Monitor";
                try
                {
                    var models = await Task.Run(() =>
                    {
                        _sensors.Update();
                        return Dashboard.Build(_sensors, _labels);
                    });
                    if (_closing) break;
                    Apply(models);
                }
                catch (Exception ex)
                {
                    // Virhe näytetään vain ikkunan otsikossa
                    title = "PC Monitor – virhe: " + ex.Message;
                }
                if (Text != title) Text = title;

                if (_snapshotPath != null)
                {
                    await Task.Delay(300);
                    TakeSnapshot(_snapshotPath);
                    Close();
                    return;
                }
            }
            await Task.Delay(IntervalMs);
        }
    }

    void Apply(List<CardModel> models)
    {
        var keys = models.Select(m => m.Key).ToList();
        bool changed = !keys.SequenceEqual(_order);

        foreach (var m in models)
        {
            if (!_cards.TryGetValue(m.Key, out var card))
            {
                card = new Card();
                card.RenameRequested += Rename;
                _cards[m.Key] = card;
                _host.Controls.Add(card);
                changed = true;
            }
            int before = card.PreferredHeightPx();
            card.SetModel(m);
            if (card.PreferredHeightPx() != before) changed = true;
        }
        foreach (var gone in _cards.Keys.Except(keys).ToList())
        {
            _host.Controls.Remove(_cards[gone]);
            _cards[gone].Dispose();
            _cards.Remove(gone);
            changed = true;
        }
        _order = keys;
        if (changed) LayoutCards();
    }

    /// <summary>Kortit sarakkeisiin "muuraus"-tyyliin: aina lyhimpään sarakkeeseen.</summary>
    void LayoutCards()
    {
        if (_order.Count == 0) return;
        float k = DeviceDpi / 96f;
        int gap = (int)(14 * k);
        // Varataan aina tila pystyvierityspalkille, ettei vaakapalkki ilmesty sen tullessa näkyviin
        int width = _host.Width - SystemInformation.VerticalScrollBarWidth;
        int cols = Math.Clamp((width - gap) / (int)(390 * k + gap), 1, 4);
        int colW = (width - gap * (cols + 1)) / cols;
        var heights = Enumerable.Repeat(gap, cols).ToArray();
        var scroll = _host.AutoScrollPosition;

        _host.SuspendLayout();
        foreach (var key in _order)
        {
            var card = _cards[key];
            int c = Array.IndexOf(heights, heights.Min());
            var bounds = new Rectangle(gap + c * (colW + gap) + scroll.X, heights[c] + scroll.Y, colW, card.PreferredHeightPx());
            if (card.Bounds != bounds) card.Bounds = bounds;
            heights[c] += bounds.Height + gap;
        }
        _host.AutoScrollMinSize = new Size(0, heights.Max());
        _host.ResumeLayout();
    }

    void Rename(string key, string current)
    {
        using var dlg = new RenameDialog(current);
        if (dlg.ShowDialog(this) == DialogResult.OK)
            _labels.Set(key, dlg.Value);
    }

    void TakeSnapshot(string path)
    {
        using var bmp = new Bitmap(Width, Height);
        DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
        bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _closing = true;
        base.OnFormClosing(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _sensors.Dispose();
        base.OnFormClosed(e);
    }
}

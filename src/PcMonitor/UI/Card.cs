using System.Drawing.Drawing2D;
using PcMonitor.Data;

namespace PcMonitor.UI;

/// <summary>
/// Itse piirretty kortti. Ei lapsikontrolleja → kevyt ja välkkymätön päivitys.
/// </summary>
public sealed class Card : Control
{
    const TextFormatFlags Base = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter;

    CardModel _model = new() { Key = "", Title = "" };
    readonly List<(Rectangle Rect, string Key, string Label)> _hits = new();

    /// <summary>Käyttäjä tuplaklikkasi nimettävää riviä: (anturin tunniste, nykyinen nimi).</summary>
    public event Action<string, string>? RenameRequested;

    public Card()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Bg;
    }

    public void SetModel(CardModel model)
    {
        _model = model;
        Invalidate();
    }

    float K => DeviceDpi / 96f;
    int Px(float v) => (int)MathF.Round(v * K);

    // Pystymitat (loogisina pikseleinä 96 DPI:llä)
    const int PadTop = 14, TitleH = 22, SubtitleH = 18, HeroGap = 10, HeroH = 70, HeaderH = 26, ItemH = 22, NoteH = 20, PadBottom = 12;

    public int PreferredHeightPx()
    {
        int h = PadTop + TitleH + (_model.Subtitle.Length > 0 ? SubtitleH : 0) + HeroGap;
        if (_model.Heroes.Count > 0) h += HeroH;
        foreach (var r in _model.Rows)
            h += r.Kind switch { RowKind.Header => HeaderH, RowKind.Note => NoteH, _ => ItemH };
        return Px(h + PadBottom);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        _hits.Clear();

        // Tausta
        var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = Rounded(bounds, Px(10)))
        using (var fill = new SolidBrush(Theme.Card))
        using (var pen = new Pen(Theme.Border))
        {
            g.FillPath(fill, path);
            g.DrawPath(pen, path);
        }

        int pad = Px(16);
        int x0 = pad, x1 = Width - pad, w = x1 - x0;
        int y = Px(PadTop);

        TextRenderer.DrawText(g, _model.Title, Theme.Title, new Rectangle(x0, y, w, Px(TitleH)), Theme.Text, Base);
        y += Px(TitleH);
        if (_model.Subtitle.Length > 0)
        {
            TextRenderer.DrawText(g, _model.Subtitle, Theme.Small, new Rectangle(x0, y, w, Px(SubtitleH)), Theme.Muted, Base);
            y += Px(SubtitleH);
        }
        y += Px(HeroGap);

        // Isot luvut
        if (_model.Heroes.Count > 0)
        {
            int n = _model.Heroes.Count;
            int colW = w / n;
            for (int i = 0; i < n; i++)
            {
                var h = _model.Heroes[i];
                int hx = x0 + i * colW;
                int cw = colW - Px(12);
                // Kapeassa sarakkeessa pienennetään fonttia katkaisun sijaan
                var font = TextRenderer.MeasureText(g, h.Value, Theme.Hero, Size.Empty, TextFormatFlags.NoPadding).Width <= cw
                    ? Theme.Hero : Theme.HeroSmall;
                TextRenderer.DrawText(g, h.Value, font, new Rectangle(hx, y, cw, Px(32)), h.Color, Base);
                TextRenderer.DrawText(g, h.Label, Theme.Small, new Rectangle(hx, y + Px(33), cw, Px(16)), Theme.Muted, Base);
                if (h.Fraction is float f)
                    Bar(g, new Rectangle(hx, y + Px(54), cw, Px(4)), f, h.Color);
            }
            y += Px(HeroH);
        }

        // Sarakkeiden leveydet mitataan sisällöstä, jotta arvot asettuvat siististi
        int valueW = 0, extraW = 0;
        foreach (var r in _model.Rows)
        {
            if (r.Kind != RowKind.Item) continue;
            valueW = Math.Max(valueW, TextRenderer.MeasureText(g, r.Value, Theme.Body, Size.Empty, TextFormatFlags.NoPadding).Width);
            if (r.Extra.Length > 0)
                extraW = Math.Max(extraW, TextRenderer.MeasureText(g, r.Extra, Theme.Small, Size.Empty, TextFormatFlags.NoPadding).Width);
        }
        valueW += Px(4);
        if (extraW > 0) extraW += Px(4);
        bool anyBar = _model.Rows.Any(r => r.Bar.HasValue);

        foreach (var r in _model.Rows)
        {
            switch (r.Kind)
            {
                case RowKind.Header:
                {
                    int hy = y + Px(8);
                    string text = r.Label.ToUpperInvariant();
                    var size = TextRenderer.MeasureText(g, text, Theme.Section, Size.Empty, TextFormatFlags.NoPadding);
                    TextRenderer.DrawText(g, text, Theme.Section, new Point(x0, hy + Px(2)), Theme.Muted, TextFormatFlags.NoPadding);
                    using var pen = new Pen(Theme.Border);
                    int ly = hy + Px(2) + size.Height / 2;
                    g.DrawLine(pen, x0 + size.Width + Px(8), ly, x1, ly);
                    y += Px(HeaderH);
                    break;
                }
                case RowKind.Note:
                    TextRenderer.DrawText(g, r.Label, Theme.Small, new Rectangle(x0, y, w, Px(NoteH)), Theme.Muted, Base);
                    y += Px(NoteH);
                    break;
                default:
                {
                    int rh = Px(ItemH);
                    int right = x1;
                    if (extraW > 0)
                    {
                        TextRenderer.DrawText(g, r.Extra, Theme.Small, new Rectangle(right - extraW, y, extraW, rh), Theme.Muted, Base | TextFormatFlags.Right);
                        right -= extraW + Px(10);
                    }
                    TextRenderer.DrawText(g, r.Value, Theme.Body, new Rectangle(right - valueW, y, valueW, rh), r.ValueColor ?? Theme.Text, Base | TextFormatFlags.Right);
                    right -= valueW + Px(10);

                    if (anyBar)
                    {
                        int bw = Math.Min(Px(80), (right - x0) / 3);
                        if (r.Bar is float f)
                            Bar(g, new Rectangle(right - bw, y + rh / 2 - Px(2), bw, Px(4)), f, r.BarColor ?? r.ValueColor ?? Theme.Accent);
                        right -= bw + Px(10);
                    }

                    var labelRect = new Rectangle(x0, y, Math.Max(0, right - x0), rh);
                    TextRenderer.DrawText(g, r.Label, Theme.Body, labelRect, Theme.TextDim, Base);
                    if (r.Key != null) _hits.Add((labelRect, r.Key, r.Label));
                    y += rh;
                    break;
                }
            }
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Cursor = _hits.Any(h => h.Rect.Contains(e.Location)) ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        foreach (var h in _hits)
            if (h.Rect.Contains(e.Location))
            {
                RenameRequested?.Invoke(h.Key, h.Label);
                return;
            }
    }

    static void Bar(Graphics g, Rectangle r, float fraction, Color color)
    {
        fraction = Math.Clamp(float.IsNaN(fraction) ? 0 : fraction, 0, 1);
        var old = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.None;
        using (var track = new SolidBrush(Theme.Track)) g.FillRectangle(track, r);
        int fw = (int)(r.Width * fraction);
        if (fw > 0)
            using (var fill = new SolidBrush(color)) g.FillRectangle(fill, r.X, r.Y, fw, r.Height);
        g.SmoothingMode = old;
    }

    static GraphicsPath Rounded(Rectangle r, int radius)
    {
        int d = radius * 2;
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}

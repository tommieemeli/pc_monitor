namespace PcMonitor.UI;

/// <summary>Pieni dialogi anturin nimeämiseen. Tyhjä nimi palauttaa oletuksen.</summary>
public sealed class RenameDialog : Form
{
    readonly TextBox _box;

    public string Value => _box.Text;

    public RenameDialog(string current)
    {
        Text = "Nimeä anturi";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = MaximizeBox = ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Theme.Card;
        ForeColor = Theme.Text;
        Font = Theme.Body;
        ClientSize = new Size(340, 120);

        var hint = new Label
        {
            Text = "Uusi nimi (jätä tyhjäksi palauttaaksesi oletuksen):",
            ForeColor = Theme.Muted,
            Location = new Point(14, 14),
            AutoSize = true,
        };
        _box = new TextBox
        {
            Text = current,
            Location = new Point(14, 40),
            Width = 312,
            BackColor = Theme.Bg,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.FixedSingle,
        };
        var ok = new Button { Text = "Tallenna", DialogResult = DialogResult.OK, Location = new Point(156, 80), Width = 82, FlatStyle = FlatStyle.Flat };
        var cancel = new Button { Text = "Peruuta", DialogResult = DialogResult.Cancel, Location = new Point(244, 80), Width = 82, FlatStyle = FlatStyle.Flat };
        AcceptButton = ok;
        CancelButton = cancel;
        Controls.AddRange([hint, _box, ok, cancel]);
    }
}

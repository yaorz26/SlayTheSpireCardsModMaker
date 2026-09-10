namespace CardImageModMaker;

internal sealed class PromptDialog : Form
{
    private readonly TextBox _textBox = new();

    private PromptDialog(string title, string label, string defaultValue)
    {
        Text = title;
        ClientSize = new Size(480, 210);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Color.White;

        var labelControl = new Label
        {
            Text = label,
            Left = 20,
            Top = 18,
            Width = 420,
            Height = 44,
            BackColor = Color.White,
        };

        _textBox.Left = 20;
        _textBox.Top = 72;
        _textBox.Width = 420;
        _textBox.Height = 28;
        _textBox.Text = defaultValue;

        var okButton = new Button
        {
            Text = "确定",
            Left = 270,
            Top = 134,
            Width = 80,
            Height = 34,
            DialogResult = DialogResult.OK,
            FlatStyle = FlatStyle.Flat,
        };

        var cancelButton = new Button
        {
            Text = "取消",
            Left = 360,
            Top = 134,
            Width = 80,
            Height = 34,
            DialogResult = DialogResult.Cancel,
            FlatStyle = FlatStyle.Flat,
        };

        Controls.Add(labelControl);
        Controls.Add(_textBox);
        Controls.Add(okButton);
        Controls.Add(cancelButton);

        AcceptButton = okButton;
        CancelButton = cancelButton;
    }

    internal static string? Show(Form owner, string title, string label, string defaultValue = "")
    {
        using var dialog = new PromptDialog(title, label, defaultValue);
        return dialog.ShowDialog(owner) == DialogResult.OK
            ? dialog._textBox.Text.Trim()
            : null;
    }
}

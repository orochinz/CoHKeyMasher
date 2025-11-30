using System;
using System.Text;
using System.Windows.Forms;

namespace CoHKeyMasher
{
    public class HotkeyCaptureForm : Form
    {
        public uint Modifiers { get; private set; }
        public Keys Key { get; private set; }

        private Label lblInfo;
        private Label lblResult;
        private Button btnOk;
        private Button btnCancel;

        public HotkeyCaptureForm()
        {
            this.Text = "Set Hotkey";
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.StartPosition = FormStartPosition.CenterParent;
            this.Width = 400;
            this.Height = 150;
            this.KeyPreview = true;

            lblInfo = new Label() { Left = 12, Top = 10, Width = 360, Height = 30, Text = "Press the modifier+key combination you want to use (e.g. Ctrl+Alt+/)." };
            this.Controls.Add(lblInfo);

            lblResult = new Label() { Left = 12, Top = 40, Width = 360, Height = 30, Text = "[Waiting for input]", BorderStyle = BorderStyle.FixedSingle, TextAlign = System.Drawing.ContentAlignment.MiddleCenter };
            this.Controls.Add(lblResult);

            btnOk = new Button() { Text = "OK", Left = 200, Width = 80, Top = 80, DialogResult = DialogResult.OK };
            btnOk.Click += (s, e) => { this.DialogResult = DialogResult.OK; this.Close(); };
            this.Controls.Add(btnOk);

            btnCancel = new Button() { Text = "Cancel", Left = 290, Width = 80, Top = 80, DialogResult = DialogResult.Cancel };
            btnCancel.Click += (s, e) => { this.DialogResult = DialogResult.Cancel; this.Close(); };
            this.Controls.Add(btnCancel);

            this.KeyDown += HotkeyCaptureForm_KeyDown;
            this.KeyUp += (s, e) => { /* swallow */ };
        }

        private void HotkeyCaptureForm_KeyDown(object sender, KeyEventArgs e)
        {
            // Ignore modifier-only presses
            if (e.KeyCode == Keys.ShiftKey || e.KeyCode == Keys.ControlKey || e.KeyCode == Keys.Menu)
            {
                UpdateDisplay(0, Keys.None);
                return;
            }

            uint mods = 0;
            if ((Control.ModifierKeys & Keys.Control) == Keys.Control) mods |= 0x0002; // MOD_CONTROL
            if ((Control.ModifierKeys & Keys.Alt) == Keys.Alt) mods |= 0x0001; // MOD_ALT
            if ((Control.ModifierKeys & Keys.Shift) == Keys.Shift) mods |= 0x0004; // MOD_SHIFT

            Keys keyPressed = e.KeyCode;

            this.Modifiers = mods;
            this.Key = keyPressed;

            UpdateDisplay(mods, keyPressed);

            // Accept immediately
            e.Handled = true;
            this.DialogResult = DialogResult.OK;
            this.Close();
        }

        private void UpdateDisplay(uint mods, Keys key)
        {
            var parts = new System.Collections.Generic.List<string>();
            if ((mods & 0x0002) != 0) parts.Add("Ctrl");
            if ((mods & 0x0001) != 0) parts.Add("Alt");
            if ((mods & 0x0004) != 0) parts.Add("Shift");
            if (key != Keys.None) parts.Add(key.ToString());
            lblResult.Text = string.Join("+", parts);
        }
    }
}

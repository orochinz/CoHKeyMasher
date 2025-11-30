using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.IO;

namespace CoHKeyMasher
{
    public partial class Form1 : Form
    {
        // --- Win32 APIs for window detection and key input ---
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        [DllImport("user32.dll")] private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern void keybd_event(byte bVk, byte bScan, int dwFlags, int dwExtraInfo);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern uint MapVirtualKey(uint uCode, uint uMapType);
        [DllImport("user32.dll", CharSet = CharSet.Auto)] private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        // persisted hotkeys keyed by window title
        private Dictionary<string, Tuple<uint, Keys>> savedHotkeys = new Dictionary<string, Tuple<uint, Keys>>();
        private string HotkeyStoreFile => Path.Combine(Application.UserAppDataPath ?? AppDomain.CurrentDomain.BaseDirectory, "hotkeys.txt");

        private const int KEYEVENTF_KEYDOWN = 0x0000;
        private const int KEYEVENTF_KEYUP = 0x0002;
        private const int WM_HOTKEY = 0x0312;
        private const uint WM_KEYDOWN = 0x0100;
        private const uint WM_KEYUP = 0x0101;

        private const uint MOD_ALT = 0x0001;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_SHIFT = 0x0004;
        private const uint MOD_WIN = 0x0008;
        private const uint MOD_NOREPEAT = 0x4000;

        // --- Masher Class ---
        private class Masher
        {
            public IntPtr Hwnd;
            public bool Active = false;
            public int KeyIndex = 0;
            public Keys HotkeyKey = Keys.Divide;
            public uint HotkeyModifiers = 0;
            public int HotkeyId = 0;
            public System.Threading.Timer Timer;
            public Label Label;
            public Button ToggleButton;
            public TextBox HotkeyBox;
        }

        private List<Masher> mashers = new List<Masher>();
        private Dictionary<int, Masher> hotkeyMap = new Dictionary<int, Masher>();
        private int nextHotkeyId = 1;

        private Keys[] mashKeys = { Keys.D1, Keys.D2, Keys.D3, Keys.D4, Keys.D5, Keys.D6, Keys.D7, Keys.D8, Keys.D9, Keys.D0 };

        public Form1()
        {
            InitializeComponent();
            InitializeGui();
            LoadSavedHotkeys();
            DetectCoHWindows();
        }

        private void InitializeGui()
        {
            this.Text = "CoH Key Masher";
            this.Width = 640; // narrow layout
            this.Height = 360;
            this.FormClosing += Form1_FormClosing;

            Label instr = new Label()
            {
                Text = "Click Set and press the modifier+key combination to assign a hotkey (e.g. Ctrl+Alt+/).",
                Top = 8,
                Left = 8,
                Width = 600,
                AutoSize = false
            };
            this.Controls.Add(instr);

            Button refreshBtn = new Button() { Text = "Refresh Windows", Top = 32, Left = 8, Width = 140 };
            refreshBtn.Click += (s, e) => DetectCoHWindows();
            this.Controls.Add(refreshBtn);

            Button exitBtn = new Button() { Text = "Exit", Top = 32, Left = 156, Width = 80 };
            exitBtn.Click += (s, e) => Application.Exit();
            this.Controls.Add(exitBtn);

            Label info = new Label()
            {
                Text = "This uses your hotbar 1 by default; it cycles 1-0. Vibe-coded by Oro. BETA.",
                Left = 8,
                Width = this.ClientSize.Width - 16,
                Height = 40,
                Top = this.ClientSize.Height - 50,
                AutoSize = false,
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left
            };
            this.Controls.Add(info);
        }

        private void DetectCoHWindows()
        {
            // Persist current mashers' hotkeys by window title before clearing
            foreach (var msave in mashers)
            {
                try
                {
                    string title = GetWindowTitle(msave.Hwnd);
                    if (string.IsNullOrEmpty(title)) title = msave.Hwnd.ToString();
                    savedHotkeys[title] = Tuple.Create(msave.HotkeyModifiers, msave.HotkeyKey);
                }
                catch { }
            }

            // Remove previous dynamic controls and unregister hotkeys
            foreach (var m in mashers)
            {
                m.Timer?.Dispose();
                if (m.Label != null) this.Controls.Remove(m.Label);
                if (m.ToggleButton != null) this.Controls.Remove(m.ToggleButton);
                if (m.HotkeyBox != null) this.Controls.Remove(m.HotkeyBox);
                if (m.HotkeyId != 0)
                {
                    try { UnregisterHotKey(this.Handle, m.HotkeyId); } catch { }
                }
            }

            // Remove any leftover Set buttons
            var leftoverSets = this.Controls.OfType<Button>().Where(b => b.Text == "Set").ToList();
            foreach (var b in leftoverSets) this.Controls.Remove(b);

            // Clear maps
            foreach (var kv in hotkeyMap.ToList())
            {
                try { UnregisterHotKey(this.Handle, kv.Key); } catch { }
            }
            hotkeyMap.Clear();
            mashers.Clear();

            IntPtr[] hwnds = EnumAllWindows().Where(h => GetWindowClass(h) == "CrypticWindow").ToArray();

            int top = 72;
            for (int i = 0; i < hwnds.Length; i++)
            {
                IntPtr hwnd = hwnds[i];
                Masher m = new Masher() { Hwnd = hwnd };

                string title = GetWindowTitle(hwnd);
                if (string.IsNullOrEmpty(title)) title = hwnd.ToString();

                // restore saved hotkey if present for this window title
                if (savedHotkeys.TryGetValue(title, out var saved))
                {
                    m.HotkeyModifiers = saved.Item1;
                    m.HotkeyKey = saved.Item2;
                }
                else
                {
                    if (i == 0) { m.HotkeyKey = Keys.Divide; m.HotkeyModifiers = 0; }
                    else if (i == 1) { m.HotkeyKey = Keys.Multiply; m.HotkeyModifiers = 0; }
                    else { m.HotkeyKey = Keys.Divide; m.HotkeyModifiers = 0; }
                }

                var lbl = new Label() { Text = title, Top = top, Left = 8, Width = 360, AutoEllipsis = true };
                this.Controls.Add(lbl);

                var btn = new Button() { Text = "Toggle", Top = top, Left = 376, Width = 64 };
                btn.Click += (s, e) => ToggleMasher(m);
                this.Controls.Add(btn);

                var hotbox = new TextBox() { Top = top, Left = 448, Width = 96, ReadOnly = true, TextAlign = HorizontalAlignment.Center };
                hotbox.Text = FormatHotkey(m.HotkeyModifiers, m.HotkeyKey);
                this.Controls.Add(hotbox);

                var setBtn = new Button() { Text = "Set", Top = top, Left = 552, Width = 48 };
                setBtn.Click += (s, e) =>
                {
                    using (var dlg = new HotkeyCaptureForm())
                    {
                        if (dlg.ShowDialog(this) == DialogResult.OK)
                        {
                            if (m.HotkeyId != 0)
                            {
                                try { UnregisterHotKey(this.Handle, m.HotkeyId); } catch { }
                                hotkeyMap.Remove(m.HotkeyId);
                                m.HotkeyId = 0;
                            }

                            m.HotkeyModifiers = dlg.Modifiers;
                            m.HotkeyKey = dlg.Key;
                            hotbox.Text = FormatHotkey(m.HotkeyModifiers, m.HotkeyKey);

                            int id = nextHotkeyId++;
                            if (RegisterHotKey(this.Handle, id, m.HotkeyModifiers, (uint)m.HotkeyKey))
                            {
                                m.HotkeyId = id;
                                hotkeyMap[id] = m;
                                savedHotkeys[title] = Tuple.Create(m.HotkeyModifiers, m.HotkeyKey);
                                SaveSavedHotkeys();
                            }
                            else
                            {
                                MessageBox.Show("Failed to register hotkey " + hotbox.Text + ". It may already be in use.");
                            }
                        }
                    }
                };
                this.Controls.Add(setBtn);

                // register hotkey (restored or default)
                int hid = nextHotkeyId++;
                if (RegisterHotKey(this.Handle, hid, m.HotkeyModifiers, (uint)m.HotkeyKey))
                {
                    m.HotkeyId = hid;
                    hotkeyMap[hid] = m;
                    hotbox.Text = FormatHotkey(m.HotkeyModifiers, m.HotkeyKey);
                }
                else
                {
                    m.HotkeyId = 0;
                    hotbox.Text = FormatHotkey(m.HotkeyModifiers, m.HotkeyKey) + "?";
                }

                m.Label = lbl;
                m.ToggleButton = btn;
                m.HotkeyBox = hotbox;
                m.HotkeyBox.Tag = title;
                mashers.Add(m);

                top += 28; // tighter packing
            }

            if (hwnds.Length == 0)
            {
                MessageBox.Show("No City of Heroes windows detected.");
            }
        }

        private void ToggleMasher(Masher m)
        {
            // Ensure toggle runs on UI thread
            if (this.InvokeRequired)
            {
                this.BeginInvoke(new Action(() => ToggleMasher(m)));
                return;
            }

            m.Active = !m.Active;
            if (m.Active)
            {
                m.KeyIndex = 0;
                m.Timer = new System.Threading.Timer((o) => MashKeys(m), null, 0, 200);
                if (m.ToggleButton != null) m.ToggleButton.Text = "Stop Masher";
                TrayTip("Mashing ON", "Mashing enabled for window " + m.Hwnd, 1);
            }
            else
            {
                m.Timer?.Dispose();
                if (m.ToggleButton != null) m.ToggleButton.Text = "Toggle Masher";
                TrayTip("Mashing OFF", "Mashing disabled for window " + m.Hwnd, 1);
            }
        }

        private void MashKeys(Masher m)
        {
            try
            {
                if (!m.Active) return;
                // Don't send if modifiers held down
                if ((Control.ModifierKeys & (Keys.Control | Keys.Alt | Keys.Shift)) != Keys.None) return;

                Keys key = mashKeys[m.KeyIndex];
                // Ensure target is still valid and visible
                if (!IsWindowVisible(m.Hwnd))
                {
                    // stop masher for closed window
                    m.Active = false;
                    m.Timer?.Dispose();
                    try
                    {
                        this.BeginInvoke(new Action(() => { if (m.ToggleButton != null) m.ToggleButton.Text = "Toggle Masher"; }));
                    }
                    catch { }
                    return;
                }

                // Send to background window via PostMessage so we don't need to steal focus
                PostKeyToWindow(m.Hwnd, key);

                m.KeyIndex = (m.KeyIndex + 1) % mashKeys.Length;
            }
            catch (Exception ex)
            {
                // Disable masher and notify user on UI thread
                m.Active = false;
                m.Timer?.Dispose();
                try
                {
                    this.BeginInvoke(new Action(() => {
                        try { if (m.ToggleButton != null) m.ToggleButton.Text = "Toggle Masher"; } catch { }
                        MessageBox.Show("Masher encountered an error:\n" + ex.ToString(), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }));
                }
                catch { }
            }
        }

        private void PostKeyToWindow(IntPtr hwnd, Keys key)
        {
            try
            {
                uint vk = (uint)key;

                // Use minimal lParam (0) to avoid arithmetic/overflow issues when constructing synthetic lParam values.
                // Some target windows accept VK in wParam and ignore lParam; this avoids errors from arithmetic on 64-bit.
                IntPtr wParam = new IntPtr(unchecked((int)vk));
                IntPtr lParam = IntPtr.Zero;

                PostMessage(hwnd, WM_KEYDOWN, wParam, lParam);

                ThreadPool.QueueUserWorkItem(_ =>
                {
                    Thread.Sleep(20);
                    PostMessage(hwnd, WM_KEYUP, wParam, lParam);
                });
            }
            catch (Exception ex)
            {
                // Rethrow so caller can handle and report — don't crash the process here.
                throw new InvalidOperationException("Failed to post key to window", ex);
            }
        }

        private void SendKey(Keys key)
        {
            // kept for backward compatibility but not used
            keybd_event((byte)key, 0, KEYEVENTF_KEYDOWN, 0);
            Thread.Sleep(50);
            keybd_event((byte)key, 0, KEYEVENTF_KEYUP, 0);
        }

        private string FormatHotkey(uint mods, Keys key)
        {
            List<string> parts = new List<string>();
            if ((mods & MOD_CONTROL) != 0) parts.Add("Ctrl");
            if ((mods & MOD_ALT) != 0) parts.Add("Alt");
            if ((mods & MOD_SHIFT) != 0) parts.Add("Shift");
            // Map some OEM keys to readable names
            string keyName = key.ToString();
            parts.Add(keyName);
            return string.Join("+", parts);
        }

        private void TrayTip(string title, string msg, int time)
        {
            NotifyIcon ni = new NotifyIcon();
            ni.Visible = true;
            ni.Icon = SystemIcons.Information;
            ni.BalloonTipTitle = title;
            ni.BalloonTipText = msg;
            ni.ShowBalloonTip(time * 1000);
            // Hide after showing
            System.Threading.Timer t = new System.Threading.Timer((s) => { ni.Visible = false; ni.Dispose(); }, null, time * 1000, Timeout.Infinite);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                if (hotkeyMap.TryGetValue(id, out Masher masher))
                {
                    // Toggle masher on UI thread
                    this.BeginInvoke(new Action(() => ToggleMasher(masher)));
                }
            }
            base.WndProc(ref m);
        }

        private IEnumerable<IntPtr> EnumAllWindows()
        {
            List<IntPtr> handles = new List<IntPtr>();
            EnumWindows((hWnd, lParam) =>
            {
                if (IsWindowVisible(hWnd))
                    handles.Add(hWnd);
                return true;
            }, IntPtr.Zero);
            return handles;
        }

        private string GetWindowClass(IntPtr hWnd)
        {
            StringBuilder sb = new StringBuilder(256);
            GetClassName(hWnd, sb, sb.Capacity);
            return sb.ToString();
        }

        private string GetWindowTitle(IntPtr hWnd)
        {
            StringBuilder sb = new StringBuilder(256);
            try { GetWindowText(hWnd, sb, sb.Capacity); } catch { }
            return sb.ToString();
        }

        private void LoadSavedHotkeys()
        {
            try
            {
                string f = HotkeyStoreFile;
                if (!File.Exists(f)) return;
                foreach (var line in File.ReadAllLines(f))
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    var parts = line.Split('|');
                    if (parts.Length < 3) continue;
                    string title = parts[0];
                    if (!uint.TryParse(parts[1], out uint mods)) continue;
                    if (!int.TryParse(parts[2], out int keyInt)) continue;
                    savedHotkeys[title] = Tuple.Create(mods, (Keys)keyInt);
                }
            }
            catch { }
        }

        private void SaveSavedHotkeys()
        {
            try
            {
                string f = HotkeyStoreFile;
                var lines = new List<string>();
                foreach (var kv in savedHotkeys)
                {
                    lines.Add($"{kv.Key}|{kv.Value.Item1}|{(int)kv.Value.Item2}");
                }
                Directory.CreateDirectory(Path.GetDirectoryName(f));
                File.WriteAllLines(f, lines);
            }
            catch { }
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            // Intentionally left blank — designer hookup
        }

        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            // persist hotkeys
            foreach (var m in mashers)
            {
                try
                {
                    string title = GetWindowTitle(m.Hwnd);
                    if (string.IsNullOrEmpty(title)) title = m.Hwnd.ToString();
                    savedHotkeys[title] = Tuple.Create(m.HotkeyModifiers, m.HotkeyKey);
                }
                catch { }
            }
            SaveSavedHotkeys();

            // Unregister all hotkeys
            foreach (var kv in hotkeyMap.ToList())
            {
                UnregisterHotKey(this.Handle, kv.Key);
            }
            hotkeyMap.Clear();

            // Dispose timers
            foreach (var m in mashers)
            {
                m.Timer?.Dispose();
            }
        }
    }
}

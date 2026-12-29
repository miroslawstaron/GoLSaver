using System;
using System.Drawing;
using System.Windows.Forms;

namespace Verdant
{
    internal sealed class Preferences : Form
    {
        private static readonly Color TextColor = Color.FromArgb(230, 240, 235);
        private static readonly Color Muted = Color.FromArgb(162, 181, 174);
        private static readonly Color Accent = Color.FromArgb(111, 226, 161);
        private static readonly Color PanelColor = Color.FromArgb(32, 43, 40);
        private readonly Settings settings;
        private readonly Display preview;
        private readonly Font heading = new Font("Segoe UI Semibold", 16);
        private readonly Font normal = new Font("Segoe UI", 10);

        public Preferences(Settings options)
        {
            settings = options;
            SuspendLayout();
            AutoScaleMode = AutoScaleMode.None;
            Font = normal;
            Text = Application.ProductName + " Screen Saver";
            ClientSize = new Size(494, 593);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(15, 21, 20);
            ForeColor = TextColor;
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

            PictureBox logo = new PictureBox { Bounds = new Rectangle(22, 23, 38, 38) };
            logo.Paint += delegate(object sender, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                float unit = logo.Width / 3f;
                using (Brush brush = new SolidBrush(Accent))
                    foreach (int i in new int[] { 1, 5, 6, 7, 8 })
                        e.Graphics.FillEllipse(brush, (i % 3) * unit, (i / 3) * unit, 0.8f * unit, 0.8f * unit);
            };
            Controls.Add(logo);
            Label title = Caption(Application.ProductName, 72, 10, 244, 32);
            title.Font = heading;
            Caption("Conway’s Game of Life", 73, 42, 244, 23).ForeColor = Muted;
            Button test = MakeButton("Full screen", 352, 24, 120, false);
            test.Click += delegate { Saver.Run(settings, this); };

            Panel frame = new Panel { Bounds = new Rectangle(22, 80, 450, 176), Padding = new Padding(1),
                                      BackColor = Color.FromArgb(48, 69, 61) };
            preview = new Display(settings, Environment.TickCount, true);
            frame.Controls.Add(preview);
            Controls.Add(frame);

            Choices("Symbols", 276, new[] { "Glyphs", "Binary", "Dots" }, options.Style,
                delegate(int n) { settings.Style = n; });
            Choices("Starting size", 321, new[] { "Small", "Medium", "Large" }, options.Size,
                delegate(int n) { settings.Size = n; });
            Choices("Speed", 366, new[] { "Slow", "Gentle", "Quick" }, options.Speed,
                delegate(int n) { settings.Speed = n; });
            Choices("Brightness", 411, new[] { "Dim", "Soft", "Bright" }, options.Brightness,
                delegate(int n) { settings.Brightness = n; });

            Choices("Color", 456, new[] { "Green", "Sepia", "Ice blue" }, options.Palette,
                delegate(int n) { settings.Palette = n; });

            Caption("Zoom follows cells that grow past the screen edge.", 21, 498, 456, 24).ForeColor = Muted;
            Button cancel = MakeButton("Cancel", 270, 537, 96, false);
            Button save = MakeButton("Save", 376, 537, 96, true);
            cancel.DialogResult = DialogResult.Cancel;
            CancelButton = cancel;
            AcceptButton = save;
            save.Click += delegate
            {
                try
                {
                    settings.Save();
                    DialogResult = DialogResult.OK;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, "Could not save your settings",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };
            ResumeLayout(true);
        }

        protected override void OnLoad(EventArgs e)
        {
            // Fonts already use points. Scale each fixed logical rectangle
            // exactly once, including the panels that group the radio buttons.
            float scale;
            using (Graphics canvas = CreateGraphics()) scale = canvas.DpiX / 96f;
            if (scale != 1)
            {
                ClientSize = new Size((int)Math.Round(494 * scale), (int)Math.Round(593 * scale));
                ScaleLayout(this, scale);
                CenterToScreen();
            }
            base.OnLoad(e);
        }

        private static void ScaleLayout(Control parent, float factor)
        {
            parent.SuspendLayout();
            foreach (Control child in parent.Controls)
            {
                if (child.Dock != DockStyle.None) continue;
                Rectangle r = child.Bounds;
                child.Bounds = Rectangle.Round(new RectangleF(r.X * factor, r.Y * factor,
                    r.Width * factor, r.Height * factor));
                if (child.HasChildren) ScaleLayout(child, factor);
            }
            parent.ResumeLayout(true);
        }

        private Label Caption(string text, int x, int y, int width, int height)
        {
            Label label = new Label { Bounds = new Rectangle(x, y, width, height), Text = text,
                TextAlign = ContentAlignment.MiddleLeft, AutoSize = false };
            Controls.Add(label);
            label.SendToBack();
            return label;
        }

        private Button MakeButton(string text, int x, int y, int width, bool primary)
        {
            Button button = new Button { Bounds = new Rectangle(x, y, width, 34), Text = text,
                FlatStyle = FlatStyle.Flat, BackColor = primary ? Accent : PanelColor,
                ForeColor = primary ? BackColor : TextColor, Cursor = Cursors.Hand };
            button.FlatAppearance.BorderSize = 0;
            Controls.Add(button);
            return button;
        }

        private void Choices(string label, int top, string[] items, int selected, Action<int> set)
        {
            Caption(label, 21, top, 119, 34);
            Panel panel = new Panel { Bounds = new Rectangle(148, top, 324, 34), AccessibleName = label };
            Controls.Add(panel);
            for (int i = 0; i < items.Length; i++)
            {
                int index = i;
                RadioButton button = new RadioButton
                {
                    Appearance = Appearance.Button, Text = items[i], TextAlign = ContentAlignment.MiddleCenter,
                    Bounds = new Rectangle(i * 109, 0, 106, 34), FlatStyle = FlatStyle.Flat,
                    BackColor = PanelColor, ForeColor = TextColor, Cursor = Cursors.Hand
                };
                button.FlatAppearance.BorderSize = 0;
                button.FlatAppearance.CheckedBackColor = Color.FromArgb(32, 87, 62);
                button.FlatAppearance.MouseOverBackColor = Color.FromArgb(48, 72, 64);
                panel.Controls.Add(button);
                button.Checked = i == selected;
                button.CheckedChanged += delegate
                {
                    if (!button.Checked) return;
                    set(index);
                    preview.Apply(settings);
                };
            }
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                heading.Dispose();
                normal.Dispose();
            }
        }
    }
}

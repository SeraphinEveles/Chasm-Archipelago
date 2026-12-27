using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace ChasmAP
{
    // The window shown before the game starts.
    static class ConnectDialog
    {
        public enum Choice { Quit, Plain, Connected }

        public static Choice Ask(string dir, out ApClient client)
        {
            ApClient result = null;
            Choice choice = Choice.Quit;
            Exception crash = null;
            // Windows Forms wants its own kind of thread. The game keeps the main one.
            var t = new Thread(() =>
            {
                try
                {
                    Application.EnableVisualStyles();
                    using (var f = Build(dir, c => result = c, c => choice = c)) f.ShowDialog();
                }
                catch (Exception e) { crash = e; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (crash != null) throw new Exception("The connection window failed: " + crash.Message, crash);
            client = choice == Choice.Connected ? result : null;
            return choice;
        }

        public static string[] LoadLast(string file)
        {
            try { var l = File.ReadAllLines(file); return new[] { l.Length > 0 ? l[0] : "", l.Length > 1 ? l[1] : "" }; }
            catch { return new[] { "archipelago.gg:", "" }; }
        }

        public static Form Build(string dir, Action<ApClient> setClient, Action<Choice> setChoice)
        {
            string file = Path.Combine(dir, "ChasmAP-server.txt");
            var last = LoadLast(file);
            var f = new Form
            {
                Text = "Chasm AP", ClientSize = new Size(400, 262), FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false, MinimizeBox = false, StartPosition = FormStartPosition.CenterScreen, Font = new Font("Segoe UI", 9.75f),
            };
            Func<string, int, string, TextBox> row = (label, y, value) =>
            {
                f.Controls.Add(new Label { Text = label, Location = new Point(16, y + 3), Size = new Size(90, 22) });
                var b = new TextBox { Text = value, Location = new Point(110, y), Size = new Size(274, 25) };
                f.Controls.Add(b);
                return b;
            };
            var server = row("Server", 16, last[0]);
            var slot = row("Slot name", 50, last[1]);
            var pass = row("Password", 84, "");
            pass.UseSystemPasswordChar = true;
            var status = new Label { Location = new Point(16, 118), Size = new Size(368, 58), Text = "Connect first, then start a new game in an empty save slot, or load the save you made for this multiworld." };
            var go = new Button { Text = "Connect and play", Location = new Point(16, 180), Size = new Size(368, 32) };
            var plain = new Button { Text = "Play without Archipelago", Location = new Point(16, 218), Size = new Size(368, 30) };
            f.Controls.Add(status); f.Controls.Add(go); f.Controls.Add(plain);
            f.AcceptButton = go;

            plain.Click += (s, e) => { setChoice(Choice.Plain); f.Close(); };
            go.Click += (s, e) =>
            {
                if (slot.Text.Trim() == "" || server.Text.Trim().Trim(':') == "") { status.ForeColor = Color.Firebrick; status.Text = "Fill in the server and your slot name."; return; }
                go.Enabled = plain.Enabled = false;
                status.ForeColor = SystemColors.ControlText;
                status.Text = "Connecting...";
                var c = new ApClient(server.Text, slot.Text, pass.Text);
                c.Start();
                var timer = new System.Windows.Forms.Timer { Interval = 100 };
                int waited = 0;
                timer.Tick += (s2, e2) =>
                {
                    waited++;
                    bool done = c.FirstResult.WaitOne(0);
                    if (!done && waited < 300) return;
                    timer.Stop();
                    if (done && c.Error == null)
                    {
                        try { File.WriteAllLines(file, new[] { server.Text.Trim(), slot.Text.Trim() }); } catch { }
                        setClient(c); setChoice(Choice.Connected); f.Close();
                        return;
                    }
                    c.Stop();
                    status.ForeColor = Color.Firebrick;
                    status.Text = c.Error ?? "The server did not answer.";
                    go.Enabled = plain.Enabled = true;
                };
                timer.Start();
            };
            return f;
        }
    }
}

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Threading;
using System.Net.Sockets;
using System.Net;
using System.IO;

namespace ChatBox
{
    public partial class Form1 : Form
    {
        private SimpleServer server;
        private SimpleClient client;
        private readonly string nameFilePath;

        public Form1()
        {
            InitializeComponent();

            // prepare path for saving username
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ChatBox");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            nameFilePath = Path.Combine(dir, "username.txt");

            // initialize server and client
            server = new SimpleServer();
            server.ClientConnected += Server_ClientConnected;
            server.ClientDisconnected += Server_ClientDisconnected;
            server.MessageReceived += Server_MessageReceived;
            server.ClientInfoUpdated += Server_ClientInfoUpdated;

            client = new SimpleClient();
            client.MessageReceived += Client_MessageReceived;
            client.ConnectionStatusChanged += Client_ConnectionStatusChanged;
            client.ClientInfoReceived += Client_ClientInfoReceived;
            client.ClientLeftReceived += Client_ClientLeftReceived;

            // Load saved name; if first run (no file) force user to enter a name
            bool firstRun = !File.Exists(nameFilePath);
            try
            {
                if (!firstRun)
                {
                    textBoxName.Text = File.ReadAllText(nameFilePath).Trim();
                    if (string.IsNullOrEmpty(textBoxName.Text)) textBoxName.Text = "Kullanıcı";
                }
                else
                {
                    // ask until non-empty
                    string input = null;
                    while (string.IsNullOrWhiteSpace(input))
                    {
                        input = Prompt.ShowDialog("Lütfen kullanıcı adınızı girin:", "İsim Girin");
                        if (string.IsNullOrWhiteSpace(input))
                        {
                            MessageBox.Show("Geçerli bir isim girmeniz gerekmektedir.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }
                    }
                    textBoxName.Text = input.Trim();
                    try { File.WriteAllText(nameFilePath, textBoxName.Text); } catch { }
                }
            }
            catch
            {
                textBoxName.Text = "Kullanıcı";
            }

            client.Name = textBoxName.Text;

            // Ensure send controls disabled until client connected
            UpdateSendControls(false);
        }

        private void UpdateSendControls(bool enabled)
        {
            if (this.InvokeRequired)
            {
                this.Invoke((MethodInvoker)(() => UpdateSendControls(enabled)));
                return;
            }
            textBoxMessage.Enabled = enabled;
            buttonSend.Enabled = enabled;
        }

        // Designer button click for saving name
        private void BtnSaveName_Click(object sender, EventArgs e)
        {
            string name = textBoxName.Text.Trim();
            if (string.IsNullOrEmpty(name))
            {
                MessageBox.Show("Geçerli bir isim girin.");
                return;
            }
            try
            {
                File.WriteAllText(nameFilePath, name);
            }
            catch
            {
                MessageBox.Show("İsim kaydedilemedi.");
                return;
            }
            client.Name = name;
            MessageBox.Show("İsim kaydedildi.");
        }

        // Server event handlers
        private void Server_ClientConnected(object sender, string e)
        {
            if (this.InvokeRequired)
            {
                this.Invoke((MethodInvoker)(() => Server_ClientConnected(sender, e)));
                return;
            }
            listBoxClients.Items.Add(e);
            labelStatus.Text = "Durum: Sunucu çalışıyor";
        }

        private void Server_ClientDisconnected(object sender, string e)
        {
            if (this.InvokeRequired)
            {
                this.Invoke((MethodInvoker)(() => Server_ClientDisconnected(sender, e)));
                return;
            }
            // remove matching entry
            string found = null;
            for (int i = 0; i < listBoxClients.Items.Count; i++)
            {
                var it = listBoxClients.Items[i].ToString();
                if (it == e || it.Contains("@" + e) || it.StartsWith(e + "@") || it.EndsWith("@" + e) || it.Contains(e))
                {
                    found = it; break;
                }
            }
            if (found != null) listBoxClients.Items.Remove(found);
        }

        private void Server_MessageReceived(object sender, string e)
        {
            if (this.InvokeRequired)
            {
                this.Invoke((MethodInvoker)(() => Server_MessageReceived(sender, e)));
                return;
            }
            // If this instance is also connected as a client, let the client receive/display messages
            if (client != null && client.IsConnected)
            {
                return;
            }
            listBoxMessages.Items.Add(e);
        }

        private void Server_ClientInfoUpdated(object sender, string e)
        {
            if (this.InvokeRequired)
            {
                this.Invoke((MethodInvoker)(() => Server_ClientInfoUpdated(sender, e)));
                return;
            }
            try
            {
                var parts = e.Split(new[] {'|'}, 3);
                if (parts.Length == 3)
                {
                    string id = parts[0];
                    string name = parts[1];
                    string ep = parts[2];
                    string display = id + "@" + ep + " - " + name;
                    string existing = null;
                    for (int i = 0; i < listBoxClients.Items.Count; i++)
                    {
                        var it = listBoxClients.Items[i].ToString();
                        if (it.StartsWith(id + "@") || it.Contains("@" + ep) || it.Contains(ep))
                        {
                            existing = it; break;
                        }
                    }
                    if (existing != null)
                    {
                        int idx = listBoxClients.Items.IndexOf(existing);
                        listBoxClients.Items[idx] = display;
                    }
                    else
                    {
                        listBoxClients.Items.Add(display);
                    }
                }
            }
            catch { }
        }

        // Client event handlers
        private void Client_MessageReceived(object sender, string e)
        {
            if (this.InvokeRequired)
            {
                this.Invoke((MethodInvoker)(() => Client_MessageReceived(sender, e)));
                return;
            }
            listBoxMessages.Items.Add(e);
        }

        private void Client_ConnectionStatusChanged(object sender, string e)
        {
            if (this.InvokeRequired)
            {
                this.Invoke((MethodInvoker)(() => Client_ConnectionStatusChanged(sender, e)));
                return;
            }
            labelStatus.Text = "Durum: " + e;
            UpdateSendControls(client != null && client.IsConnected);
        }

        private void Client_ClientInfoReceived(object sender, string e)
        {
            if (this.InvokeRequired)
            {
                this.Invoke((MethodInvoker)(() => Client_ClientInfoReceived(sender, e)));
                return;
            }
            try
            {
                var parts = e.Split(new[] {'|'}, 3);
                if (parts.Length == 3)
                {
                    string id = parts[0];
                    string name = parts[1];
                    string ep = parts[2];
                    string display = id + "@" + ep + " - " + name;
                    string existing = null;
                    for (int i = 0; i < listBoxClients.Items.Count; i++)
                    {
                        var it = listBoxClients.Items[i].ToString();
                        if (it.StartsWith(id + "@") || it.Contains("@" + ep) || it.Contains(ep))
                        {
                            existing = it; break;
                        }
                    }
                    if (existing != null)
                    {
                        int idx = listBoxClients.Items.IndexOf(existing);
                        listBoxClients.Items[idx] = display;
                    }
                    else
                    {
                        listBoxClients.Items.Add(display);
                    }
                }
            }
            catch { }
        }

        private void Client_ClientLeftReceived(object sender, string e)
        {
            if (this.InvokeRequired)
            {
                this.Invoke((MethodInvoker)(() => Client_ClientLeftReceived(sender, e)));
                return;
            }
            try
            {
                var parts = e.Split(new[] {'|'}, 2);
                string id = parts.Length > 0 ? parts[0] : null;
                string ep = parts.Length > 1 ? parts[1] : null;
                string found = null;
                for (int i = 0; i < listBoxClients.Items.Count; i++)
                {
                    var it = listBoxClients.Items[i].ToString();
                    if (!string.IsNullOrEmpty(id) && it.StartsWith(id + "@")) { found = it; break; }
                    if (!string.IsNullOrEmpty(ep) && it.Contains("@" + ep)) { found = it; break; }
                }
                if (found != null) listBoxClients.Items.Remove(found);
            }
            catch { }
        }

        // UI control handlers (wired from Designer)
        private void buttonStartServer_Click(object sender, EventArgs e)
        {
            if (int.TryParse(textBoxServerPort.Text, out int port))
            {
                server.Start(port);
                labelStatus.Text = "Durum: Sunucu başlatıldı";
            }
            else
            {
                MessageBox.Show("Geçersiz port");
            }
        }

        private void buttonStopServer_Click(object sender, EventArgs e)
        {
            server.Stop();
            labelStatus.Text = "Durum: Sunucu durduruldu";
            listBoxClients.Items.Clear();
            UpdateSendControls(false);
        }

        private void buttonConnect_Click(object sender, EventArgs e)
        {
            string ip = textBoxClientIP.Text;
            if (!int.TryParse(textBoxClientPort.Text, out int port))
            {
                MessageBox.Show("Geçersiz port");
                return;
            }
            client.Name = textBoxName.Text.Trim();
            UpdateSendControls(false);
            client.Connect(ip, port);
        }

        private void buttonDisconnect_Click(object sender, EventArgs e)
        {
            client.Disconnect();
            UpdateSendControls(false);
        }

        private void buttonSend_Click(object sender, EventArgs e)
        {
            string msg = textBoxMessage.Text.Trim();
            if (string.IsNullOrEmpty(msg)) return;
            if (client.IsConnected)
            {
                // send to server and rely on server broadcast to deliver and client receive to display
                client.SendMessage(msg);
            }
            else
            {
                MessageBox.Show("Mesaj göndermek için sunucuya bağlanın.");
            }
            textBoxMessage.Clear();
        }

        private void textBoxMessage_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                buttonSend_Click(this, EventArgs.Empty);
            }
        }

        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            try { client.Disconnect(); } catch { }
            try { server.Stop(); } catch { }
        }

        private void textBoxName_TextChanged(object sender, EventArgs e) { }
        private void labelName_Click(object sender, EventArgs e) { }
        private void Form1_Load(object sender, EventArgs e) { }

        // Simple input prompt helper
        private static class Prompt
        {
            public static string ShowDialog(string text, string caption)
            {
                using (Form prompt = new Form())
                {
                    prompt.Width = 360;
                    prompt.Height = 150;
                    prompt.FormBorderStyle = FormBorderStyle.FixedDialog;
                    prompt.Text = caption;
                    prompt.StartPosition = FormStartPosition.CenterParent;

                    Label textLabel = new Label() { Left = 10, Top = 10, Text = text, Width = 320 };
                    TextBox textBox = new TextBox() { Left = 10, Top = 35, Width = 320 };
                    Button confirmation = new Button() { Text = "Tamam", Left = 175, Width = 75, Top = 65, DialogResult = DialogResult.OK };
                    Button cancel = new Button() { Text = "İptal", Left = 255, Width = 75, Top = 65, DialogResult = DialogResult.Cancel };
                    confirmation.Click += (sender, e) => { prompt.Close(); };
                    prompt.Controls.Add(textBox);
                    prompt.Controls.Add(confirmation);
                    prompt.Controls.Add(cancel);
                    prompt.Controls.Add(textLabel);
                    prompt.AcceptButton = confirmation;
                    prompt.CancelButton = cancel;

                    var result = prompt.ShowDialog();
                    if (result == DialogResult.OK)
                    {
                        return textBox.Text;
                    }
                    return null;
                }
            }
        }
    }
}

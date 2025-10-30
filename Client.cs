using System;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace ChatBox
{
    // Basit TCP istemci
    public class SimpleClient
    {
        private TcpClient client;
        private Thread receiveThread;
        private bool connected = false;
        private string id = null;
        public string Name { get; set; } = "User";

        public bool IsConnected => connected && client != null && client.Connected;

        public event EventHandler<string> MessageReceived;
        public event EventHandler<string> ConnectionStatusChanged;
        // Raised when server informs about a client's info: payload "id|name|endpoint"
        public event EventHandler<string> ClientInfoReceived;
        // Raised when server informs that a client left: payload "id|endpoint" (id may be empty)
        public event EventHandler<string> ClientLeftReceived;

        public void Connect(string ip, int port)
        {
            Disconnect();
            try
            {
                client = new TcpClient();
                client.Connect(ip, port);
                connected = true;
                ConnectionStatusChanged?.Invoke(this, "Connected");
                receiveThread = new Thread(ReceiveLoop) { IsBackground = true };
                receiveThread.Start();

                // Announce our name immediately so server can show it in client list
                try
                {
                    // send special join token; server will update name and won't display this as a chat message
                    SendMessage("__join__");
                }
                catch { }
            }
            catch (Exception ex)
            {
                ConnectionStatusChanged?.Invoke(this, "Failed: " + ex.Message);
                connected = false;
            }
        }

        public void Disconnect()
        {
            try
            {
                connected = false;
                client?.Close();
                client = null;
                ConnectionStatusChanged?.Invoke(this, "Disconnected");
            }
            catch { }
        }

        public void SendMessage(string message)
        {
            if (!IsConnected) return;
            try
            {
                var stream = client.GetStream();
                // Send as id|name|message plus newline
                string toSend = (id ?? "?") + "|" + (Name ?? "User") + "|" + message;
                if (!toSend.EndsWith("\n")) toSend += "\n";
                byte[] data = Encoding.UTF8.GetBytes(toSend);
                stream.Write(data, 0, data.Length);
            }
            catch { }
        }

        private void ReceiveLoop()
        {
            var stream = client.GetStream();
            var buffer = new byte[4096];
            var sb = new StringBuilder();
            try
            {
                while (IsConnected)
                {
                    int read = 0;
                    try
                    {
                        read = stream.Read(buffer, 0, buffer.Length);
                    }
                    catch
                    {
                        break;
                    }
                    if (read == 0) break;
                    string chunk = Encoding.UTF8.GetString(buffer, 0, read);
                    sb.Append(chunk);
                    // messages are newline-delimited
                    string all = sb.ToString();
                    int idx;
                    while ((idx = all.IndexOf('\n')) >= 0)
                    {
                        string line = all.Substring(0, idx).Trim();
                        if (!string.IsNullOrEmpty(line))
                        {
                            // special server notifications
                            if (line.StartsWith("__clientinfo__|"))
                            {
                                // format: __clientinfo__|id|name|endpoint
                                var parts = line.Split(new[] {'|'}, 4);
                                if (parts.Length == 4)
                                {
                                    var payload = parts[1] + "|" + parts[2] + "|" + parts[3];
                                    ClientInfoReceived?.Invoke(this, payload);
                                }
                                // skip normal message handling
                            }
                            else if (line.StartsWith("__clientleft__|"))
                            {
                                // format: __clientleft__|id|endpoint  (id may be empty)
                                var parts = line.Split(new[] {'|'}, 3);
                                if (parts.Length >= 2)
                                {
                                    var payload = (parts.Length == 3) ? (parts[1] + "|" + parts[2]) : (parts[1] + "|");
                                    ClientLeftReceived?.Invoke(this, payload);
                                }
                            }
                            else if (line.Contains("|"))
                            {
                                var parts = line.Split(new[] {'|'}, 3);
                                if (parts.Length == 3)
                                {
                                    // store id assigned by server if unknown
                                    if (id == null) id = parts[0];
                                    MessageReceived?.Invoke(this, parts[1] + ": " + parts[2]);
                                }
                                else
                                {
                                    MessageReceived?.Invoke(this, line);
                                }
                            }
                            else
                            {
                                MessageReceived?.Invoke(this, line);
                            }
                        }
                        all = all.Substring(idx + 1);
                    }
                    sb.Clear();
                    sb.Append(all);
                }
            }
            finally
            {
                Disconnect();
            }
        }
    }
}

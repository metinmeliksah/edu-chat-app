using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Linq;

namespace ChatBox
{
    // Basit çoklu istemci destekli TCP sunucu
    public class SimpleServer
    {
        private TcpListener listener;
        private Thread listenerThread;
        private bool running = false;
        private readonly List<TcpClient> clients = new List<TcpClient>();
        private readonly Dictionary<TcpClient, string> clientIds = new Dictionary<TcpClient, string>();
        private readonly Dictionary<TcpClient, string> clientNames = new Dictionary<TcpClient, string>();
        private int nextId = 1;

        public bool IsRunning => running;

        public event EventHandler<string> ClientConnected;
        public event EventHandler<string> ClientDisconnected;
        public event EventHandler<string> MessageReceived;
        // New: notify when a client's name is learned/updated (payload: id|name|endpoint)
        public event EventHandler<string> ClientInfoUpdated;

        public void Start(int port)
        {
            if (running) return;
            listener = new TcpListener(IPAddress.Any, port);
            listener.Start();
            running = true;
            listenerThread = new Thread(ListenForClients) { IsBackground = true };
            listenerThread.Start();
        }

        public void Stop()
        {
            running = false;
            try
            {
                listener?.Stop();
            }
            catch { }

            lock (clients)
            {
                foreach (var c in clients)
                {
                    try { c.Close(); } catch { }
                }
                clients.Clear();
            }
            lock (clientIds)
            {
                clientIds.Clear();
            }
            lock (clientNames)
            {
                clientNames.Clear();
            }
        }

        private void ListenForClients()
        {
            while (running)
            {
                try
                {
                    // Accept incoming connection (blocking). When listener stopped, SocketException is thrown.
                    var client = listener.AcceptTcpClient();
                    lock (clients)
                    {
                        clients.Add(client);
                    }

                    string clientEndPoint = client.Client.RemoteEndPoint.ToString();
                    string id = "C" + (nextId++);
                    lock (clientIds)
                    {
                        clientIds[client] = id;
                    }
                    // Initially show as id@endpoint until we learn name
                    ClientConnected?.Invoke(this, id + "@" + clientEndPoint);

                    // Send assigned id to this client so client can include it in messages
                    try
                    {
                        var stream = client.GetStream();
                        string assign = id + "|" + "" + "|" + ""; // id|| (id|name|message) with empty name/message
                        if (!assign.EndsWith("\n")) assign += "\n";
                        var data = Encoding.UTF8.GetBytes(assign);
                        stream.Write(data, 0, data.Length);

                        // Also send existing known clients (with names) to this newly connected client so it sees current users
                        List<string> snapshots = new List<string>();
                        lock (clients)
                        {
                            lock (clientIds)
                            {
                                lock (clientNames)
                                {
                                    foreach (var c in clients)
                                    {
                                        if (c == client) continue; // don't send self
                                        string cid;
                                        clientIds.TryGetValue(c, out cid);
                                        string cname;
                                        clientNames.TryGetValue(c, out cname);
                                        if (!string.IsNullOrEmpty(cid) && !string.IsNullOrEmpty(cname))
                                        {
                                            string cep = null;
                                            try { cep = c.Client.RemoteEndPoint.ToString(); } catch { cep = ""; }
                                            snapshots.Add("__clientinfo__|" + cid + "|" + cname + "|" + cep);
                                        }
                                    }
                                }
                            }
                        }

                        foreach (var s in snapshots)
                        {
                            var b = Encoding.UTF8.GetBytes(s + (s.EndsWith("\n") ? "" : "\n"));
                            try { stream.Write(b, 0, b.Length); } catch { }
                        }
                    }
                    catch { }

                    // Her baðlanan istemci için ayrý bir thread ile dinleme yap
                    var t = new Thread(HandleClient) { IsBackground = true };
                    t.Start(client);
                }
                catch (SocketException)
                {
                    // listener kapatýldýðýnda AcceptTcpClient hata fýrlatýr
                    break;
                }
                catch (Exception)
                {
                    // ignore
                }
            }
        }

        private void HandleClient(object obj)
        {
            var client = obj as TcpClient;
            var ep = client.Client.RemoteEndPoint.ToString();
            try
            {
                var stream = client.GetStream();
                var reader = new byte[4096];
                var sb = new StringBuilder();
                while (running && client.Connected)
                {
                    int bytesRead = 0;
                    try
                    {
                        bytesRead = stream.Read(reader, 0, reader.Length);
                    }
                    catch
                    {
                        break;
                    }

                    if (bytesRead == 0) break; // baðlantý kapandý

                    string chunk = Encoding.UTF8.GetString(reader, 0, bytesRead);
                    sb.Append(chunk);
                    string all = sb.ToString();
                    int idx;
                    while ((idx = all.IndexOf('\n')) >= 0)
                    {
                        string line = all.Substring(0, idx).Trim();
                        all = all.Substring(idx + 1);
                        if (string.IsNullOrEmpty(line)) continue;

                        // Beklenen format: id|name|message   (istemci bu formatta göndermeli)
                        string formatted = null;
                        string senderId = null;
                        lock (clientIds)
                        {
                            clientIds.TryGetValue(client, out senderId);
                        }

                        if (line.Contains("|"))
                        {
                            // ensure server-assigned id is used (replace client-sent id to avoid '?')
                            var p = line.Split(new[] {'|'}, 3);
                            if (p.Length == 3)
                            {
                                formatted = (senderId ?? p[0]) + "|" + p[1] + "|" + p[2];
                            }
                            else
                            {
                                formatted = line;
                            }
                        }
                        else
                        {
                            // normalize: id|ip|message
                            formatted = (senderId ?? "?") + "|" + ep + "|" + line;
                        }

                        // Raise message received event for server UI (show name and text)
                        var parts = formatted.Split(new[] {'|'}, 3);
                        if (parts.Length == 3)
                        {
                            string receivedId = parts[0];
                            string receivedName = parts[1];
                            string message = parts[2];

                            // store name for this client if provided and notify UI
                            if (!string.IsNullOrEmpty(receivedName))
                            {
                                lock (clientNames)
                                {
                                    clientNames[client] = receivedName;
                                }

                                // Notify UI that we learned the client's name so the connected list can be updated
                                ClientInfoUpdated?.Invoke(this, receivedId + "|" + receivedName + "|" + ep);

                                // Also broadcast to all connected clients so they update their lists
                                try
                                {
                                    BroadcastRaw("__clientinfo__|" + receivedId + "|" + receivedName + "|" + ep, except: null);
                                }
                                catch { }
                            }

                            // Show message if it's not the special join token
                            if (message != "__join__")
                            {
                                MessageReceived?.Invoke(this, (string.IsNullOrEmpty(receivedName) ? ep : receivedName) + ": " + message);
                                // Broadcast the normalized formatted message to all other clients
                                // include the sender so the client that sent the message also receives the normalized broadcast
                                BroadcastRaw(formatted, except: null);
                            }
                        }
                        else
                        {
                            MessageReceived?.Invoke(this, ep + ": " + line);
                            BroadcastRaw(formatted, except: null);
                        }
                    }
                    sb.Clear();
                    sb.Append(all);
                }
            }
            finally
            {
                lock (clients)
                {
                    clients.Remove(client);
                }
                string removedId = null;
                lock (clientIds)
                {
                    if (clientIds.TryGetValue(client, out removedId)) clientIds.Remove(client);
                }
                lock (clientNames)
                {
                    if (clientNames.ContainsKey(client)) clientNames.Remove(client);
                }
                try { client.Close(); } catch { }

                // Broadcast client-left so other clients can remove from their lists
                try
                {
                    if (!string.IsNullOrEmpty(removedId))
                    {
                        BroadcastRaw("__clientleft__|" + removedId + "|" + ep, except: null);
                    }
                    else
                    {
                        BroadcastRaw("__clientleft__||" + ep, except: null);
                    }
                }
                catch { }

                // Notify UI using id@endpoint if possible, otherwise endpoint
                if (!string.IsNullOrEmpty(removedId))
                    ClientDisconnected?.Invoke(this, removedId + "@" + ep);
                else
                    ClientDisconnected?.Invoke(this, ep);
            }
        }

        // Metin mesajlarýný broadcast eder (UTF8)
        public void BroadcastMessage(string message)
        {
            BroadcastRaw(message, except: null);
        }

        private void BroadcastRaw(string message, TcpClient except)
        {
            // Ensure newline delimiter so receivers can parse full messages
            if (!message.EndsWith("\n")) message += "\n";
            byte[] data = Encoding.UTF8.GetBytes(message);
            lock (clients)
            {
                foreach (var c in clients)
                {
                    if (except != null && c == except) continue;
                    try
                    {
                        var stream = c.GetStream();
                        stream.Write(data, 0, data.Length);
                    }
                    catch
                    {
                        // ignore individual client errors
                    }
                }
            }
        }
    }
}

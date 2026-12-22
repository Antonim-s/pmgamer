using System;
using System.IO;
using System.Net.Sockets;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;

namespace IslandOutposts.Network
{
    internal sealed class JsonPeer : IDisposable
    {
        internal const int MaxFrame = 64 * 1024;
        private readonly TcpClient? client;
        private readonly Stream input;
        private readonly Stream output;
        private readonly SemaphoreSlim writeLock = new SemaphoreSlim(1, 1);
        private readonly byte[] buffer = new byte[4096];
        private int index, count;

        public JsonPeer(TcpClient client) : this(client.GetStream(), client.GetStream())
        {
            this.client = client;
            client.NoDelay = true;
            client.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
        }

        internal JsonPeer(Stream input, Stream output)
        {
            this.input = input;
            this.output = output;
        }

        internal static byte[] Encode(Packet packet)
        {
            using var frame = new MemoryStream();
            new DataContractJsonSerializer(typeof(Packet)).WriteObject(frame, packet);
            if (frame.Length > MaxFrame) throw new InvalidDataException("Слишком большое сообщение.");
            frame.WriteByte(10);
            return frame.ToArray();
        }

        public async Task SendAsync(Packet packet)
        {
            byte[] bytes = Encode(packet);
            await writeLock.WaitAsync().ConfigureAwait(false);
            try
            {
                await output.WriteAsync(bytes, 0, bytes.Length).ConfigureAwait(false);
                await output.FlushAsync().ConfigureAwait(false);
            }
            finally { writeLock.Release(); }
        }

        public async Task<Packet?> ReceiveAsync()
        {
            using var frame = new MemoryStream();
            while (true)
            {
                if (index == count)
                {
                    index = 0;
                    count = await input.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false);
                    if (count == 0)
                    {
                        if (frame.Length == 0) return null;
                        throw new InvalidDataException("Соединение прервано посередине сообщения.");
                    }
                }
                int end = Array.IndexOf(buffer, (byte)10, index, count - index);
                int length = (end < 0 ? count : end) - index;
                if (frame.Length + length > MaxFrame) throw new InvalidDataException("Слишком большое сообщение.");
                frame.Write(buffer, index, length);
                index += length;
                if (end < 0) continue;
                index++;
                frame.Position = 0;
                try
                {
                    var packet = (Packet?)new DataContractJsonSerializer(typeof(Packet)).ReadObject(frame);
                    if (packet == null || string.IsNullOrEmpty(packet.Type) || packet.Version != Packet.CurrentVersion)
                        throw new InvalidDataException("Требуется одинаковая версия игры на обоих компьютерах.");
                    return packet;
                }
                catch (Exception ex) when (ex is SerializationException || ex is XmlException || ex is FormatException)
                {
                    throw new InvalidDataException("Получено неверное JSON-сообщение.", ex);
                }
            }
        }

        public void Dispose()
        {
            if (client != null) { client.Close(); return; }
            output.Dispose();
            if (!ReferenceEquals(input, output)) input.Dispose();
        }
    }
}

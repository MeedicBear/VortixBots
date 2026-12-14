using System;
using System.Net;
using SDG.NetTransport;
using SDG.Unturned;

namespace VortixStudios.VortixBots.Network
{
    public class BotTransportConnection : ITransportConnection
    {
        private readonly string m_IP;
        private readonly string m_AddressWithPort;
        private readonly ushort m_Port;
        private readonly uint m_IPv4Int;
        private readonly IPAddress m_Address;

        public BotTransportConnection(int seedOffset)
        {
            uint mag = unchecked((uint)(seedOffset < 0 ? -(long)seedOffset : seedOffset));
            int octet = 10 + (int)(mag % 230u);
            m_IP = $"127.0.1.{octet}";
            m_Port = (ushort)(27100 + (int)(mag % 800u));
            m_AddressWithPort = $"{m_IP}:{m_Port}";
            m_IPv4Int = Parser.getUInt32FromIP(m_IP);
            m_Address = IPAddress.Parse(m_IP);
        }

        public BotTransportConnection(string ip = null, ushort port = 0)
        {
            if (string.IsNullOrEmpty(ip))
            {
                int seed = Environment.TickCount ^ Guid.NewGuid().GetHashCode();
                uint mag = unchecked((uint)(seed < 0 ? -(long)seed : seed));
                m_IP = $"127.0.1.{10 + (int)(mag % 230u)}";
                m_Port = port == 0 ? (ushort)(27100 + (int)((mag >> 8) % 800u)) : port;
            }
            else
            {
                m_IP = ip;
                m_Port = port == 0 ? (ushort)27100 : port;
            }
            m_AddressWithPort = $"{m_IP}:{m_Port}";
            m_IPv4Int = Parser.getUInt32FromIP(m_IP);
            m_Address = IPAddress.Parse(m_IP);
        }

        public void CloseConnection()
        {
        }

        public bool Equals(ITransportConnection other)
        {
            return ReferenceEquals(this, other);
        }

        public bool TryGetIPv4Address(out uint address)
        {
            address = m_IPv4Int;
            return true;
        }

        public bool TryGetPort(out ushort port)
        {
            port = m_Port;
            return true;
        }

        public IPAddress GetAddress()
        {
            return m_Address;
        }

        public string GetAddressString(bool withPort)
        {
            return withPort ? m_AddressWithPort : m_IP;
        }

        public void Send(byte[] buffer, long size, ENetReliability sendType)
        {
            // Dummy connection - ignore outgoing server packets sent to this bot
        }

        public bool TryGetSteamId(out ulong steamId)
        {
            steamId = 0;
            return false;
        }
    }
}

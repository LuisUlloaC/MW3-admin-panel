using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Mw3AdminPanel.Core
{
    public class NetAdapter
    {
        public string Name;
        public string Ip;
        public bool SuitableForLan;
        public bool Virtual;
        public string Note;

        public override string ToString()
        {
            string s = Ip + "   " + Name;
            if (!SuitableForLan) s += "   [" + Note + "]";
            else if (Virtual) s += "   (virtual)";
            return s;
        }
    }

    public static class NetworkInfo
    {
        /// <summary>Nota de un adaptador que anuncia IP pero esta caido.</summary>
        public const string NoteDisconnected = "adaptador desconectado";

        static readonly string[] VirtualHints =
        {
            "vpn", "tap", "tun", "openvpn", "wireguard", "hamachi",
            "radmin", "zerotier", "virtualbox", "vmware", "hyper-v", "loopback"
        };

        /// <summary>Nota de un adaptador Bluetooth: nunca sirve para hospedar.</summary>
        public const string NoteBluetooth = "adaptador bluetooth, no sirve para hospedar";

        static readonly string[] BluetoothHints = { "bluetooth" };

        /// <summary>
        /// Clasifica una interfaz a partir de sus datos crudos. Pura y sin
        /// tocar la maquina, para poder probarla con casos inventados.
        /// </summary>
        public static NetAdapter Classify(string name, string description, string ip,
                                          bool isUp, bool isLoopback)
        {
            string haystack = (name + " " + description).ToLowerInvariant();

            bool isVirtual = false;
            foreach (string hint in VirtualHints)
            {
                if (!haystack.Contains(hint)) continue;
                isVirtual = true;
                break;
            }

            bool isBluetooth = false;
            foreach (string hint in BluetoothHints)
            {
                if (!haystack.Contains(hint)) continue;
                isBluetooth = true;
                break;
            }

            var a = new NetAdapter();
            a.Name = name;
            a.Ip = ip;
            a.Virtual = isVirtual;

            if (isBluetooth)
            {
                // Gana sobre APIPA o caido: el motivo que ve el usuario debe
                // ser el de verdad, no una coincidencia de la IP.
                a.SuitableForLan = false;
                a.Note = NoteBluetooth;
            }
            else if (isLoopback || ip.StartsWith("127."))
            {
                a.SuitableForLan = false;
                a.Note = "bucle local, solo esta maquina";
            }
            else if (ip.StartsWith("169.254."))
            {
                a.SuitableForLan = false;
                a.Note = "sin direccion valida (APIPA)";
            }
            else if (!isUp)
            {
                a.SuitableForLan = false;
                a.Note = NoteDisconnected;
            }
            else
            {
                a.SuitableForLan = true;
                a.Note = null;
            }

            return a;
        }

        /// <summary>
        /// Interfaces IPv4 de la maquina.
        ///
        /// Los adaptadores virtuales (Hamachi, Radmin, ZeroTier...) se anotan
        /// pero se consideran aptos a proposito: son la via habitual para jugar
        /// "en LAN" entre casas distintas.
        /// </summary>
        public static List<NetAdapter> List()
        {
            var result = new List<NetAdapter>();

            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                bool up = ni.OperationalStatus == OperationalStatus.Up;
                bool isLoopback = ni.NetworkInterfaceType == NetworkInterfaceType.Loopback;

                foreach (UnicastIPAddressInformation ua in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;

                    result.Add(Classify(ni.Name, ni.Description, ua.Address.ToString(), up, isLoopback));
                }
            }

            // Primero las utiles, y dentro de esas las fisicas antes que las virtuales.
            result.Sort((x, y) =>
            {
                if (x.SuitableForLan != y.SuitableForLan) return x.SuitableForLan ? -1 : 1;
                if (x.Virtual != y.Virtual) return x.Virtual ? 1 : -1;
                return string.Compare(x.Ip, y.Ip, StringComparison.Ordinal);
            });

            return result;
        }

        public static NetAdapter BestGuess()
        {
            foreach (NetAdapter a in List())
                if (a.SuitableForLan && !a.Virtual) return a;
            foreach (NetAdapter a in List())
                if (a.SuitableForLan) return a;
            return null;
        }

        /// <summary>
        /// Puertos que el cliente escanea al abrir la pestana LAN de la lista
        /// de servidores.
        ///
        /// MEDIDO el 2026-08-18 con escuchas UDP en 42 puertos mientras se
        /// pulsaba "LAN" en el juego: `iw5mp.exe` emite por DIFUSION un paquete
        /// de 8 bytes -- los caracteres "LOOP" mas cuatro de marca de tiempo --
        /// a los once puertos 27017, 27018, ... 27027. A ningun otro.
        ///
        /// El servidor contesta a ese mismo paquete "LOOP" (516 bytes con
        /// nombre, mapa y modo) por el puerto que se le pasa en
        /// `net_masterServerPort`, y solo por ese. La propia TeknoMW3.dll lo
        /// llama asi al arrancar:
        ///
        ///   Query port (net_masterServerPort): 27016 (you need to NAT this
        ///   one out in order to make your server visible online)
        ///
        /// Por tanto un servidor cuyo `net_masterServerPort` caiga fuera de
        /// 27017-27027 funciona perfectamente y admite `connect ip:puerto`,
        /// pero es INVISIBLE en la lista del juego: nadie le pregunta nunca.
        /// Ese era el valor 27016 que documentaba `admin/server.cfg`, heredado
        /// del MW3 original de Steam, donde significaba otra cosa.
        /// </summary>
        public const int LanScanFirstPort = 27017;
        public const int LanScanLastPort = 27027;

        /// <summary>
        /// Si un servidor que anuncia por este puerto aparecera en la pestana
        /// LAN del juego.
        /// </summary>
        public static bool IsLanVisiblePort(int port)
        {
            return port >= LanScanFirstPort && port <= LanScanLastPort;
        }

        /// <summary>
        /// Primer puerto de visibilidad libre dentro del rango que escanea el
        /// cliente. Devuelve <see cref="LanScanFirstPort"/> si estan todos
        /// ocupados: mas vale intentarlo que quedarse fuera del rango.
        /// </summary>
        public static int NextFreeLanVisiblePort(int start)
        {
            int from = start < LanScanFirstPort ? LanScanFirstPort : start;
            for (int p = from; p <= LanScanLastPort; p++)
                if (IsPortFree(p)) return p;
            return LanScanFirstPort;
        }

        public static bool IsUdpPortFree(int port)
        {
            foreach (IPEndPoint ep in IPGlobalProperties.GetIPGlobalProperties().GetActiveUdpListeners())
                if (ep.Port == port) return false;
            return true;
        }

        public static bool IsTcpPortFree(int port)
        {
            foreach (IPEndPoint ep in IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners())
                if (ep.Port == port) return false;
            return true;
        }

        public static bool IsPortFree(int port)
        {
            return IsUdpPortFree(port) && IsTcpPortFree(port);
        }

        /// <summary>Primer puerto libre a partir del indicado.</summary>
        public static int NextFreePort(int start)
        {
            for (int p = start; p < start + 50 && p < 65535; p++)
                if (IsPortFree(p)) return p;
            return start;
        }
    }
}

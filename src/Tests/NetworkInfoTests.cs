using System.Collections.Generic;
using System.IO;
using Mw3AdminPanel.Core;

namespace Mw3AdminPanel.Tests
{
    public static class NetworkInfoTests
    {
        public static void All()
        {
            T.Section("NetworkInfo -- interfaces y puertos");

            T.Run("encuentra al menos una interfaz IPv4", () =>
            {
                List<NetAdapter> list = NetworkInfo.List();
                T.True(list.Count > 0, "hay interfaces (hay " + list.Count + ")");
            });

            T.Run("marca las 169.254.* como no aptas", () =>
            {
                foreach (NetAdapter a in NetworkInfo.List())
                {
                    if (!a.Ip.StartsWith("169.254.")) continue;
                    T.False(a.SuitableForLan, a.Ip + " no debe ser apta");
                    T.True(a.Note != null, a.Ip + " lleva explicacion");
                }
            });

            T.Run("marca el bucle local como no apto", () =>
            {
                foreach (NetAdapter a in NetworkInfo.List())
                {
                    if (!a.Ip.StartsWith("127.")) continue;
                    T.False(a.SuitableForLan, a.Ip + " no debe ser apta");
                }
            });

            T.Run("una 192.168.* activa es apta", () =>
            {
                // Esta maquina puede tener varios adaptadores 192.168.*, algunos
                // caidos (cable desenchufado, adaptador deshabilitado). Un
                // adaptador caido se salta a proposito: NO debe ser apto, y ya
                // lo comprueba su propia regla de clasificacion en NetworkInfo.
                // Aqui solo interesa que uno que SI esta activo se considere apto.
                bool found = false;
                foreach (NetAdapter a in NetworkInfo.List())
                {
                    if (!a.Ip.StartsWith("192.168.")) continue;
                    if (a.Note == NetworkInfo.NoteDisconnected) continue;
                    found = true;
                    T.True(a.SuitableForLan, a.Ip + " debe ser apta");
                }
                if (!found) T.Skip("esta maquina no tiene una IP 192.168.* activa");
            });

            T.Run("las aptas se ordenan antes que las no aptas", () =>
            {
                List<NetAdapter> list = NetworkInfo.List();
                bool seenUnsuitable = false;
                foreach (NetAdapter a in list)
                {
                    if (!a.SuitableForLan) seenUnsuitable = true;
                    else T.False(seenUnsuitable, "ninguna apta aparece tras una no apta");
                }
            });

            T.Run("propone una interfaz por defecto", () =>
            {
                NetAdapter best = NetworkInfo.BestGuess();
                if (best == null) T.Skip("no hay ninguna interfaz apta en esta maquina");
                T.True(best.SuitableForLan, "la propuesta es apta");
            });

            T.Run("un puerto altisimo esta libre", () =>
            {
                T.True(NetworkInfo.IsPortFree(64999), "el puerto 64999 deberia estar libre");
            });

            T.Run("NextFreePort devuelve un puerto libre", () =>
            {
                int p = NetworkInfo.NextFreePort(27015);
                T.True(NetworkInfo.IsPortFree(p), "el puerto " + p + " esta libre");
                T.True(p >= 27015, "no retrocede por debajo del inicial");
            });

            T.Section("NetworkInfo -- clasificacion pura (Classify)");

            // Datos medidos en la maquina del usuario: nombre y descripcion
            // reales del adaptador Bluetooth y de la VPN TAP de OpenVPN.
            const string btName = "Conexion de red Bluetooth";
            const string btDesc = "Bluetooth Device (Personal Area Network)";

            T.Run("un bluetooth PAN activo con IP normal no es apto", () =>
            {
                NetAdapter a = NetworkInfo.Classify(btName, btDesc, "192.168.1.50",
                                                     true, false);
                T.False(a.SuitableForLan, "un bluetooth no debe ser apto");
                T.True(a.Note != null && a.Note.ToLowerInvariant().Contains("bluetooth"),
                       "la nota debe mencionar el bluetooth (fue [" + a.Note + "])");
            });

            T.Run("un bluetooth con APIPA tampoco es apto", () =>
            {
                // No importa que motivo gane (bluetooth o APIPA): lo unico que
                // debe cumplirse siempre es que no sea apto.
                NetAdapter a = NetworkInfo.Classify(btName, btDesc, "169.254.12.56",
                                                     false, false);
                T.False(a.SuitableForLan, "un bluetooth con APIPA no debe ser apto");
            });

            T.Run("una ethernet normal activa es apta", () =>
            {
                NetAdapter a = NetworkInfo.Classify("Ethernet",
                                                     "Realtek PCIe GbE Family Controller",
                                                     "192.168.1.30", true, false);
                T.True(a.SuitableForLan, "una ethernet activa debe ser apta");
            });

            T.Run("una interfaz caida no es apta", () =>
            {
                NetAdapter a = NetworkInfo.Classify("Ethernet",
                                                     "Realtek PCIe GbE Family Controller",
                                                     "192.168.1.40", false, false);
                T.False(a.SuitableForLan, "una interfaz caida no debe ser apta");
                T.Eq(NetworkInfo.NoteDisconnected, a.Note, "nota de caida");
            });

            T.Run("una APIPA 169.254.* no es apta", () =>
            {
                NetAdapter a = NetworkInfo.Classify("Ethernet",
                                                     "Realtek PCIe GbE Family Controller",
                                                     "169.254.5.5", true, false);
                T.False(a.SuitableForLan, "una APIPA no debe ser apta");
                T.Eq("sin direccion valida (APIPA)", a.Note, "nota de APIPA");
            });

            T.Run("un bucle local no es apto", () =>
            {
                NetAdapter a = NetworkInfo.Classify("Loopback", "Software Loopback Interface 1",
                                                     "127.0.0.1", true, true);
                T.False(a.SuitableForLan, "el bucle local no debe ser apto");
                T.Eq("bucle local, solo esta maquina", a.Note, "nota de bucle local");
            });

            T.Run("una VPN (TAP de OpenVPN) sigue siendo apta y marcada virtual", () =>
            {
                NetAdapter a = NetworkInfo.Classify("Conexion de area local",
                                                     "TAP-Windows Adapter V9 for OpenVPN Connect",
                                                     "192.168.251.74", true, false);
                T.True(a.SuitableForLan, "una VPN activa debe seguir siendo apta");
                T.True(a.Virtual, "una VPN debe quedar marcada como virtual");
            });

            T.Section("NetworkInfo -- visibilidad en la lista LAN del juego");

            T.Run("el rango que escanea el cliente es 27017-27027", () =>
            {
                T.Eq(27017, NetworkInfo.LanScanFirstPort, "primer puerto escaneado");
                T.Eq(27027, NetworkInfo.LanScanLastPort, "ultimo puerto escaneado");
            });

            T.Run("los extremos del rango son visibles", () =>
            {
                T.True(NetworkInfo.IsLanVisiblePort(27017), "27017 es visible");
                T.True(NetworkInfo.IsLanVisiblePort(27027), "27027 es visible");
                T.True(NetworkInfo.IsLanVisiblePort(27022), "27022 es visible");
            });

            T.Run("27016 NO es visible: el cliente no lo escanea", () =>
            {
                T.False(NetworkInfo.IsLanVisiblePort(27016), "27016 queda fuera por abajo");
                T.False(NetworkInfo.IsLanVisiblePort(27028), "27028 queda fuera por arriba");
                T.False(NetworkInfo.IsLanVisiblePort(27015), "el puerto de juego no sirve de visibilidad");
            });

            T.Run("un perfil nuevo nace con un puerto visible", () =>
            {
                var p = new Profile();
                T.True(NetworkInfo.IsLanVisiblePort(p.MasterPort),
                       "MasterPort por defecto (" + p.MasterPort + ") debe estar en el rango escaneado");
            });

            T.Run("los perfiles guardados con el 27016 antiguo se migran", () =>
            {
                string path = Path.Combine(Path.GetTempPath(), "mw3admin_migracion_puerto.json");
                File.WriteAllText(path,
                    "{\"Profiles\":[{\"Name\":\"viejo\",\"MasterPort\":27016}," +
                    "{\"Name\":\"a_mano\",\"MasterPort\":27020}]}");
                try
                {
                    ProfileStore s = ProfileStore.Load(path);
                    T.Eq(NetworkInfo.LanScanFirstPort, s.Find("viejo").MasterPort,
                         "el 27016 roto se sube al primer puerto visible");
                    T.Eq(27020, s.Find("a_mano").MasterPort,
                         "un puerto elegido a mano no se toca");
                }
                finally { try { File.Delete(path); } catch { } }
            });
        }
    }
}

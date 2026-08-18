using System.Collections.Generic;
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
                bool found = false;
                foreach (NetAdapter a in NetworkInfo.List())
                {
                    if (!a.Ip.StartsWith("192.168.")) continue;
                    found = true;
                    T.True(a.SuitableForLan, a.Ip + " debe ser apta");
                }
                if (!found) T.Skip("esta maquina no tiene una IP 192.168.*");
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
        }
    }
}

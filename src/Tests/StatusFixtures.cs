namespace Mw3AdminPanel.Tests
{
    /// <summary>
    /// Salida literal de `status` capturada del iw5mp_server.exe real
    /// (TeknoMW3, servidor de pruebas en el puerto 27035) el 2026-08-19.
    /// No realinear ni "limpiar": el ancho exacto de las columnas es lo que
    /// el parser deduce de la linea de guiones. Si algun dia cambia la
    /// compilacion del servidor, se recaptura.
    ///
    /// Lo que estas capturas demostraron, y que no estaba previsto:
    ///  - La columna address SE DESBORDA de sus 21 caracteres: el valor real
    ///    es "192.168.1.91:32864 (idx: 0)", con un espacio dentro.
    ///  - Por ese desborde, qport queda PEGADO a la direccion sin separador:
    ///    "(idx: 0)-16943". Pasa igual con qport positivo: "(idx: 0)22752".
    ///  - guid viene alineado a la DERECHA dentro de sus 32 caracteres.
    ///  - name se trunca a 15 caracteres exactos, asi que NUNCA desborda,
    ///    pero si puede llevar espacios dentro ("Juan Perez").
    ///  - El servidor limpia los codigos de color: se entro como
    ///    "^1Juan Perez" y en status sale "Juan Perez".
    /// De ahi que todo hasta lastmsg se pueda cortar por posicion fija, y de
    /// address en adelante haya que buscar el patron IP:puerto.
    /// </summary>
    public static class StatusFixtures
    {
        /// <summary>Servidor recien arrancado, sin nadie dentro: tabla con cabecera y sin filas.</summary>
        public const string Empty =
            "]status\r\n" +
            "map: mp_dome\r\n" +
            "num score ping guid                             name            lastmsg address               qport rate\r\n" +
            "--- ----- ---- -------------------------------- --------------- ------- --------------------- ----- -----\r\n";

        /// <summary>Un jugador con nombre de una sola palabra. Ojo al qport NEGATIVO pegado a la direccion.</summary>
        public const string OnePlayer =
            "]status\r\n" +
            "map: mp_dome\r\n" +
            "num score ping guid                             name            lastmsg address               qport rate\r\n" +
            "--- ----- ---- -------------------------------- --------------- ------- --------------------- ----- -----\r\n" +
            "  0     0   15                 0110000134567432 Juan                  0 192.168.1.91:32864 (idx: 0)-16943 25000\r\n";

        /// <summary>Un jugador con espacio en el nombre. Se conecto como ^1Juan Perez y el color no llega. Aqui el qport es positivo, e igual de pegado.</summary>
        public const string NameWithSpace =
            "]status\r\n" +
            "map: mp_dome\r\n" +
            "num score ping guid                             name            lastmsg address               qport rate\r\n" +
            "--- ----- ---- -------------------------------- --------------- ------- --------------------- ----- -----\r\n" +
            "  0     0   15                 0110000134567432 Juan Perez            0 192.168.1.91:32568 (idx: 0)22752 25000\r\n";

        /// <summary>Nombre mas largo que su columna: el servidor lo recorta a los 15 caracteres justos, sin desbordar.</summary>
        public const string NameTruncated =
            "]status\r\n" +
            "map: mp_dome\r\n" +
            "num score ping guid                             name            lastmsg address               qport rate\r\n" +
            "--- ----- ---- -------------------------------- --------------- ------- --------------------- ----- -----\r\n" +
            "  0     0   16                 0110000134567432 Juan Perez Gome       0 192.168.1.91:31588 (idx: 0)17812 25000\r\n";

        /// <summary>Dos respuestas de status seguidas en el mismo buffer: la primera vacia y la segunda con un jugador. Sirve para comprobar que se parsea la ULTIMA y no la primera.</summary>
        public const string TwoStatusBlocks =
            "]status\r\n" +
            "map: mp_dome\r\n" +
            "num score ping guid                             name            lastmsg address               qport rate\r\n" +
            "--- ----- ---- -------------------------------- --------------- ------- --------------------- ----- -----\r\n" +
            "\r\n" +
            "]status\r\n" +
            "map: mp_dome\r\n" +
            "num score ping guid                             name            lastmsg address               qport rate\r\n" +
            "--- ----- ---- -------------------------------- --------------- ------- --------------------- ----- -----\r\n" +
            "  0     0   15                 0110000134567432 Juan                  0 192.168.1.91:32864 (idx: 0)-16943 25000\r\n";
    }
}

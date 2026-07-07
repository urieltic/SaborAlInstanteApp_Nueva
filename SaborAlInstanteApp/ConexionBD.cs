using System;
using Npgsql; // Cambiado de System.Data.SqlClient a Npgsql

namespace SaborAlInstanteApp
{
    public static class ConexionBD
    {
        // Tu cadena de conexión directa a la nube de Render
        private static string cadenaConexion = "Server=dpg-d93ldna8qa3s73auvihg-a.virginia-postgres.render.com;Port=5432;Database=sabor_db;User Id=admin_sabor;Password=XEWIuMcIFpQzVvRfxijZ9Nf5oDEgZUY9;SslMode=Require;";

        public static NpgsqlConnection ObtenerConexion()
        {
            return new NpgsqlConnection(cadenaConexion);
        }
    }
}
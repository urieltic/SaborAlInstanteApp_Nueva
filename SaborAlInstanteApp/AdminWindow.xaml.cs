using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Npgsql;
using QRCoder;

namespace SaborAlInstanteApp
{
    public partial class AdminWindow : Window
    {
        private DispatcherTimer? timerCocina;

        public AdminWindow()
        {
            InitializeComponent();

            // SCRIPT AUTOMÁTICO: Asegura que las tablas en Render tengan las columnas correctas
            try
            {
                using (NpgsqlConnection con = ConexionBD.ObtenerConexion())
                {
                    con.Open();
                    string script = @"
                        CREATE TABLE IF NOT EXISTS menu (
                            id SERIAL PRIMARY KEY,
                            nombre VARCHAR(100) NOT NULL,
                            precio NUMERIC(10,2) NOT NULL,
                            tiempopreparacion INT NOT NULL,
                            imagenurl TEXT,
                            disponible BOOLEAN DEFAULT TRUE
                        );
                        ALTER TABLE menu ADD COLUMN IF NOT EXISTS disponible BOOLEAN DEFAULT TRUE;

                        CREATE TABLE IF NOT EXISTS pedidos (
                            id SERIAL PRIMARY KEY,
                            mesa INT NOT NULL,
                            contenidopedido TEXT NOT NULL,
                            fechapedido TIMESTAMP DEFAULT CURRENT_TIMESTAMP
                        );";
                    using (NpgsqlCommand cmd = new NpgsqlCommand(script, con))
                    {
                        cmd.ExecuteNonQuery();
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Base de Datos Sincronizada: " + ex.Message, "Inicialización", MessageBoxButton.OK, MessageBoxImage.Information);
            }

            CargarPedidosEnCocina();
            CargarMenuEnAdmin();
            ConfigurarTimer();
        }

        private void ConfigurarTimer()
        {
            timerCocina = new DispatcherTimer();
            timerCocina.Interval = TimeSpan.FromSeconds(5);
            timerCocina.Tick += TimerCocina_Tick;
            timerCocina.Start();
        }

        private void TimerCocina_Tick(object? sender, EventArgs e)
        {
            CargarPedidosEnCocina();
        }

        // 🛠️ COGINA: Carga los pedidos mapeando doble casing para el DataGrid
        private void CargarPedidosEnCocina()
        {
            try
            {
                using (NpgsqlConnection con = ConexionBD.ObtenerConexion())
                {
                    string query = "SELECT id, mesa, contenidopedido, fechapedido FROM pedidos ORDER BY id DESC";
                    con.Open();

                    using (NpgsqlCommand cmd = new NpgsqlCommand(query, con))
                    using (NpgsqlDataReader reader = cmd.ExecuteReader())
                    {
                        List<PedidoClase> listaPedidos = new List<PedidoClase>();
                        while (reader.Read())
                        {
                            listaPedidos.Add(new PedidoClase
                            {
                                id = reader.GetInt32(0),
                                mesa = reader.GetInt32(1),
                                contenidopedido = reader.GetString(2),
                                fechapedido = reader.IsDBNull(3) ? DateTime.Now : reader.GetDateTime(3)
                            });
                        }
                        dgPedidosCocina.ItemsSource = listaPedidos;
                    }
                }
            }
            catch (Exception) { }
        }

        // 🛠️ MENÚ DIGITAL: Devuelve los textos visibles solucionando las celdas vacías de Render
        private void CargarMenuEnAdmin()
        {
            try
            {
                using (NpgsqlConnection con = ConexionBD.ObtenerConexion())
                {
                    string query = "SELECT id, nombre, precio, tiempopreparacion, imagenurl, disponible FROM menu ORDER BY id DESC";
                    con.Open();

                    using (NpgsqlCommand cmd = new NpgsqlCommand(query, con))
                    using (NpgsqlDataReader reader = cmd.ExecuteReader())
                    {
                        List<PlatilloClase> listaMenu = new List<PlatilloClase>();
                        while (reader.Read())
                        {
                            bool disp = reader.IsDBNull(5) || reader.GetBoolean(5);
                            listaMenu.Add(new PlatilloClase
                            {
                                id = reader.GetInt32(0),
                                nombre = reader.GetString(1),
                                precio = reader.GetDecimal(2),
                                tiempopreparacion = reader.GetInt32(3),
                                imagenurl = reader.IsDBNull(4) ? "" : reader.GetString(4),
                                disponible = disp,
                                Estado = disp ? "Disponible" : "Agotado"
                            });
                        }
                        dgMenuAdmin.ItemsSource = listaMenu;
                    }
                }
            }
            catch (Exception) { }
        }

        private void btnActualizarCocina_Click(object sender, RoutedEventArgs e)
        {
            CargarPedidosEnCocina();
        }

        private void btnGuardar_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(txtNombre.Text) || string.IsNullOrEmpty(txtPrecio.Text) || string.IsNullOrEmpty(txtTiempo.Text))
            {
                MessageBox.Show("Por favor, llena todos los campos obligatorios.", "Campos vacíos", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!decimal.TryParse(txtPrecio.Text, out decimal precio) || !int.TryParse(txtTiempo.Text, out int tiempo))
            {
                MessageBox.Show("Precio o Tiempo inválidos.", "Error de formato", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            try
            {
                using (NpgsqlConnection con = ConexionBD.ObtenerConexion())
                {
                    string query = "INSERT INTO menu (nombre, precio, tiempopreparacion, imagenurl, disponible) VALUES (@nombre, @precio, @tiempo, @imagen, true)";
                    using (NpgsqlCommand cmd = new NpgsqlCommand(query, con))
                    {
                        cmd.Parameters.AddWithValue("nombre", txtNombre.Text.Trim());
                        cmd.Parameters.AddWithValue("precio", precio);
                        cmd.Parameters.AddWithValue("tiempo", tiempo);
                        cmd.Parameters.AddWithValue("imagen", string.IsNullOrEmpty(txtImagen.Text) ? (object)DBNull.Value : txtImagen.Text.Trim());

                        con.Open();
                        cmd.ExecuteNonQuery();
                    }
                }
                MessageBox.Show("Platillo guardado en Render con éxito.", "Éxito", MessageBoxButton.OK, MessageBoxImage.Information);
                txtNombre.Clear(); txtPrecio.Clear(); txtTiempo.Clear(); txtImagen.Clear();
                CargarMenuEnAdmin();
            }
            catch (Exception ex) { MessageBox.Show("Error al guardar: " + ex.Message); }
        }

        // 🛠️ BOTÓN AGOTADO: Modifica directamente la fila en Render y refresca la pantalla
        private void BtnAlternarEstado_Click(object sender, RoutedEventArgs e)
        {
            Button boton = (Button)sender;
            if (boton.CommandParameter == null) return;

            int idPlatillo = Convert.ToInt32(boton.CommandParameter);

            try
            {
                using (NpgsqlConnection con = ConexionBD.ObtenerConexion())
                {
                    string query = "UPDATE menu SET disponible = NOT COALESCE(disponible, true) WHERE id = @id";
                    using (NpgsqlCommand cmd = new NpgsqlCommand(query, con))
                    {
                        cmd.Parameters.AddWithValue("id", idPlatillo);
                        con.Open();
                        cmd.ExecuteNonQuery();
                    }
                }
                CargarMenuEnAdmin();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error al cambiar estado: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnEliminarPlatillo_Click(object sender, RoutedEventArgs e)
        {
            Button boton = (Button)sender;
            if (boton.CommandParameter == null) return;

            int idPlatillo = Convert.ToInt32(boton.CommandParameter);
            MessageBoxResult resultado = MessageBox.Show($"¿Estás seguro de eliminar permanentemente este platillo?", "Confirmar Eliminación", MessageBoxButton.YesNo, MessageBoxImage.Warning);

            if (resultado == MessageBoxResult.Yes)
            {
                try
                {
                    using (NpgsqlConnection con = ConexionBD.ObtenerConexion())
                    {
                        string query = "DELETE FROM menu WHERE id = @id";
                        using (NpgsqlCommand cmd = new NpgsqlCommand(query, con))
                        {
                            cmd.Parameters.AddWithValue("id", idPlatillo);
                            con.Open();
                            cmd.ExecuteNonQuery();
                        }
                    }
                    MessageBox.Show("Platillo eliminado con éxito.", "Éxito", MessageBoxButton.OK, MessageBoxImage.Information);
                    CargarMenuEnAdmin();
                }
                catch (Exception ex) { MessageBox.Show("Error al eliminar: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error); }
            }
        }

        private void BtnEliminarPedido_Click(object sender, RoutedEventArgs e)
        {
            Button boton = (Button)sender;
            if (boton.CommandParameter == null) return;

            int idPedido = Convert.ToInt32(boton.CommandParameter);
            MessageBoxResult resultado = MessageBox.Show($"¿Marcar el pedido #{idPedido} como entregado?", "Despachar Orden", MessageBoxButton.YesNo, MessageBoxImage.Question);

            if (resultado == MessageBoxResult.Yes)
            {
                try
                {
                    using (NpgsqlConnection con = ConexionBD.ObtenerConexion())
                    {
                        string query = "DELETE FROM pedidos WHERE id = @id";
                        using (NpgsqlCommand cmd = new NpgsqlCommand(query, con))
                        {
                            cmd.Parameters.AddWithValue("id", idPedido);
                            con.Open();
                            cmd.ExecuteNonQuery();
                        }
                    }
                    CargarPedidosEnCocina();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Error al despachar el pedido: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void btnGenerarQR_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(txtNumeroMesa.Text) || !int.TryParse(txtNumeroMesa.Text, out int mesa))
            {
                MessageBox.Show("Ingresa un número de mesa válido.", "Mesa requerida", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string enlaceMesa = $"https://saboralinstanteweb.onrender.com/?mesa={mesa}";

            using (QRCodeGenerator qrGenerator = new QRCodeGenerator())
            using (QRCodeData qrCodeData = qrGenerator.CreateQrCode(enlaceMesa, QRCodeGenerator.ECCLevel.Q))
            using (PngByteQRCode qrCode = new PngByteQRCode(qrCodeData))
            {
                byte[] qrCodeBytes = qrCode.GetGraphic(20);

                BitmapImage bitmap = new BitmapImage();
                using (MemoryStream ms = new MemoryStream(qrCodeBytes))
                {
                    bitmap.BeginInit();
                    bitmap.StreamSource = ms;
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.EndInit();
                }
                imgQR.Source = bitmap;
            }
        }

        private void btnAbrirMenuCliente_Click(object sender, RoutedEventArgs e)
        {
            int.TryParse(txtNumeroMesa.Text, out int mesaAsignada);
            if (mesaAsignada == 0) mesaAsignada = 1;

            MainWindow ventanaCliente = new MainWindow(mesaAsignada);
            ventanaCliente.Show();
        }

        protected override void OnClosed(EventArgs e)
        {
            if (timerCocina != null) timerCocina.Stop();
            base.OnClosed(e);
        }
    }

    // 🌟 CLASES DE SOPORTE: Resuelven el problema de mayúsculas/minúsculas de Render automáticamente
    public class PlatilloClase
    {
        public int id { get; set; }
        public int Id => id;
        public string nombre { get; set; } = string.Empty;
        public string Nombre => nombre;
        public decimal precio { get; set; }
        public decimal Precio => precio;
        public int tiempopreparacion { get; set; }
        public int TiempoPreparacion => tiempopreparacion;
        public string imagenurl { get; set; } = string.Empty;
        public string ImagenUrl => imagenurl;
        public bool disponible { get; set; }
        public bool Disponible => disponible;
        public string Estado { get; set; } = "Disponible";
    }

    public class PedidoClase
    {
        public int id { get; set; }
        public int Id => id;
        public int mesa { get; set; }
        public int Mesa => mesa;
        public string contenidopedido { get; set; } = string.Empty;
        public string ContenidoPedido => contenidopedido;
        public DateTime fechapedido { get; set; }
        public string Hora => fechapedido.ToString("HH:mm");
    }
}
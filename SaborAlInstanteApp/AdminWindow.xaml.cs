using System;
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

            // SCRIPT AUTOMÁTICO: Sincroniza las tablas en minúsculas en Render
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
                            imagenurl TEXT
                        );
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

        private void CargarPedidosEnCocina()
        {
            try
            {
                using (NpgsqlConnection con = ConexionBD.ObtenerConexion())
                {
                    string query = "SELECT id AS \"Id\", mesa AS \"Mesa\", contenidopedido AS \"ContenidoPedido\", fechapedido AS \"HoraPedido\" FROM pedidos ORDER BY id DESC";
                    using (NpgsqlCommand cmd = new NpgsqlCommand(query, con))
                    using (NpgsqlDataAdapter adapter = new NpgsqlDataAdapter(cmd))
                    {
                        DataTable dt = new DataTable();
                        adapter.Fill(dt);
                        dgPedidosCocina.ItemsSource = dt.DefaultView;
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
                    string query = "INSERT INTO menu (nombre, precio, tiempopreparacion, imagenurl) VALUES (@nombre, @precio, @tiempo, @imagen)";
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
                MessageBox.Show("Platillo guardado en la nube con éxito.", "Éxito", MessageBoxButton.OK, MessageBoxImage.Information);
                txtNombre.Clear(); txtPrecio.Clear(); txtTiempo.Clear(); txtImagen.Clear();
            }
            catch (Exception ex) { MessageBox.Show("Error al guardar: " + ex.Message); }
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

            // DIRECCIÓN WEB REAL CORREGIDA PARA EL ENTORNO EXTERNO DE RENDER
            string enlaceMesa = $"https://sabor-al-instante-web.onrender.com/index.html?mesa={mesa}";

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
}